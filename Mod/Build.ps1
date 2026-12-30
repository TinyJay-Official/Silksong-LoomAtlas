param([Parameter(Mandatory=$true)][string]$GameRoot)
$ErrorActionPreference='Stop'
$base=$PSScriptRoot
$src=Join-Path $base src
$game=(Resolve-Path -LiteralPath $GameRoot).Path
$managed="$game\Hollow Knight Silksong_Data\Managed"
$be="$game\BepInEx"
if(!(Test-Path -LiteralPath "$managed\Assembly-CSharp.dll") -or !(Test-Path -LiteralPath "$be\core\BepInEx.dll")){
 throw "Specify a local Silksong directory with BepInEx 5 installed."
}
function Build-Loom([string]$name='LoomAtlas'){
 $refs=@("mscorlib","System","System.Core","netstandard","UnityEngine","UnityEngine.CoreModule","UnityEngine.TextRenderingModule","UnityEngine.UI","UnityEngine.UIModule","UnityEngine.IMGUIModule","UnityEngine.InputLegacyModule","TeamCherry.Localization","Newtonsoft.Json","Assembly-CSharp","Assembly-CSharp-firstpass","TeamCherry.SharedUtils","TeamCherry.TK2D","UnityEngine.AudioModule","PlayMaker","UnityEngine.ImageConversionModule","UnityEngine.UnityWebRequestModule","UnityEngine.UnityWebRequestTextureModule","UnityEngine.Physics2DModule","Unity.ResourceManager","Unity.Addressables","UnityEngine.AssetBundleModule")|ForEach-Object {"/r:$managed\$_.dll"}
 $refs+=@("/r:$be\core\BepInEx.dll","/r:$be\core\0Harmony.dll")
 $buildDir=Join-Path $base 'obj'
 [void][IO.Directory]::CreateDirectory($buildDir)
 & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize+ /target:exe /codepage:65001 "/out:$buildDir\Bake.exe" "$base\Bake.cs" "$src\CursorArt.cs"
 if($LASTEXITCODE -ne 0){throw 'cursor generator compile failed'}
 & "$buildDir\Bake.exe" $buildDir
 if($LASTEXITCODE -ne 0){throw 'cursor generation failed'}
 foreach($index in 0..6){$refs+="/resource:$buildDir\tip$index.gz,Loom.tip$index"}
 $refs+="/resource:$base\Portraits.tsv,Loom.Figures"
 $refs+=@(Get-ChildItem "$src\*.cs"|ForEach-Object FullName)
 & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /utf8output /nologo /nostdlib /noconfig /optimize+ /nowarn:1701,0649 /target:library /codepage:65001 "/out:$base\$name.dll" @refs
 if($LASTEXITCODE -ne 0){throw 'compile failed'}
}


Build-Loom
