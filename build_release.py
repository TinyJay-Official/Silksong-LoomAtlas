"""Build the Windows offline package from local inputs. No network or live install."""
import argparse
import csv
import gzip
import hashlib
import io
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
from tempfile import TemporaryDirectory
import zipfile

ROOT = Path(__file__).resolve().parent
VERSION = '0.9.15.2'
ASSET = 'LoomAtlas-' + VERSION + '-Windows-x64'
PREFIX = 'BepInEx/config/LoomAtlas/'
MOD = 'BepInEx/plugins/LoomAtlas.dll'
MANAGER = 'BepInEx/plugins/ConfigurationManager/ConfigurationManager.dll'
# This was tested with the Windows/Steam Mono build, revision 33502.
GAME = '38B721584AC2B205BF0771A55DEF07F93C1E6270E1CC2927EAB078DE803A2139'
MAPS = '10A090267E186C937DD17290B3D45A8B492137B1D339C4E1EA38B441464F5B41'
INPUTS = {
    'doorstop-src.zip': '63A7364D13B82C18E646EFB5504F0B9BDA64650450632F85AC43622F981334AC',
    'bep.zip': 'F752CE4E838F4C305B9DA1404B6745F2CFF23B8BFD494F79F0C84D0A01F59B46',
    'manager.zip': '1159E92D27B6989CE08894444B43915EF46BAB32661B9ADF3C03FFDA02F08880',
    'manager-src.zip': 'D040E5AC69830230B487C30B4EFEA946C2D46BFD3BA76908478144EA4CE57400',
    'Scenery.zip': '6E68CEB2C5605C57F79743ED7AE2C0D03A258C92441C95F37C239145DA2D69F9',
    'Archive.zip': '8FE404A046439C4CEB0EB42CC14481AE9C8B2478013BBBB858E371B91BAA6942',
}
STARTUP = b'''<?xml version="1.0" encoding="utf-8"?>
<configuration>
 <startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.7.2"/></startup>
 <System.Windows.Forms.ApplicationConfigurationSection><add key="DpiAwareness" value="PerMonitorV2" /></System.Windows.Forms.ApplicationConfigurationSection>
</configuration>
'''


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def digest(path):
    with path.open('rb') as file:
        return hashlib.file_digest(file, 'sha256').hexdigest().upper()


def archive_member(archive, name, data, compress=True):
    # Never read timestamps, owner information or path prefixes from the build PC.
    item = zipfile.ZipInfo(name, date_time=(2026, 1, 1, 0, 0, 0))
    item.create_system = 0
    item.external_attr = 0x20
    item.compress_type = zipfile.ZIP_DEFLATED if compress else zipfile.ZIP_STORED
    with archive.open(item, 'w') as stream:
        if isinstance(data, bytes):
            stream.write(data)
        else:
            with data.open('rb') as source:
                shutil.copyfileobj(source, stream, 1024 * 1024)


def manifest_line(kind, name, data):
    return '\t'.join([kind, name, str(len(data)), hashlib.sha256(data).hexdigest().upper()])


