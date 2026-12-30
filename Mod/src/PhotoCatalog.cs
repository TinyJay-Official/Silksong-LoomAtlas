using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
namespace Loom {
    // Only stills from this plugin's own capture manifest and personal screenshots.
    internal sealed class PhotoCatalog {
        internal readonly Dictionary<string,List<Photo>> byPlacement=new Dictionary<string,List<Photo>>();
        internal sealed class Photo {
            internal string path,label;
            internal bool personal;
            internal float x,y;
        }
        const string Header="loom-scenes-v1";
        internal int frames;
        internal void Read(string index){
            byPlacement.Clear();frames=0;
            if(!File.Exists(index))return;
            string gallery=Path.Combine(Path.GetDirectoryName(index),"loom-scenes");
            using(var reader=new StreamReader(index)){
                if(reader.ReadLine()!=Header)return;
                string line;
                while((line=reader.ReadLine())!=null){
                    var c=line.Split('\t');float x,y;
                    if(c.Length!=5||!SafeId(c[0])||!SafeId(c[1])||c[4].Length>12||c[4].Length==0||
                       !float.TryParse(c[2],NumberStyles.Float,CultureInfo.InvariantCulture,out x)||
                       !float.TryParse(c[3],NumberStyles.Float,CultureInfo.InvariantCulture,out y)||
                       !(x>0 && x<1 && y>0 && y<1))continue;
                    List<Photo> rows;
                    if(!byPlacement.TryGetValue(c[0],out rows))byPlacement[c[0]]=rows=new List<Photo>(2);
                    string path=Path.Combine(gallery,c[1]+".jpg");
                    if(rows.Count>=8 || rows.Exists(p=>p.path==path))continue;
                    rows.Add(new Photo{path=path,x=x,y=y,label=c[4]});frames++;
                }
            }
        }
        internal static bool Exists(string path){
            try{
                var f=new FileInfo(path);
                return f.Exists && f.Length>16 && f.Length<=12000000;
            }catch{return false;}
        }
        internal static bool SafeId(string id){
            if(string.IsNullOrEmpty(id)||id.Length>100)return false;
            foreach(char c in id)if(!char.IsLetterOrDigit(c)&&c!='_'&&c!='-')return false;
            return true;
        }
        internal List<Photo> For(string pin,string mark,string shots){
            var list=new List<Photo>(3);
            if(SafeId(pin)){
                var path=Path.Combine(shots,pin+".png");
                if(Exists(path))list.Add(new Photo{path=path,personal=true});
            }
            List<Photo> rows;
            if((mark!=null && byPlacement.TryGetValue(mark,out rows)) || (pin!=null && byPlacement.TryGetValue(pin,out rows)))
                foreach(var f in rows)if(!f.label.StartsWith("归档·",StringComparison.Ordinal) && Exists(f.path))list.Add(f);
            return list;
        }
        internal const string Unavailable="暂无该点位的实景图";
        internal static void Prefer(List<Photo> list,string prefix) {
            if(string.IsNullOrEmpty(prefix))return;
            int start=list.Count>0 && list[0].personal?1:0;
            for(int i=start;i<list.Count;i++){
                var p=list[i];
                if(p.personal || !(p.label??"").StartsWith(prefix,StringComparison.Ordinal))continue;
                if(i>start){list.RemoveAt(i);list.Insert(start,p);}
                return;
            }
        }
        internal static string Stage(string key,bool third,bool started) {
            if(key=="479444")return started?"赛场·":"开幕·";
            if(key=="479251")return third?"第三幕·":"前两幕·";
            return null;
        }
        internal static void Reject(List<Photo> list,int index){list.RemoveAt(index);}
        internal static int Next(int index,int step,int count,bool full){
            if(count<=0)return 0;
            int n=count+(full?0:2);
            return ((index+step)%n+n)%n;
        }
    }
}
