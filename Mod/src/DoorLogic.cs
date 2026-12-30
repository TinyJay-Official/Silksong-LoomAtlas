using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
namespace Loom {
internal sealed class DoorTest {
    internal readonly string name;
    internal readonly float[] bounds;
    readonly string[][] keys;
    internal DoorTest(string obj,string test,float[] boxes){
        name=obj;bounds=boxes;
        string[] bits=test.Split('|');
        keys=new string[bits.Length][];
        for(int i=0;i<bits.Length;i++)keys[i]=bits[i].Split(new[]{'/'},2);
    }
    internal bool Unlocked(Func<string,bool> flag,Func<string,string,bool> saved){
        foreach(var entry in keys){
            if(entry.Length>1){if(saved(entry[0],entry[1]))return true;}
            else if(entry[0][0]=='!' ? !flag(entry[0].Substring(1)) : flag(entry[0]))return true;
        }
        return false;
    }
    internal bool Overlap(float x,float y){
        for(int i=2;i<bounds.Length;i+=4)
            if(x>=bounds[i]-.25f && y>=bounds[i+1]-.25f && x<=bounds[i+2]+.25f && y<=bounds[i+3]+.25f)return true;
        return false;
    }
}
// Region 0 represents terrain. Only split two cells when a known door removes
// connectivity they have with every switch open. Unknown platform geometry is
// handled separately by the travel cost estimator.
internal sealed class DoorRoom {
    internal readonly DoorTest[] checks;
    readonly int width,height;
    readonly int[] requirements,joins,open,labels;
    readonly Dictionary<string,int> terminals=new Dictionary<string,int>();
    readonly string packed;
    byte[] cells;
    int locked=-1;
    internal DoorRoom(int w,int h,int[] need,int[] links,string ends,string data,params DoorTest[] checks){
        this.checks=checks;width=w;height=h;packed=data;requirements=need;joins=links;
        open=new int[need.Length];labels=new int[need.Length];Partition(open,0);
        if(ends.Length!=0)foreach(var s in ends.Split('|')){
            int i=s.LastIndexOf('=');terminals[s.Substring(0,i)]=int.Parse(s.Substring(i+1));
        }
    }
    void Partition(int[] ids,int closed){
        for(int i=0;i<ids.Length;i++)ids[i]=i;
        for(int n=0;n<joins.Length;n+=2){
            int a=joins[n],b=joins[n+1];
            if(((requirements[a]|requirements[b])&closed)!=0)continue;
            int u=ids[a],v=ids[b];
            if(u!=v)for(int j=1;j<ids.Length;j++)if(ids[j]==v)ids[j]=u;
        }
    }
    internal bool Refresh(Func<string,bool> flag,Func<string,string,bool> saved,int observed,int solid){
        int mask=0;
        for(int i=0;i<checks.Length;i++){
            int bit=1<<i;
            if((observed&bit)!=0 ? (solid&bit)!=0 : !checks[i].Unlocked(flag,saved))mask|=bit;
        }
        if(locked==mask)return false;
        locked=mask;Partition(labels,locked);return true;
    }
    internal bool Sealed(string gate){
        int flags;return locked!=0 && gate!=null && terminals.TryGetValue(gate,out flags) && (locked&flags)!=0;
    }
    internal void Decode(){
        if(cells!=null)return;
        byte[] decoded=new byte[width*height];
        using(var raw=new MemoryStream(Convert.FromBase64String(packed)))
        using(var input=new DeflateStream(raw,CompressionMode.Decompress)){
            int at=0;
            while(at<decoded.Length){
                int read=input.Read(decoded,at,decoded.Length-at);
                if(read==0)throw new InvalidDataException("地图门锁分区不完整");
                at+=read;
            }
        }
        cells=decoded;
    }
    int Zone(float x,float y){
        Decode();
        int cx=Math.Max(0,Math.Min(width-1,(int)x)),cy=Math.Max(0,Math.Min(height-1,(int)y));
        int id=cells[cy*width+cx];
        if(id!=0)return id;
        float best=float.MaxValue;
        for(int j=Math.Max(0,cy-5);j<=Math.Min(height-1,cy+5);j++)
        for(int i=Math.Max(0,cx-5);i<=Math.Min(width-1,cx+5);i++){
            int candidate=cells[j*width+i];if(candidate==0)continue;
            float dx=x-i-.5f,dy=y-j-.5f,d=dx*dx+dy*dy;
            if(d<best || (d==best && candidate<id)){id=candidate;best=d;}
        }
        return id;
    }
    internal bool Allows(float x,float y,float toX,float toY){
        if(locked==0)return true;
        int a=Zone(x,y),b=Zone(toX,toY);
        if(a==b)return true;
        if((requirements[b]&locked)!=0)return false;
        if(open[a]!=open[b])return true;
        return labels[a]==labels[b];
    }
}
}
