using System;
using System.Collections.Generic;
using System.Threading;

namespace Loom {
// The worker only receives plain sample data and visible area names. It has no access to
// Unity objects, player state, configuration or live lists. At most one job per layer.
internal sealed class TrailBatch {
    internal sealed class Snapshot {
        internal readonly int visibility;
        internal readonly List<PathNode> nodes;
        internal readonly HashSet<string> shown=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal Snapshot(List<PathNode> path,int visibility,Func<string,bool> visible){
            this.visibility=visibility;
            nodes=new List<PathNode>(path);
            string previous=null;
            foreach(var p in nodes){
                if(!TrailRecorder.Valid(p)||p.area==previous)continue;
                previous=p.area;
                if(!shown.Contains(previous) && visible(previous))shown.Add(previous);
            }
        }
        internal bool Matches(List<PathNode> path,int seen){
            int n=path.Count;
            return visibility==seen && n==nodes.Count && (n==0 || nodes[n-1]==path[n-1]);
        }
    }
    internal sealed class Image {
        internal int x,y;
        internal byte[] bytes;
        internal TrailGrid.Tile key;
        internal int revision;
    }
    internal readonly Snapshot data;
    internal readonly float scale;
    readonly int left,top,right,bottom;
    readonly TrailGrid grid;
    // Ownership of the byte pool is handed back to the main thread by the done flag.
    readonly Stack<byte[]> buffers;
    internal readonly List<Image> images=new List<Image>();
    TrailBatch previous;
    internal Exception failure;
    internal volatile bool done,cancel;
    internal TrailBatch(TrailGrid grid,Stack<byte[]> buffers,Snapshot data,float scale,
            int left,int top,int right,int bottom,TrailBatch previous){
        this.grid=grid;this.buffers=buffers;this.data=data;this.scale=scale;
        this.left=left;this.top=top;this.right=right;this.bottom=bottom;
        this.previous=previous;
    }
    internal bool Covers(Snapshot source,float s,int x,int y,int x1,int y1){
        return data==source && scale==s && x>=left && y>=top && x1<=right && y1<=bottom;
    }
    internal void Queue(){
        if(!ThreadPool.QueueUserWorkItem(Render))throw new InvalidOperationException("无法排队生成轨迹图");
    }
    Image Shared(TrailGrid.Tile tile){
        if(previous==null || previous.scale!=scale)return null;
        foreach(var i in previous.images)
            if(i.x==tile.x && i.y==tile.y && i.key==tile && i.revision==tile.revision)return i;
        return null;
    }
    void Render(object state){
        try{
            if(cancel)return;
            grid.Prepare(data.nodes,scale,data.visibility,data.shown.Contains);
            for(int y=top;y<bottom;y++)for(int x=left;x<right;x++){
                if(cancel)return;
                var tile=grid.At(x,y);
                if(tile==null)continue;
                var entry=Shared(tile);
                if(entry==null){
                    entry=new Image{x=x,y=y,key=tile,revision=tile.revision};
                    entry.bytes=buffers.Count==0?new byte[TrailGrid.Size*TrailGrid.Size*4]:buffers.Pop();
                    grid.Raster(tile,entry.bytes);
                }
                images.Add(entry);
            }
        }catch(Exception ex){failure=ex;}
        finally{previous=null;done=true;}
    }
}
}
