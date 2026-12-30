using System;
using System.Collections.Generic;
namespace Loom {
// Tile coordinates use map space, independent of the on-screen origin. Texture borders
// contain one replicated world pixel, so bilinear filtering is continuous across tiles.
internal sealed class TrailGrid {
    internal const int Size=256, Side=254;
    internal struct Segment {
        internal float x,y,dx,dy;
        internal bool Same(Segment s){return x==s.x && y==s.y && dx==s.dx && dy==s.dy;}
    }
    internal sealed class Tile {
        internal int x,y,epoch,used,revision;
        internal readonly List<Segment> lines=new List<Segment>();
        internal void Add(Segment v,int stamp){
            if(epoch!=stamp){epoch=stamp;used=0;}
            if(used==lines.Count){lines.Add(v);revision++;}
            else if(!lines[used].Same(v)){lines[used]=v;revision++;}
            used++;
        }
    }
    readonly Dictionary<long,Tile> tiles=new Dictionary<long,Tile>();
    readonly List<long> unused=new List<long>();
    readonly Stack<Tile> pool=new Stack<Tile>();
    readonly bool small;
    readonly float radius;
    List<PathNode> source;
    PathNode end;
    int count,stamp,visibility;
    PathNode lastStart,lastEnd;
    internal int Edges{get;private set;}
    internal int Builds{get{return stamp;}}
    internal float Scale{get;private set;}
    internal TrailGrid(bool mini){small=mini;radius=mini?.75f:1f;}
    static long Id(int x,int y){return ((long)x<<32)|(uint)y;}
    internal Tile At(int x,int y){
        Tile t;return tiles.TryGetValue(Id(x,y),out t)?t:null;
    }
    internal static int Cell(float p){return (int)Math.Floor(p/Side);}
    internal static float Band(float z){
        int index=Math.Max(-5,Math.Min(6,(int)Math.Round(2*Math.Log(z,2))));
        return (float)Math.Pow(2,index*.5);
    }
    // The default 1:1 scale has a sub-pixel error budget. Zoomed-out views can merge
    // more of the path, but turns, peaks and discontinuities are always anchors.
    internal void Prepare(List<PathNode> path,float scale,int seen,Func<string,bool> visible){
        var tail=path.Count==0?null:path[path.Count-1];
        if(source==path && count==path.Count && tail==end && Scale==scale && visibility==seen)return;
        Scale=scale;source=path;count=path.Count;end=tail;visibility=seen;stamp++;Edges=0;lastStart=lastEnd=null;
        int first=small?Math.Max(0,count-901):0;
        double tolerance=.65/scale;
        int run=-1;
        for(int i=first+1;i<count;i++){
            PathNode a=path[i-1],b=path[i];
            if(!TrailRecorder.Connected(a,b) || !visible(a.area)){
                if(run>=0)Reduce(run,i-1,tolerance*tolerance);
                run=-1;continue;
            }
            if(run<0)run=i-1;
            else if(i-1-run>=64 || Bend(path[i-2],a,b)){
                Reduce(run,i-1,tolerance*tolerance);run=i-1;
            }
        }
        if(run>=0)Reduce(run,count-1,tolerance*tolerance);
        unused.Clear();
        foreach(var pair in tiles){
            var t=pair.Value;
            if(t.epoch!=stamp){unused.Add(pair.Key);continue;}
            if(t.used<t.lines.Count){t.lines.RemoveRange(t.used,t.lines.Count-t.used);t.revision++;}
        }
        foreach(long key in unused){
            Tile t=tiles[key];tiles.Remove(key);t.revision++;t.lines.Clear();
            if(pool.Count<96 && t.lines.Capacity<4096)pool.Push(t);
        }
    }
    static bool Bend(PathNode a,PathNode b,PathNode c){
        double ux=b.x-a.x,uy=b.y-a.y,vx=c.x-b.x,vy=c.y-b.y;
        double dot=ux*vx+uy*vy,cross=ux*vy-uy*vx;
        if(dot<=0 || cross*cross>.20*dot*dot)return true;
        return (uy*vy<0 && Math.Min(Math.Abs(uy),Math.Abs(vy))>.08) ||
               (ux*vx<0 && Math.Min(Math.Abs(ux),Math.Abs(vx))>.08);
    }
    void Reduce(int left,int right,double limit){
        if(right<=left)return;
        var a=source[left];var b=source[right];
        double dx=b.x-a.x,dy=b.y-a.y,d=dx*dx+dy*dy;
        double largest=limit;
        int split=-1;
        for(int i=left+1;i<right;i++){
            double x=source[i].x-a.x,y=source[i].y-a.y;
            double u=d==0?0:Math.Min(1,Math.Max(0,(dx*x+dy*y)/d));
            x-=dx*u;y-=dy*u;
            double error=x*x+y*y;
            if(error>largest){largest=error;split=i;}
        }
        if(split>=0){Reduce(left,split,limit);Reduce(split,right,limit);return;}
        if(d>.000001)Plot(a,b);
    }
    void Plot(PathNode a,PathNode b){
        Edges++;
        // The coverage mask uses max(alpha). An immediate retrace contributes exactly
        // the same pixels. Suppress only duplicate ink, never the history samples.
        if(lastStart!=null && ((lastStart.x==b.x && lastStart.y==b.y && lastEnd.x==a.x && lastEnd.y==a.y) ||
            (lastStart.x==a.x && lastStart.y==a.y && lastEnd.x==b.x && lastEnd.y==b.y)))return;
        lastStart=a;lastEnd=b;
        float ax=a.x*Scale,ay=a.y*Scale,bx=b.x*Scale,by=b.y*Scale;
        float dx=bx-ax,dy=by-ay;
        // Split long chords into short collinear spans so diagonal walks don't allocate
        // the entire bounding rectangle between their ends.
        int steps=Math.Max(1,(int)Math.Ceiling(Math.Max(Math.Abs(dx),Math.Abs(dy))/160));
        var s=new Segment{dx=dx/steps,dy=dy/steps};
        for(int j=0;j<steps;j++){
            s.x=ax+j*s.dx;s.y=ay+j*s.dy;
            int x0=Cell(Math.Min(s.x,s.x+s.dx)-3),x1=Cell(Math.Max(s.x,s.x+s.dx)+3);
            int y0=Cell(Math.Min(s.y,s.y+s.dy)-3),y1=Cell(Math.Max(s.y,s.y+s.dy)+3);
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                long key=Id(x,y);Tile t;
                if(!tiles.TryGetValue(key,out t)){
                    t=pool.Count>0?pool.Pop():new Tile();t.x=x;t.y=y;
                    tiles.Add(key,t);
                }
                t.Add(s,stamp);
            }
        }
    }
    static readonly byte[] blank=Paper();
    static byte[] Paper(){
        byte[] p=new byte[Size*Size*4];
        for(int i=0;i<p.Length;i+=4)p[i]=p[i+1]=p[i+2]=255;
        return p;
    }
    // A maximum-coverage mask keeps retraced routes from getting brighter on every pass.
    internal void Raster(Tile tile,byte[] pixels){
        Buffer.BlockCopy(blank,0,pixels,0,blank.Length);
        float ox=tile.x*Side-.5f,oy=tile.y*Side-.5f;
        foreach(var line in tile.lines){
            bool swap=Math.Abs(line.dx)<Math.Abs(line.dy);
            float a=swap?line.y-oy:line.x-ox,b=swap?line.x-ox:line.y-oy;
            float dx=swap?line.dy:line.dx,dy=swap?line.dx:line.dy;
            float len2=dx*dx+dy*dy;
            if(len2<=0)continue;
            int start=Math.Max(0,(int)Math.Floor(Math.Min(a,a+dx)-2)),stop=Math.Min(Size-1,(int)Math.Ceiling(Math.Max(a,a+dx)+2));
            for(int along=start;along<=stop;along++){
                float u=along-a,mid=b+dy*Math.Max(0,Math.Min(1,u/dx));
                int lo=Math.Max(0,(int)Math.Floor(mid-2.2f)),hi=Math.Min(Size-1,(int)Math.Ceiling(mid+2.2f));
                for(int side=lo;side<=hi;side++){
                    float v=side-b,at=Math.Max(0,Math.Min(1,(u*dx+v*dy)/len2));
                    float h=u-at*dx,k=v-at*dy,dist=h*h+k*k;
                    if(dist>2.25f)continue;
                    float weight=radius+.5f-(float)Math.Sqrt(dist);
                    int x=swap?side:along,y=swap?along:side;
                    int pos=((Size-1-y)*Size+x)*4+3;
                    int alpha=(int)(Math.Min(1,weight)*255+.5f);
                    if(alpha>pixels[pos])pixels[pos]=(byte)alpha;
                }
            }
        }
    }
}
}
