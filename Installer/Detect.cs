using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace LoomOffline {
    sealed partial class Setup {
        internal string home,requested;
        bool wantLoader,wantManager;
        string managerNotice="";
        readonly List<string> managerFiles=new List<string>(),unknownManagers=new List<string>();
        void InspectSettings(){
            // F1 is optional. Never replace a user's DLL or create a third copy.
            bool occupied=Directory.Exists(FileAt(Manager)) || File.Exists(FileAt(PluginDir+"ConfigurationManager"));
            if(occupied)unknownManagers.Add(Manager+"（路径已被其他文件或文件夹占用）");
            wantManager=managerFiles.Count==0 && unknownManagers.Count==0;
            if(wantManager){info["settings"]="add 18.3";return;}
            info["managerFiles"]=managerFiles;
            if(managerFiles.Count==1 && unknownManagers.Count==0)return;
            var notes=new List<string>();
            if(managerFiles.Count>1)notes.Add("发现 "+managerFiles.Count+" 份 F1 配置管理器，未再添加。");
            if(unknownManagers.Count!=0)notes.Add("发现无法确认的同名文件，已跳过 F1 安装。");
            info["settings"]="preserve";
            info["managerUnrecognized"]=unknownManagers;
            info["managerStatus"]=unknownManagers.Count==0?"DUPLICATE":managerFiles.Count==0?"UNRECOGNIZED":"MIXED";
            managerNotice=String.Join(" ",notes.ToArray())+"\n织途可独立使用，原文件均保留。若 F1 无响应，请核对以下位置。\n"+
                String.Join("\n",managerFiles.Concat(unknownManagers).ToArray());
            info["managerWarning"]=managerNotice;
        }
        const string DataDll=GameData+"/Managed/Assembly-CSharp.dll";
        const string MapFile=GameData+"/StreamingAssets/aa/StandaloneWindows64/maps_assets_all.bundle";
        static readonly string[] LegacyNames={"SilkSongMapInteractive","MapChinese","MapPad","MapPointSelection","MapPreferences","MapProgress","MapQuestFilter","MapTravel"};
        readonly List<string> oldMaps=new List<string>(),otherMaps=new List<string>(),independent=new List<string>();
        static bool LooksLocal(string s){return !String.IsNullOrWhiteSpace(s) && Regex.IsMatch(s,@"^[A-Za-z]:[\\/]");}
        static List<string> FindInstalls(){
            var libraries=new HashSet<string>(CI);
            foreach(string key in new[]{@"HKEY_CURRENT_USER\Software\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam"}){
                foreach(string name in new[]{"SteamPath","InstallPath"})try{
                    string dir=Registry.GetValue(key,name,null) as string;
                    if(LooksLocal(dir))libraries.Add(Path.GetFullPath(dir));
                }catch(UnauthorizedAccessException){}
            }
            foreach(string dir in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)})
                if(LooksLocal(dir))libraries.Add(Path.Combine(dir,"Steam"));
            foreach(var drive in DriveInfo.GetDrives())if(drive.DriveType==DriveType.Fixed && drive.IsReady){
                foreach(string name in new[]{"Steam","SteamLibrary"})libraries.Add(Path.Combine(drive.RootDirectory.FullName,name));
            }
            foreach(var path in libraries.ToArray())foreach(var sub in new[]{"steamapps","config"}){
                string vdf=Path.Combine(path,sub,"libraryfolders.vdf");
                try{
                    if(!File.Exists(vdf)||new FileInfo(vdf).Length>2000000)continue;
                    foreach(var line in File.ReadLines(vdf)){
                        Match match=Regex.Match(line,"^\\s*\"(?:path|[0-9]+)\"\\s+\"([^\"]+)\"",RegexOptions.IgnoreCase);
                        if(!match.Success)continue;
                        string lib=match.Groups[1].Value.Replace(@"\\",@"\");
                        if(LooksLocal(lib))libraries.Add(Path.GetFullPath(lib));
                    }
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            var roots=new HashSet<string>(CI);
            foreach(var lib in libraries){
                string mf=Path.Combine(lib,"steamapps","appmanifest_1030300.acf");
                string name="Hollow Knight Silksong";
                if(File.Exists(mf) && new FileInfo(mf).Length<1000000){
                    Match m=Regex.Match(File.ReadAllText(mf),"\"installdir\"\\s+\"([^\"/\\\\:<*>?|]+)\"",RegexOptions.IgnoreCase);
                    if(m.Success && m.Groups[1].Value!="." && m.Groups[1].Value!="..")name=m.Groups[1].Value;
                }
                string folder=Path.GetFullPath(Path.Combine(lib,"steamapps","common",name));
                if(File.Exists(Path.Combine(folder,Exe)))roots.Add(folder);
            }
            return roots.OrderBy(n=>n).ToList();
        }
        string FileAt(string rel){return PathAt(home,rel);}
        void SelectGame(){
            if(String.IsNullOrWhiteSpace(requested)){
                var candidates=FindInstalls();
                info["gameCount"]=candidates.Count;
                Require(candidates.Count==1,"SELECT_GAME",candidates.Count==0?"未在常见 Steam 库找到游戏。请选择包含游戏程序的文件夹。":"找到了多份游戏。请选择平时启动的那一份。");
                requested=candidates[0];
            }
            Require(LooksLocal(requested),"SELECT_GAME","请选择本机磁盘上的完整游戏路径。");
            home=Path.GetFullPath(requested).TrimEnd('\\');
            if(Eq(Path.GetFileName(home),Exe))home=Path.GetDirectoryName(home);
            Require(home.Length>3 && Directory.Exists(home) && File.Exists(FileAt(Exe)),"SELECT_GAME","所选目录中没有 "+Exe+"。");
            NoLinks(home);NoLinks(FileAt(Exe));
            Require(!Under(Here,Path.Combine(home,"BepInEx")) && !Eq(Here,Path.Combine(home,"BepInEx")),"BAD_PATH","请把安装包解压到 BepInEx 目录外。");
        }
        bool Running(){
            foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Exe))){
                using(p)try{
                    if(p.HasExited)continue;
                    if(p.MainModule==null || String.IsNullOrEmpty(p.MainModule.FileName) || Eq(Path.GetFullPath(p.MainModule.FileName),FileAt(Exe)))return true;
                }catch(InvalidOperationException){if(!p.HasExited)return true;}
                catch(System.ComponentModel.Win32Exception){return true;}
            }
            return false;
        }
        void MustBeClosed(){
            Require(!Running(),"GAME_RUNNING","游戏正在运行或进程状态无法确认。请先正常退出游戏，安装程序不会关闭它。");
        }
        static bool X64(string file){
            using(var f=File.OpenRead(file))using(var r=new BinaryReader(f)){
                if(f.Length<128 || r.ReadUInt16()!=0x5a4d)return false;
                f.Position=60;int addr=r.ReadInt32();
                if(addr<64 || addr>f.Length-8)return false;
                f.Position=addr;return r.ReadUInt32()==0x4550 && r.ReadUInt16()==0x8664;
            }
        }
        void InspectGame(bool strict){
            Require(Environment.Is64BitOperatingSystem && X64(FileAt(Exe)),"VERSION_MISMATCH","这个包适用于 Windows 64 位的《空洞骑士：丝之歌》。");
            if(!strict)return;
            Require(!File.Exists(FileAt("GameAssembly.dll")) && File.Exists(FileAt(DataDll)) && File.Exists(FileAt(MapFile)),
                "VERSION_MISMATCH","当前安装缺少对应的 Mono 程序集或地图资源。请核对游戏版本。");
            var actual=DiskHash(FileAt(DataDll));var maps=DiskHash(FileAt(MapFile));
            bool matches=actual==Bundle.Game && maps==Bundle.Maps;
            info["buildMatched"]=matches;
            if(!matches){info["assemblyHash"]=actual;info["mapsHash"]=maps;}
            Require(matches,"VERSION_MISMATCH","游戏程序集或地图资源与打包时的版本不同。为避免点位错位，已停止。请使用与这份游戏匹配的织途包。");
            info["gameRevision"]=Bundle.Revision;
        }
        static AssemblyName Identity(string file){
            try{return AssemblyName.GetAssemblyName(file);}
            catch(BadImageFormatException){return null;}catch(FileLoadException){return null;}
        }
        static Dictionary<string,string> Ini(string file){
            var result=new Dictionary<string,string>(CI);
            string section="";
            foreach(string line in File.ReadLines(file)){
                string val=line.Trim();
                if(val.StartsWith("[") && val.EndsWith("]")){section=val.Trim('[',']').Trim();continue;}
                if(val.Length==0 || val.StartsWith("#") || val.StartsWith(";") || (!Eq(section,"General") && !Eq(section,"UnityDoorstop")))continue;
                int eq=val.IndexOf('=');
                if(eq>0)result[val.Substring(0,eq).Trim()]=val.Substring(eq+1).Trim().Trim('"');
            }
            return result;
        }
        void CheckManagerMode(){
            bool manager=managed || Regex.IsMatch(home,@"[\\/](r2modman(?:Plus-local)?|Thunderstore Mod Manager)[\\/]",RegexOptions.IgnoreCase)
                 || new[]{"DOORSTOP_INVOKE_DLL_PATH","DOORSTOP_TARGET_ASSEMBLY","BEPINEX_ROOT_PATH"}.Any(k=>!String.IsNullOrEmpty(Environment.GetEnvironmentVariable(k)))
                 || new[]{"start_game_bepinex.sh","r2modman.yml","modmanager.yml","BepInEx/manager.cfg","MelonLoader"}.Any(k=>File.Exists(FileAt(k)) || Directory.Exists(FileAt(k)));
            Require(!manager,"MANAGED_PROFILE","发现外部加载器或模组管理器配置。请先确认实际启用的配置，本程序仅处理游戏目录直装。");
        }
        // Only fill missing files if the existing loader is demonstrably
        // this exact distribution. Never replace a custom hook or config.
        bool KnownPartial(){
            if(!File.Exists(FileAt(Loader)) || !File.Exists(FileAt("doorstop_config.ini")))return false;
            foreach(var alias in new[]{"version.dll","winmm.dll","dinput8.dll","dxgi.dll","doorstop_config_alt.ini"})
                if(File.Exists(FileAt(alias)))return false;
            int known=0,missing=0;
            foreach(Item e in contents.Values.Where(k=>k.group=="loader")){
                var file=FileAt(e.path);NoLinks(file);
                if(Directory.Exists(file))return false;
                if(!File.Exists(file)){missing++;continue;}
                if(Hash(file)!=e.hash)return false;
                known++;
            }
            return known>=6 && missing>0;
        }
        void InspectLoader(){
            try{InspectExistingLoader();}
            catch(Issue e){
                if(e.Code!="CHECK_LOADER" || !KnownPartial())throw;
                wantLoader=true;info["loader"]="repair 5.4.23.2";info["repairLoader"]=true;
            }
        }
        // Permit a clean loader install for the common manual-DLL-only case.
        // An unknown plugin or hook must still force manual review.
        bool JustMap(string directory){
            NoLinks(directory);
            var entries=Directory.GetFileSystemEntries(directory);
            if(entries.Length!=1 || !Eq(entries[0],FileAt(Mod)))return false;
            NoLinks(entries[0]);
            return File.Exists(entries[0]) && new FileInfo(entries[0]).Length==contents[Mod].size
                && Hash(entries[0])==contents[Mod].hash;
        }
        void InspectExistingLoader(){
            string loader=FileAt(Loader),ini=FileAt("doorstop_config.ini"),hook=FileAt("winhttp.dll");
            NoLinks(loader);NoLinks(ini);NoLinks(hook);
            if(!File.Exists(loader)){
                bool occupied=new[]{"BepInEx/core","BepInEx/patchers","BepInEx/plugins","doorstop_libs","doorstop_config.ini","winhttp.dll","version.dll","winmm.dll","dinput8.dll","dxgi.dll",".doorstop_version","doorstop_config_alt.ini"}.Any(
                    n=>{
                        string p=FileAt(n);
                        NoLinks(p);
                        return File.Exists(p) || (Directory.Exists(p) && Directory.EnumerateFileSystemEntries(p).Any() &&
                            (n!="BepInEx/plugins" || !JustMap(p)));
                    });
                Require(!occupied,"CHECK_LOADER","已有启动文件、其他插件或不完整的前置。请先核实加载方式，安装程序不会覆盖现有启动文件。");
                wantLoader=true;info["loader"]="add 5.4.23.2";return;
            }
            var id=Identity(loader);
            Require(id!=null && Eq(id.Name,"BepInEx") && id.Version.Major==5 && id.Version>=new Version(5,4,21,0),
                "CHECK_LOADER","检测到其他版本或不兼容的 BepInEx。请确认 Windows x64 Mono 5.4.21 及以上的 5.x 前置。");
            info["loader"]="reuse "+id.Version;
            foreach(string name in new[]{"0Harmony","BepInEx.Preloader","Mono.Cecil","MonoMod.RuntimeDetour","MonoMod.Utils"}){
                string file=FileAt(Core+name+".dll");NoLinks(file);
                var component=File.Exists(file)?Identity(file):null;
                Require(component!=null && Eq(component.Name,name) && (name!="0Harmony" || component.Version.Major==2),
                    "CHECK_LOADER","已有前置的组件缺失或不兼容。请核对 "+name+"。");
            }
            Require(File.Exists(ini) && new FileInfo(ini).Length<262144 && File.Exists(hook) && X64(hook),
                "CHECK_LOADER","未确认已有 BepInEx 的启动配置或 x64 入口。请检查是否通过管理器启动。");
            var cfg=Ini(ini);string target,enabled;
            bool set=cfg.TryGetValue("target_assembly",out target) || cfg.TryGetValue("targetAssembly",out target);
            Require(cfg.TryGetValue("enabled",out enabled) && Eq(enabled,"true") && set && Eq(Path.GetFullPath(Path.Combine(home,target)),FileAt(Core+"BepInEx.Preloader.dll")),
                "CHECK_LOADER","现有启动配置已停用，或指向了另一份前置。请确认实际使用的模组目录。");
        }
        IEnumerable<string> Plugins(string directory){
            NoLinks(directory);if(!Directory.Exists(directory))yield break;
            foreach(var f in Directory.EnumerateFiles(directory,"*.dll")){
                if(!Eq(Path.GetExtension(f),".dll"))continue;
                NoLinks(f);yield return f;
            }
            foreach(var d in Directory.EnumerateDirectories(directory))foreach(var f in Plugins(d))yield return f;
        }
        static string ShortVersion(string file){
            if(new FileInfo(file).Length>24000000)return "";
            string str=Encoding.UTF8.GetString(File.ReadAllBytes(file));
            int i=str.IndexOf("local.loomatlas",StringComparison.Ordinal);
            while(i>=0){
                string part=str.Substring(i,Math.Min(132,str.Length-i));
                Match found=Regex.Match(part,@"^local\.loomatlas.{1,72}?([0-9]{1,3}(?:\.[0-9]{1,4}){2,3})",RegexOptions.Singleline);
                if(found.Success && part.Contains("织途"))return found.Groups[1].Value;
                i=str.IndexOf("local.loomatlas",i+1,StringComparison.Ordinal);
            }
            return "";
        }
        internal static bool PossibleOld(string rel){
            return rel.StartsWith(PluginDir,StringComparison.OrdinalIgnoreCase) && Eq(Path.GetExtension(rel),".dll") && LegacyNames.Contains(Path.GetFileNameWithoutExtension(rel),CI);
        }
        void InspectMods(){
            string installed=null;
            foreach(var path in Plugins(FileAt("BepInEx/plugins"))){
                string rel=path.Substring(home.Length+1).Replace('\\','/');
                string file=Path.GetFileNameWithoutExtension(path);
                AssemblyName id;
                try{id=Identity(path);}
                catch(UnauthorizedAccessException){if(!Eq(file,"ConfigurationManager"))throw;unknownManagers.Add(rel+"（无法读取）");continue;}
                catch(IOException){if(!Eq(file,"ConfigurationManager"))throw;unknownManagers.Add(rel+"（文件占用或不可读）");continue;}
                string name=id==null?"":id.Name;
                if(Eq(file,"LoomAtlas") || Eq(name,"LoomAtlas")){
                    Require(Eq(rel,Mod) && Eq(name,"LoomAtlas") && installed==null,"DUPLICATE_MOD","检测到额外的织途 DLL 或同名未知文件。请只保留一份标准位置的织途再重试。\n"+rel);
                    installed=path;continue;
                }
                if(Eq(name,"ConfigurationManager")){
                    managerFiles.Add(rel+"  v"+id.Version);info["settings"]="reuse "+id.Version;continue;
                }
                if(Eq(file,"ConfigurationManager")){
                    unknownManagers.Add(rel+(id==null?"（无法识别为 .NET 组件）":"（内部名称不符）"));
                    // A renamed plugin still goes through the normal map compatibility checks.
                    if(id==null)continue;
                }
                if(PossibleOld(rel) && LegacyNames.Contains(name,CI) && Eq(name,file)){
                    oldMaps.Add(rel);continue;
                }
                if(Regex.IsMatch(file+" "+name,"silksongmap|interactivemap|cartograph|mapmod|maphelper|mapplus|moremap|mapextension|地图",RegexOptions.IgnoreCase))otherMaps.Add(rel);
                independent.Add(rel);
            }
            if(oldMaps.Count>0)info["legacyMaps"]=oldMaps;
            if(otherMaps.Count>0)info["otherMaps"]=otherMaps;
            info["unrelatedPlugins"]=independent.Count;
            InspectSettings();
            if(installed==null)info["installed"]="absent";
            else if(Hash(installed)==contents[Mod].hash)info["installed"]=Bundle.Version;
            else{
                string v=ShortVersion(installed);Version ver;
                Require(Version.TryParse(v,out ver),"UNKNOWN_MOD","原织途版本无法识别，未覆盖同名 DLL。");
                info["installed"]=v;
                Require(ver<=new Version(Bundle.Version),"NEWER_VERSION","已安装的织途比当前离线包更新，未降级。");
            }
            Require(otherMaps.Count==0||allowOther,"OTHER_MAP","检测到另一个可能占用地图热键的插件。请先确认兼容性。\n"+String.Join("\n",otherMaps.ToArray()));
            Require(oldMaps.Count==0||disableOld,"OLD_MAP","发现旧互动地图。需要用户确认后才能暂时停用并备份。\n"+String.Join("\n",oldMaps.ToArray()));
        }
    }
}