def package_files(inputs, data):
    parts = {}
    with zipfile.ZipFile(inputs / 'bep.zip') as z:
        for name in z.namelist():
            if name in ('.doorstop_version', 'winhttp.dll', 'doorstop_config.ini') or (
                    name.startswith('BepInEx/core/') and name.endswith('.dll')):
                parts[name] = ('loader', z.read(name))
    require(len(parts) == 15, 'Unexpected loader layout')
    with zipfile.ZipFile(inputs / 'manager.zip') as z:
        parts[MANAGER] = ('manager', z.read(MANAGER))
    parts[MOD] = ('loom', (ROOT / 'Mod/LoomAtlas.dll').read_bytes())
    require(VERSION.encode() in parts[MOD][1], 'Wrong plugin version')
    for name in ['world.json', 'placements.json', 'quest-sites.json', 'guide-photos.tsv']:
        parts[PREFIX + name] = ('loom', (ROOT / 'Data' / name).read_bytes())
    book = (ROOT / 'Data/local-guide.json').read_bytes()
    require(len(json.loads(book)['notes']) == 2032, 'Incomplete guide')
    parts[PREFIX + 'local-guide.gz'] = ('loom', gzip.compress(book, mtime=0))
    lines = []
    with zipfile.ZipFile(data / 'Components.zip', 'w') as z:
        for name, (kind, content) in sorted(parts.items()):
            archive_member(z, name, content)
            lines.append(manifest_line(kind, name, content))
    shutil.copyfile(inputs / 'Scenery.zip', data / 'Scenery.zip')
    with (ROOT / 'Data/guide-photos.tsv').open(encoding='utf-8-sig') as f:
        rows = list(csv.reader(f, delimiter='\t'))
    require(rows[0] == ['loom-scenes-v1'] and len(rows) == 4301, 'Incorrect photo index')
    expected = {PREFIX + 'loom-scenes/' + row[1] + '.jpg' for row in rows[1:]}
    with zipfile.ZipFile(data / 'Scenery.zip') as z:
        require(set(z.namelist()) == expected and len(z.namelist()) == 4173, 'Incorrect photos')
        for name in sorted(expected):
            require(re.fullmatch(re.escape(PREFIX) + r'loom-scenes/[\w-]+\.jpg', name), 'Invalid photo name')
            lines.append(manifest_line('scenes', name, z.read(name)))
    # Supplemental captures are verified and kept in the package only.
    shutil.copyfile(inputs / 'Archive.zip', data / 'Archive.zip')
    with zipfile.ZipFile(data / 'Archive.zip') as z:
        require(len(z.namelist()) == len(set(z.namelist())) == 479, 'Incorrect supplements')
        for name in sorted(z.namelist()):
            require(re.fullmatch(re.escape(PREFIX) + r'field-photos/[\w-]+\.jpg', name), 'Invalid supplement')
            lines.append(manifest_line('extra', name, z.read(name)))
    (data / 'Files.tsv').write_bytes(('\r\n'.join(lines) + '\r\n').encode('utf-8'))


