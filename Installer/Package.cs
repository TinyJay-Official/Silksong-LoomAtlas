using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace LoomOffline {
    sealed class Issue:Exception {
        public readonly string Code;
        public Issue(string status,string text):base(text){Code=status;}
    }
    sealed class Item {
        internal string group,path,hash;
        internal long size;
        internal bool Old {get{return group=="extra";}}
        internal bool Primary {get{return group=="loom" || group=="scenes";}}
        internal string Archive {get{return Old?"Archive.zip":group=="scenes"?"Scenery.zip":"Components.zip";}}
    }
    sealed partial class Setup {
        internal const string Exe="Hollow Knight Silksong.exe", GameData="Hollow Knight Silksong_Data";
        internal const string Mod="BepInEx/plugins/LoomAtlas.dll", Config="BepInEx/config/LoomAtlas/";
        internal const string PluginDir="BepInEx/plugins/", Core="BepInEx/core/";
        internal const string SceneDir=Config+"loom-scenes/", Guide=Config+"guide-photos.tsv";
        internal const string Loader=Core+"BepInEx.dll", Manager=PluginDir+"ConfigurationManager/ConfigurationManager.dll";
        internal const string Separator="-";
        internal static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
        internal static readonly UTF8Encoding Utf=new UTF8Encoding(false,true);
        internal static readonly string Here=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
        internal static readonly string Data=Path.Combine(Here,"data");
        internal static readonly string[] Allowed={"world.json","placements.json","local-guide.gz","quest-sites.json","guide-photos.tsv"};
        readonly Dictionary<string,Item> contents=new Dictionary<string,Item>(CI);
        static string Dig(byte[] h){return BitConverter.ToString(h).Replace("-","");}
        static string Hash(Stream stream){using(var a=SHA256.Create())return Dig(a.ComputeHash(stream));}
        static string Hash(string path){using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,131072,FileOptions.SequentialScan))return Hash(f);}
        static string KeyOf(string text){using(var a=SHA256.Create())return Dig(a.ComputeHash(Utf.GetBytes(text.ToUpperInvariant())));}
        internal static void Require(bool pass,string code,string info){if(!pass)throw new Issue(code,info);}
        internal static bool Eq(string a,string b){return CI.Equals(a,b);}
        internal static bool Under(string path,string root){return path.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);}
        static readonly Regex DigestPattern=new Regex(@"\A[A-F0-9]{64}\z",RegexOptions.CultureInvariant);
        internal static string PathAt(string root,string rel){
            Require(!String.IsNullOrEmpty(rel) && !rel.Contains("\\") && !rel.Contains(":") &&
                !rel.StartsWith("/") && !rel.EndsWith("/") && rel.IndexOfAny(new[]{'\r','\n','\t','\0','*','?','"','|','<','>'})<0 &&
                rel.Split('/').All(s=>s!="" && !s.EndsWith(".") && !s.EndsWith(" ")),"BAD_PATH","路径中的文件名无效。");
            string full=Path.GetFullPath(Path.Combine(root,rel.Replace('/','\\')));
            Require(Under(full,root),"BAD_PATH","目标超出了选中的目录。");
            Require(full.Length<248,"LONG_PATH","文件路径过长。请把安装包解压到较短的本地路径，或检查 Steam 库的路径长度。");
            return full;
        }
        // Do not trust a cached parent when a file is about to be replaced.
        static void NoLinks(string path){
            for(string p=path;!String.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)){
                try{
                    Require((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,"LINK","为避免改动其他目录，未跟随链接或联接点。请使用真实目录。\n"+p);
                }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
            }
        }
        static void EnsureDir(string dir){
            NoLinks(dir);
            if(!Directory.Exists(dir))Directory.CreateDirectory(dir);
            NoLinks(dir);
        }
        static string DiskHash(string path){
            if(!File.Exists(path)){
                Require(!Directory.Exists(path),"CONFLICT","文件位置被同名目录占用。\n"+path);
                return Separator;
            }
            NoLinks(path);return Hash(path);
        }
        static string ArchiveFile(string file){
            string path=PathAt(Data,file);NoLinks(path);
            Require(File.Exists(path),"INCOMPLETE_PACKAGE","找不到 data\\"+file+"。请完整解压外层 ZIP，再运行安装程序。");
            return path;
        }
        void ReadCatalog(){
            string catalog=ArchiveFile("Files.tsv");
            byte[] bytes=File.ReadAllBytes(catalog);
            using(var stream=new MemoryStream(bytes))
                Require(Hash(stream)==Bundle.Catalog,"INCOMPLETE_PACKAGE","安装清单校验失败。请用同一版本的完整压缩包重新解压。");
            foreach(string raw in Utf.GetString(bytes).TrimStart('\uFEFF').Split('\n')){
                if(raw.Trim().Length==0)continue;
                var c=raw.TrimEnd('\r').Split('\t');
                Require(c.Length==4 && DigestPattern.IsMatch(c[3]),"INCOMPLETE_PACKAGE","安装清单格式错误。");
                var e=new Item{group=c[0],path=c[1],size=Int64.Parse(c[2],CultureInfo.InvariantCulture),hash=c[3]};
                bool ok=false;string n=e.path;
                switch(e.group){
                    case "loom":ok=n==Mod || Allowed.Any(f=>n==Config+f);break;
                    case "scenes":ok=n.StartsWith(SceneDir,StringComparison.Ordinal) && n.EndsWith(".jpg",StringComparison.Ordinal);break;

                    case "extra":ok=n.StartsWith(Config+"field-photos/",StringComparison.Ordinal);break;
                    case "loader":ok=n.StartsWith(Core,StringComparison.Ordinal) || n=="winhttp.dll" || n=="doorstop_config.ini" || n==".doorstop_version";break;
                    case "manager":ok=n==Manager;break;
                }
                Require(ok && e.size>0 && e.size<24000000 && !contents.ContainsKey(n) && !n.Contains(".."),"INCOMPLETE_PACKAGE","清单含有重复或不支持的文件。");
                contents.Add(n,e);
            }
            Require(contents.ContainsKey(Mod) && contents.ContainsKey(Guide) && contents.ContainsKey(Loader) && contents.ContainsKey(Manager)
                && contents.Values.Count(x=>x.group=="loom")==6 && contents.Values.Count(x=>x.group=="scenes")==Bundle.Scenes
                && contents.Values.Count(x=>x.Old)==Bundle.History,"INCOMPLETE_PACKAGE","插件或图片清单不完整。");
        }
        sealed class Media:IDisposable {
            readonly Dictionary<string,ZipArchive> archives=new Dictionary<string,ZipArchive>();
            readonly Setup setup;
            internal Media(Setup s){setup=s;}
            internal void Attach(string file,bool checkFile){
                var input=new FileStream(ArchiveFile(file),FileMode.Open,FileAccess.Read,FileShare.Read,131072);
                try{
                    if(checkFile){
                        Require(Hash(input)==Bundle.Digest(file),"INCOMPLETE_PACKAGE",file+" 内容不完整。未安装此文件。请重新解压或校验下载。");
                        input.Seek(0,SeekOrigin.Begin);
                    }
                    var arc=new ZipArchive(input,ZipArchiveMode.Read,false,Encoding.UTF8);
                    archives.Add(file,arc);
                    var names=new HashSet<string>(CI);
                    foreach(var x in arc.Entries){
                        Item e;
                        Require(setup.contents.TryGetValue(x.FullName,out e) && e.Archive==file && e.path==x.FullName && names.Add(x.FullName)
                            && e.size==x.Length,"INCOMPLETE_PACKAGE","压缩包内文件与清单不一致。\n"+x.FullName);
                    }
                    Require(names.Count==setup.contents.Values.Count(x=>x.Archive==file),"INCOMPLETE_PACKAGE","压缩包缺少清单文件。\n"+file);
                }catch{input.Dispose();throw;}
            }
            internal Stream Open(Item e){return archives[e.Archive].GetEntry(e.path).Open();}
            public void Dispose(){foreach(var a in archives.Values)a.Dispose();archives.Clear();}
        }
        void CheckLinks(Stream source){
            int count=0,active=0;
            var illustrated=new HashSet<string>(StringComparer.Ordinal);
            var previews=new HashSet<string>(StringComparer.Ordinal);
            var links=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);
            var files=new HashSet<string>(StringComparer.Ordinal);
            using(var r=new StreamReader(source,Utf,true)){
                Require(r.ReadLine()=="loom-scenes-v1","INDEX_ERROR","图库索引格式不匹配。");
                string line;
                while((line=r.ReadLine())!=null){
                    var c=line.Split('\t');float x,y;
                    Require(c.Length==5 && c[0].Length>0 && c[4].Length>=1 && c[4].Length<=12 && contents.ContainsKey(SceneDir+c[1]+".jpg") &&
                        Single.TryParse(c[2],NumberStyles.Float,CultureInfo.InvariantCulture,out x) && Single.TryParse(c[3],NumberStyles.Float,CultureInfo.InvariantCulture,out y) &&
                        x>0 && x<1 && y>0 && y<1,"INDEX_ERROR","攻略图的关联或坐标有误。");
                    if(!links.ContainsKey(c[0]))links[c[0]]=new HashSet<string>();
                    Require(links[c[0]].Add(c[1]) && links[c[0]].Count<=8,"INDEX_ERROR","同一地点的攻略图片重复或超过上限。");
                    files.Add(c[1]);count++;
                    if(!c[4].StartsWith("归档·",StringComparison.Ordinal)){
                        illustrated.Add(c[0]);previews.Add(c[1]);active++;
                    }
                }
            }
            Require(count==Bundle.Links && files.Count==Bundle.Scenes && links.Count==Bundle.Pins,"INDEX_ERROR","图库文件数和索引记录数不一致。");
            Require(illustrated.Count==Bundle.Visible && active==Bundle.Active && previews.Count==Bundle.Preview,"INDEX_ERROR","预览图片、有效点位或停用关联数量异常。");
            info["photoLinks"]=count;info["indexedPoints"]=links.Count;info["scenes"]=files.Count;
            info["illustratedPoints"]=illustrated.Count;info["visibleLinks"]=active;info["visiblePhotos"]=previews.Count;
            info["archivedLinks"]=count-active;info["unillustratedPoints"]=Bundle.Total-illustrated.Count;
        }
        void Audit(){
            using(var src=new Media(this)){
                int i=0;
                foreach(string archive in new[]{"Components.zip","Scenery.zip","Archive.zip"}){
                    Notice(1+95*i/contents.Count,"正在校验 "+archive);
                    src.Attach(archive,true);
                    foreach(Item e in contents.Values.Where(x=>x.Archive==archive)){
                        using(Stream stream=src.Open(e))
                            Require(Hash(stream)==e.hash,"INCOMPLETE_PACKAGE","文件校验失败。\n"+e.path);
                        if(++i%64==0)Notice(1+95*i/contents.Count,"逐个校验文件  "+i+" / "+contents.Count);
                    }
                }
                using(var stream=src.Open(contents[Guide]))CheckLinks(stream);
                info["checkedFiles"]=i;info["historicalPictures"]=Bundle.History;
            }
            Done("PACKAGE_OK","插件、前置和完整图库已通过校验。历史对照图独立存放，不写入游戏。");
        }
    }
}
