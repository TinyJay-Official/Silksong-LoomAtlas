using System;
using System.Collections.Generic;
using UnityEngine;
namespace Loom {
public sealed partial class Atlas {
    readonly TrailRecorder recorder=new TrailRecorder();
    readonly HistoryWriter historyWriter=new HistoryWriter();
    TrailLayer bigTrail,miniTrail;
    int visibilityStamp;
    bool trailWarning;
    sealed class TrailLayer {
        sealed class Entry {
            internal Texture2D image;
            internal object tile;
            internal int revision,age;
            internal bool visible;
        }
        readonly Func<string,bool> visible;
        readonly TrailGrid grid;
        readonly bool mini;
        readonly Entry[] slots;
        int filled,frame;
        byte[] mask;
        static readonly Rect inset=new Rect(1f/TrailGrid.Size,1f/TrailGrid.Size,(float)TrailGrid.Side/TrailGrid.Size,(float)TrailGrid.Side/TrailGrid.Size);
        internal TrailLayer(bool small,Func<string,bool> canShow){
            mini=small;slots=new Entry[small?20:56];visible=canShow;grid=new TrailGrid(small);
        }
        internal void Release(){
            if(pending!=null)pending.cancel=true;
            for(int i=0;i<filled;i++)if(slots[i].image)UnityEngine.Object.Destroy(slots[i].image);
            filled=0;mask=null;
        }
        Entry Reserve(object tile){
            Entry oldest=null;
            for(int i=0;i<filled;i++){
                var e=slots[i];
                if(e.tile==tile)return e;
                if(oldest==null || e.age<oldest.age)oldest=e;
            }
            if(filled<slots.Length){oldest=new Entry();slots[filled++]=oldest;}
            oldest.tile=tile;oldest.revision=-1;oldest.visible=false;
            return oldest;
        }
        readonly Stack<byte[]> spare=new Stack<byte[]>();
        TrailBatch.Snapshot samples;
        TrailBatch pending,ready;
        internal bool Waiting{get{return pending!=null;}}
        internal int Jobs{get;private set;}
        static void Upload(Entry item,byte[] pixels){
            if(!item.image){
                item.image=new Texture2D(TrailGrid.Size,TrailGrid.Size,TextureFormat.RGBA32,false);
                item.image.name="Loom trail";item.image.filterMode=FilterMode.Bilinear;
                item.image.wrapMode=TextureWrapMode.Clamp;
            }
            item.image.LoadRawTextureData(pixels);item.image.Apply(false,false);
        }
        void Accept(TrailBatch batch){
            // Pin references shared with the previous view before reusing its other slots.
            for(int i=0;i<filled;i++){
                var key=slots[i].tile as TrailBatch.Image;
                slots[i].visible=key!=null && batch.images.Contains(key);
                if(slots[i].visible)slots[i].age=frame;
            }
            foreach(var image in batch.images){
                if(image.bytes==null)continue;
                var item=Reserve(image);item.age=frame;item.visible=true;
                Upload(item,image.bytes);
                spare.Push(image.bytes);image.bytes=null;
            }
            ready=batch;
        }
        static void Blit(Texture2D texture,int x,int y,float side,Vector2 origin){
            float l=origin.x+x*side,t=origin.y+y*side;
            GUI.DrawTextureWithTexCoords(new Rect(l,t,(origin.x+(x+1)*side)-l,(origin.y+(y+1)*side)-t),texture,inset,true);
        }
        void DrawLong(List<PathNode> history,int seen,Vector2 origin,float zoom,float scale,int left,int top,int right,int bottom){
            if(samples==null || !samples.Matches(history,seen)){
                if(samples!=null && samples.visibility!=seen)ready=null;
                samples=new TrailBatch.Snapshot(history,seen,visible);
            }
            if(pending!=null && pending.done){
                var batch=pending;pending=null;
                if(batch.failure!=null)throw batch.failure;
                if(batch.data.visibility==seen)Accept(batch);
                else foreach(var image in batch.images)if(image.bytes!=null)spare.Push(image.bytes);
            }
            if(pending==null && (ready==null || !ready.Covers(samples,scale,left,top,right,bottom))){
                pending=new TrailBatch(grid,spare,samples,scale,left,top,right,bottom,ready);
                pending.Queue();Jobs++;
            }
            if(ready==null)return;
            // While the next zoom band is being rasterized, transform the last finished
            // layer with the *current* origin and zoom. Never show a previous visibility set.
            float side=TrailGrid.Side*zoom/ready.scale;
            for(int i=0;i<filled;i++){
                var item=slots[i];var key=item.tile as TrailBatch.Image;
                if(item.visible && key!=null)Blit(item.image,key.x,key.y,side,origin);
            }
        }
        internal void Draw(List<PathNode> history,int seen,Rect frameBox,Vector2 origin,float zoom){
            if(history.Count<2 || !(zoom>0))return;
            float scale=TrailGrid.Band(zoom);
            // Also fit ultrawide layouts into the bounded texture pool.
            while((Math.Ceiling(frameBox.width*scale/(zoom*TrailGrid.Side))+1)*
                  (Math.Ceiling(frameBox.height*scale/(zoom*TrailGrid.Side))+1)>slots.Length)scale*=.70710678f;
            frame++;
            float ratio=zoom/scale,side=TrailGrid.Side*ratio;
            int left=(int)Math.Floor(-origin.x/side),top=(int)Math.Floor(-origin.y/side);
            int right=(int)Math.Ceiling((frameBox.width-origin.x)/side),bottom=(int)Math.Ceiling((frameBox.height-origin.y)/side);
            Color before=GUI.color;
            try{
                GUI.color=new Color(.54f,.72f,.98f,.57f*before.a);
                if(!mini && (history.Count>1024 || samples!=null)){
                    DrawLong(history,seen,origin,zoom,scale,left,top,right,bottom);return;
                }
                grid.Prepare(history,scale,seen,visible);
                for(int y=top;y<bottom;y++)for(int x=left;x<right;x++){
                    var tile=grid.At(x,y);if(tile==null)continue;
                    var item=Reserve(tile);item.age=frame;
                    if(!item.image || item.revision!=tile.revision){
                        if(mask==null)mask=new byte[TrailGrid.Size*TrailGrid.Size*4];
                        grid.Raster(tile,mask);
                        Upload(item,mask);item.revision=tile.revision;
                    }
                    Blit(item.image,x,y,side,origin);
                }
            }finally{GUI.color=before;}
        }
    }
    void ReleaseTrails(){
        if(bigTrail!=null)bigTrail.Release();
        if(miniTrail!=null)miniTrail.Release();
        bigTrail=miniTrail=null;trailWarning=false;
    }
    void TrailMap(bool small,Rect bounds,Vector2 origin,float zoomValue){
        if(!trailWarning){
            try{
                if(small){
                    if(miniTrail==null)miniTrail=new TrailLayer(true,CanShow);
                    miniTrail.Draw(profile.path,visibilityStamp,bounds,origin,zoomValue);
                }else{
                    if(bigTrail==null)bigTrail=new TrailLayer(false,CanShow);
                    bigTrail.Draw(profile.path,visibilityStamp,bounds,origin,zoomValue);
                }
                return;
            }catch(Exception err){
                ReleaseTrails();trailWarning=true;
                Logger.LogWarning("轨迹图层暂时改用逐段绘制。"+err.GetType().Name);
            }
        }
        for(int i=small?Math.Max(1,profile.path.Count-900):1;i<profile.path.Count;i++){
            var a=profile.path[i-1];var b=profile.path[i];
            if(!TrailRecorder.Connected(a,b)||!CanShow(a.area))continue;
            var p=origin+a.At*zoomValue;var q=origin+b.At*zoomValue;
            if(bounds.Contains(p)||bounds.Contains(q))Line(p,q,small?1.5f:2,new Color(.54f,.72f,.98f,.57f));
        }
    }
    void PollSave(){
        if(historyWriter.Busy)return;
        Exception e=historyWriter.TakeError();
        if(e!=null){
            dirty=true;saveAt=now+7;
            Logger.LogWarning("轨迹写入失败，保留原文件并稍后重试。"+e.GetType().Name);
        }
    }
    void Save(){
        if(!dirty || readOnly || profile==null || slot<1)return;
        if(historyWriter.Submit(profilePath,profile)){dirty=false;saveAt=now+7;}
        else saveAt=now; // Send the newest snapshot as soon as the pending one finishes.
    }
    // Lifecycle barriers only. Normal gameplay never waits for disk I/O.
    void FlushProfile(){
        historyWriter.Wait();PollSave();
        if(!dirty || readOnly || profile==null || slot<1)return;
        Save();historyWriter.Wait();
        var error=historyWriter.TakeError();
        if(error==null && !dirty)return;
        try{Write(profilePath,profile);dirty=false;}
        catch(Exception ex){dirty=true;Logger.LogError("轨迹未能写入，原文件已保留。"+ex.GetType().Name);}
    }
}
}
