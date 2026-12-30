using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Newtonsoft.Json;

namespace Loom {
public sealed class History {
    public int pinRevision;
    public HashSet<string> manual=new HashSet<string>();
    public HashSet<string> found=new HashSet<string>();
    public List<PathNode> path=new List<PathNode>();
    public List<PathNode> deaths=new List<PathNode>();
    public string goal;
    [JsonProperty(NullValueHandling=NullValueHandling.Ignore)]public string wish;
}
// Samples are immutable once published. Replacing the tail never edits a queued snapshot.
public sealed partial class PathNode {
    public string area;
    public float x,y;
    [JsonProperty(DefaultValueHandling=DefaultValueHandling.Ignore)]public bool cocoon;
    [JsonProperty(DefaultValueHandling=DefaultValueHandling.Ignore)]public bool split;
}
internal sealed class TrailRecorder {
    internal const int Limit=25000;
    bool cut=true;
    internal void Break(){cut=true;}
    internal static bool Valid(PathNode a){
        return a!=null && !string.IsNullOrEmpty(a.area) && Math.Abs(a.x)<100000 && Math.Abs(a.y)<100000;
    }
    internal static PathNode LastDeath(List<PathNode> list){
        if(list!=null)for(int i=list.Count-1;i>=0;i--){
            var a=list[i];if(Valid(a) && (a.x!=0 || a.y!=0))return a;
        }
        return null;
    }
    internal static bool OnEdge(float x,float y,float radiusX,float radiusY,out float u,out float v){
        float ratio=Math.Max(1,Math.Max(Math.Abs(x)/Math.Max(1,radiusX),Math.Abs(y)/Math.Max(1,radiusY)));
        u=x/ratio;v=y/ratio;
        return ratio>1;
    }
    internal static bool Connected(PathNode a,PathNode b){
        if(!Valid(a)||!Valid(b)||b.split||a.area!=b.area)return false;
        float dx=b.x-a.x,dy=b.y-a.y;
        return dx*dx+dy*dy<=4000;
    }
    // Keep the ends of nearly exact straight runs. Never rewrite a pre-session sample,
    // reverse direction, remove a jump apex or create a link too long for older readers.
    static bool Straight(PathNode a,PathNode b,PathNode c){
        if(!Connected(a,b)||!Connected(b,c))return false;
        double u=b.x-a.x,v=b.y-a.y,p=c.x-b.x,q=c.y-b.y;
        if(u*p+v*q<=0 || u*p<0 || v*q<0)return false;
        double d=(u+p)*(u+p)+(v+q)*(v+q),cross=u*q-v*p;
        return d<=48*48 && cross*cross<=.000004*d;
    }
    // Check the frame's existing projection, without allocating a node each frame.
    // A fast move may cover much more ground than a normal 220 ms sample.
    internal bool Due(List<PathNode> path,string area,float x,float y,bool timed){
        if(timed || path.Count==0)return true;
        PathNode a=path[path.Count-1];
        if(!Valid(a) || a.area!=area)return true;
        float dx=x-a.x,dy=y-a.y;
        return dx*dx+dy*dy>=(cut?.000001f:49f);
    }
    internal bool Sample(List<PathNode> path,string area,float x,float y){
        if(string.IsNullOrEmpty(area)||!(Math.Abs(x)<100000 && Math.Abs(y)<100000)){cut=true;return false;}
        int n=path.Count;
        PathNode last=n==0?null:path[n-1];
        bool same=Valid(last)&&last.area==area;
        if(same){
            float dx=x-last.x,dy=y-last.y,dist=dx*dx+dy*dy;
            if(dist<.000001f)return false;
            if(!cut && dist<=14)return false;
            if(dist>4000)cut=true;
        }
        var next=new PathNode{area=area,x=x,y=y,split=n>0 && (cut || !same)};
        cut=false;
        if(n>1 && !next.split && Straight(path[n-2],last,next))path[n-1]=next;
        else{
            path.Add(next);
            if(path.Count>Limit)path.RemoveRange(0,2000);
        }
        return true;
    }
}
// One worker owns the draft and the encoded chunks until the replacement has finished.
// There is no sidecar log to replay, and the ordinary slot JSON remains usable by 0.9.4.
internal sealed class HistoryWriter {
    const int Batch=256;
    readonly History draft=new History();
    readonly object gate=new object();
    readonly List<string> chunks=new List<string>();
    volatile bool busy;
    volatile Exception error;
    string destination;
    internal bool Busy{get{return busy;}}
    internal int LastEncoded{get;private set;}
    internal Exception TakeError(){
        if(error==null)return null;
        lock(gate){var e=error;error=null;return e;}
    }
    internal void Wait(){
        lock(gate){while(busy)Monitor.Wait(gate);}
    }
    static void Copy<T>(List<T> copy,List<T> live){
        copy.Clear();copy.AddRange(live);
    }
    void Snapshot(string path,History live){
        int same=0;
        if(destination==path){
            int count=Math.Min(live.path.Count,draft.path.Count);
            while(same<count && ReferenceEquals(live.path[same],draft.path[same]))same++;
        }
        int keep=Math.Min(chunks.Count,same/Batch);
        if(keep<chunks.Count)chunks.RemoveRange(keep,chunks.Count-keep);
        destination=path;
        draft.pinRevision=live.pinRevision;
        draft.manual.Clear();draft.manual.UnionWith(live.manual);
        draft.found.Clear();draft.found.UnionWith(live.found);
        draft.goal=string.IsNullOrEmpty(live.wish)?live.goal:null;draft.wish=live.wish;
        Copy(draft.deaths,live.deaths);
        Copy(draft.path,live.path);
    }
    internal bool Submit(string path,History live){
        lock(gate){
            if(busy || error!=null)return false;
            Snapshot(path,live);busy=true;
            try{
                if(ThreadPool.QueueUserWorkItem(Run))return true;
                throw new IOException("无法排队保存轨迹");
            }catch(Exception ex){error=ex;busy=false;return false;}
        }
    }
    void Run(object state){
        Exception failure=null;
        try{Commit();}catch(Exception e){failure=e;}
        finally{lock(gate){error=failure;busy=false;Monitor.PulseAll(gate);}}
    }
    string Encode(int start,int count){
        // Each fragment contains complete array members, with no enclosing brackets.
        var text=JsonConvert.SerializeObject(draft.path.GetRange(start,count),Formatting.None);
        if(text.Length<2 || text[0]!='[' || text[text.Length-1]!=']')throw new InvalidDataException("轨迹编码异常");
        LastEncoded+=count;
        return text.Substring(1,text.Length-2);
    }
    void Commit(){
        LastEncoded=0;
        string tmp=destination+".tmp";
        using(var sw=new StreamWriter(tmp,false,new UTF8Encoding(false),16384))
        using(var w=new JsonTextWriter(sw)){
            var serializer=JsonSerializer.CreateDefault();
            w.WriteStartObject();
            w.WritePropertyName("pinRevision");w.WriteValue(draft.pinRevision);
            w.WritePropertyName("manual");serializer.Serialize(w,draft.manual);
            w.WritePropertyName("found");serializer.Serialize(w,draft.found);
            w.WritePropertyName("path");w.WriteStartArray();
            int whole=draft.path.Count/Batch;
            for(int c=0;c<whole;c++){
                if(c==chunks.Count)chunks.Add(Encode(c*Batch,Batch));
                w.WriteRawValue(chunks[c]);
            }
            int tail=draft.path.Count%Batch;
            if(tail!=0)w.WriteRawValue(Encode(whole*Batch,tail));
            w.WriteEndArray();
            w.WritePropertyName("deaths");serializer.Serialize(w,draft.deaths);
            w.WritePropertyName("goal");w.WriteValue(draft.goal);
            if(!string.IsNullOrEmpty(draft.wish)){w.WritePropertyName("wish");w.WriteValue(draft.wish);}
            w.WriteEndObject();
        }
        if(File.Exists(destination))File.Replace(tmp,destination,null);else File.Move(tmp,destination);
    }
}
}