def installer(out, generated):
    data = out / 'data'
    values = dict(Game=GAME, Maps=MAPS, Version=VERSION, Revision='33502',
                  Catalog=digest(data / 'Files.tsv'), Scenes=4173, History=479, Links=4300,
                  Pins=2239, Visible=2237, Active=4286, Preview=4159, Total=2323)
    lines = ['namespace LoomOffline {', 'internal static class Bundle {']
    for name, val in values.items():
        kind = 'string' if isinstance(val, str) else 'int'
        lines.append(f'internal const {kind} {name} = {json.dumps(val)};')
    lines.append('internal static string Digest(string file) {')
    for file in ('Components.zip', 'Scenery.zip', 'Archive.zip'):
        lines.append(f'if (file == "{file}") return "{digest(data / file)}";')
    lines.extend(['return "";', '}', '}', '}'])
    generated.write_text('\n'.join(lines), encoding='utf-8')
    compiler = Path(os.environ['WINDIR']) / 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
    refs = ['System', 'System.Core', 'System.Drawing', 'System.Windows.Forms',
            'System.IO.Compression', 'System.Web.Extensions']
    sources = [ROOT / 'Installer' / n for n in ('Package.cs', 'Commands.cs', 'Detect.cs',
                                                'Transaction.cs', 'InstallerForm.cs', 'RunLog.cs',
                                                'Diagnosis.cs', 'DiagnosticReport.cs', 'ReportForm.cs')]
    for name, switch in [('安装织途.exe', []), ('卸载织途.exe', ['/define:REMOVE'])]:
        subprocess.run([compiler, '/nologo', '/optimize+', '/platform:x64', '/target:winexe',
                        '/codepage:65001', '/out:' + str(out / name), *switch,
                        *['/r:' + ref + '.dll' for ref in refs], *sources, generated], check=True)
        (out / (name + '.config')).write_bytes(STARTUP)
    audit = subprocess.run([out / '安装织途.exe', '--audit', '--json'], check=True,
                           capture_output=True, creationflags=subprocess.CREATE_NO_WINDOW)
    status = json.loads(audit.stdout)
    require(status['status'] == 'PACKAGE_OK' and status['checkedFiles'] == 4674, 'Audit failed')
    print('Verified', status['checkedFiles'], 'files,', status['illustratedPoints'], 'illustrated points')


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--game', required=True, type=Path, help='Game root with BepInEx 5')
    cli.add_argument('--inputs', required=True, type=Path, help='Six pinned ZIPs (see BUILD.md)')
    cli.add_argument('--out', type=Path, default=ROOT / 'Build')
    cli.add_argument('--tested-plugin-sha256', help='Reuse Mod/LoomAtlas.dll only if it matches this tested SHA-256')
    args = cli.parse_args()
    args.out.mkdir(exist_ok=True, parents=True)
    target = args.out / (ASSET + '.zip')
    require(not target.exists(), 'Use an empty output directory')
    for name, expected in INPUTS.items():
        require(digest(args.inputs / name) == expected, 'Wrong input: ' + name)
    game_data = args.game / 'Hollow Knight Silksong_Data'
    require(digest(game_data / 'Managed/Assembly-CSharp.dll') == GAME and
            digest(game_data / 'StreamingAssets/aa/StandaloneWindows64/maps_assets_all.bundle') == MAPS,
            'This build only supports the tested game revision 33502')
    if args.tested_plugin_sha256 is not None:
        require(re.fullmatch(r'[0-9a-fA-F]{64}', args.tested_plugin_sha256) and
                digest(ROOT / 'Mod/LoomAtlas.dll') == args.tested_plugin_sha256.upper(), 'Tested plugin mismatch')
    else:
        subprocess.run([shutil.which('pwsh.exe') or 'powershell.exe', '-NoProfile', '-NonInteractive', '-File',
                        ROOT / 'Mod/Build.ps1', '-GameRoot', args.game.resolve()], check=True)
    with TemporaryDirectory(dir=args.out) as td:
        root = Path(td)
        out = root / ASSET
        (out / 'data').mkdir(parents=True)
        package_files(args.inputs, out / 'data')
        installer(out, root / 'Bundle.cs')
        (out / 'licenses').mkdir()
        for file in ['BepInEx-LICENSE.txt', 'ConfigurationManager-LICENSE.txt',
                     'GPL-3.0.txt', 'Notices.md', 'Dependencies.txt']:
            shutil.copyfile(ROOT / 'ThirdParty' / file, out / 'licenses' / file)
        shutil.copyfile(args.inputs / 'doorstop-src.zip', out / 'licenses/UnityDoorstop-4.3.0-source.zip')
        shutil.copyfile(args.inputs / 'manager-src.zip', out / 'licenses/ConfigurationManager-18.3-source.zip')
        (out / '使用说明.txt').write_text((ROOT / 'USAGE.txt').read_text(encoding='utf-8'),
                                        encoding='utf-8-sig', newline='\r\n')
        shutil.copyfile(ROOT / 'AI-INSTALL.md', out / 'AI-INSTALL.md')
        shutil.copyfile(ROOT / 'Data/unillustrated.tsv', out / '缺图说明.tsv')
        with zipfile.ZipFile(root / 'result.zip', 'w') as z:
            for f in sorted(out.rglob('*')):
                if f.is_file():
                    archive_member(z, f.relative_to(root).as_posix(), f, f.suffix != '.zip')
        shutil.move(root / 'result.zip', target)
    sha = digest(target).lower()
    (args.out / (target.name + '.sha256')).write_bytes((sha + '  ' + target.name + '\n').encode())
    print(sha, target.name)


if __name__ == '__main__':
    main()
