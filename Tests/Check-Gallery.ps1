param([Parameter(Mandatory=$true)][string]$GameRoot)
$ErrorActionPreference='Stop'
$real=(Resolve-Path -LiteralPath $GameRoot).Path
$stage=Join-Path $real 'BepInEx\config\LoomAtlas'
$index=Join-Path $stage 'guide-photos.tsv'
$code=Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\Mod\src\PhotoCatalog.cs') -Raw -Encoding UTF8
$code+=[Environment]::NewLine
$code+=@'
namespace Loom {
 public static class GalleryCheck {
  public static string Validate(string index){
   var gallery=new PhotoCatalog();
   gallery.Read(index);
   int points=0,rows=0,excluded=0;
   var all=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   string photos=Path.Combine(Path.GetDirectoryName(index),"__NoPersonalCache__");
   foreach(var p in gallery.byPlacement){
    var entries=gallery.For(null,p.Key,photos);
    int skip=0;
    foreach(var q in p.Value){
     if(!PhotoCatalog.Exists(q.path))throw new Exception("Missing original: "+q.path);
     all.Add(q.path);
     if(q.label.StartsWith("归档·",StringComparison.Ordinal)){skip++;excluded++;}
    }
    if(entries.Count+skip!=p.Value.Count)throw new Exception("Broken point: "+p.Key);
    if(entries.Count==0){
     if(p.Key!="1116990" && p.Key!="480210")throw new Exception("No preview: "+p.Key);
     continue;
    }
    foreach(var entry in entries){
     if(entry.label.StartsWith("归档·",StringComparison.Ordinal))throw new Exception("Archived image shown");
     if(entry.personal || !PhotoCatalog.Exists(entry.path))throw new Exception("Missing preview: "+entry.path);
     using(var f=File.OpenRead(entry.path)){
      if(f.ReadByte()!=255 || f.ReadByte()!=216)throw new Exception("Invalid JPEG: "+entry.path);
     }
     files.Add(entry.path);rows++;
    }
    points++;
   }
   if(all.Count!=4173 || files.Count!=4159 || points!=2237 || rows!=4286 || excluded!=14 ||
      gallery.frames!=4300 || gallery.byPlacement.Count!=2239)throw new Exception("Catalog totals do not match.");
   foreach(string key in new[]{"479444","479251"}){
    foreach(bool state in new[]{false,true}){
     var entries=gallery.For(null,key,photos);
     string caption=PhotoCatalog.Stage(key,state,state);
     PhotoCatalog.Prefer(entries,caption);
     if(!entries[0].label.StartsWith(caption,StringComparison.Ordinal))throw new Exception("Wrong stage: "+key);
    }
   }
   return "PASS. "+points+" visible points, "+rows+" visible links, "+files.Count+" visible images, "+excluded+" archived links, "+all.Count+" files. No old cache needed.";
  }
 }
}
'@
Add-Type -TypeDefinition $code -Language CSharp -ReferencedAssemblies @('System.Core.dll')
[Loom.GalleryCheck]::Validate($index)
