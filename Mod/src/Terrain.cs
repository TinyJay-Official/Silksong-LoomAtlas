using System;
using System.Collections.Generic;
using UnityEngine;

namespace Loom {
public sealed partial class Atlas {
    // Fill the union of tile colliders before drawing edges. Adjacent chunks share no visible seam.
    sealed class TerrainSheet {
        internal Pin pin;
        internal bool wide;
        internal Texture2D paper;
        internal float sx,ox,oy;
        internal int w,h;
        // One bit per 8 x 8 block keeps destination captions clear of floor edges.
        bool[] edges;
        internal bool Clear(Rect r,float width,float height){
            int left=Math.Max(0,(int)(r.xMin*w/width)/8);
            int right=Math.Min(w/8-1,(int)(r.xMax*w/width)/8);
            int top=Math.Max(0,(int)(r.yMin*h/height)/8);
            int bottom=Math.Min(h/8-1,(int)(r.yMax*h/height)/8);
            for(int y=top;y<=bottom;y++)for(int x=left;x<=right;x++)
                if(edges[x+y*(w/8)])return false;
            return true;
        }
        internal Vector2 Screen(float x,float y,float width,float height){
            return new Vector2((ox+x*sx)*width/w,(oy-y*sx)*height/h);
        }
        internal void Drop(){
            if(paper)UnityEngine.Object.Destroy(paper);
            pin=null;paper=null;edges=null;
        }
        internal void Build(Pin p,bool all){
            if(pin==p && paper && wide==all)return;
            Drop();pin=p;wide=all;w=984;h=480;
            var room=p.room;
            float span=Mathf.Max(1,room.w),rise=Mathf.Max(1,room.h);
            float fit=Mathf.Min((w-56)/span,(h-58)/rise);
            sx=all?fit:Mathf.Max(20f,fit*1.3f);
            float mx=Mathf.Min(span*.5f,(w*.5f-26)/sx),my=Mathf.Min(rise*.5f,(h*.5f-28)/sx);
            float cx=all?span*.5f:Mathf.Clamp(p.x,mx,span-mx);
            float cy=all?rise*.5f:Mathf.Clamp(p.y,my,rise-my);
            ox=w*.5f-cx*sx;oy=h*.5f+cy*sx;
            bool[] ground=new bool[w*h];
            var intersections=new List<int>(32);
            foreach(var poly in room.lines){
                if(poly.Length<6)continue;
                float low=h+1,high=-1;
                for(int i=1;i<poly.Length;i+=2){
                    float t=oy-poly[i]*sx;low=Mathf.Min(low,t);high=Mathf.Max(high,t);
                }
                int start=Math.Max(0,(int)Math.Floor(low)),last=Math.Min(h-1,(int)Math.Ceiling(high));
                for(int y=start;y<=last;y++){
                    float py=(oy-y-.5f)/sx;
                    intersections.Clear();
                    for(int a=0,b=poly.Length-2;a+1<poly.Length;b=a,a+=2){
                        float ya=poly[a+1],yb=poly[b+1];
                        if((ya>py)==(yb>py))continue;
                        float x=poly[a]+(poly[b]-poly[a])*((py-ya)/(yb-ya));
                        intersections.Add(Mathf.RoundToInt(ox+sx*x));
                    }
                    intersections.Sort();
                    for(int i=0;i+1<intersections.Count;i+=2){
                        int l=Math.Max(0,intersections[i]),r=Math.Min(w,intersections[i+1]);
                        for(int x=l;x<r;x++)ground[y*w+x]=true;
                    }
                }
            }
            edges=new bool[w*h/64];uint grain=3907;
            var pixels=new Color32[w*h];
            var gold=new Color32(254,223,160,255);
            var ice=new Color32(162,192,205,255);
            var shade=new Color32(49,63,80,255);
            var dark=new Color32(9,12,23,255);
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                int k=x+y*w;
                grain=unchecked(1664525u*grain+1013904223u);int noise=(int)(grain>>30);
                Color32 c;
                if(ground[k]){
                    bool top=y>=3 && !ground[k-w*3];
                    bool edge=(y<h-2 && !ground[k+w*2]) || (x>=2 && !ground[k-2]) || (x<w-2&&!ground[k+2]);
                    bool rim=(y>=8 && !ground[k-8*w]) || (y<h-6 && !ground[k+w*6]) || (x>=6 && !ground[k-6]) || (x<w-6&&!ground[k+6]);
                    if(top||edge)edges[(x>>3)+(y>>3)*(w/8)]=true;
                    if(top)c=gold;else if(edge)c=ice;else if(rim)c=shade;
                    else{
                        int q=(x+y)%14<2?6:0;
                        c=new Color32((byte)(12+q+noise),(byte)(16+q+noise),(byte)(29+q+noise),255);
                    }
                }else if(x<ox || x>ox+span*sx || y>oy || y<oy-rise*sx)c=dark;
                else{
                    int v=18-(Math.Abs(x-w/2)*11/(w/2)+Math.Abs(y-h/2)*7/(h/2))+noise;
                    if(y<h-6 && ground[k+w*6])v+=8;
                    c=new Color32((byte)(18+v),(byte)(32+v*2),(byte)(49+v*2),255);
                }
                pixels[(h-1-y)*w+x]=c;
            }
            paper=new Texture2D(w,h,TextureFormat.RGBA32,true);
            paper.name="Loom room";paper.filterMode=FilterMode.Trilinear;paper.wrapMode=TextureWrapMode.Clamp;
            paper.SetPixels32(pixels);paper.Apply(true,true);
        }
    }
    readonly TerrainSheet[] terrain={new TerrainSheet(),new TerrainSheet()};
    void ReleaseTerrain(){foreach(var m in terrain)m.Drop();}
    void Sketch(Pin p,Rect frame){
        var r=p.room;float w=frame.width,h=frame.height;
        var layer=terrain[wideGuide?1:0];layer.Build(p,wideGuide);
        GUI.BeginGroup(frame);
        try{
            var full=new Rect(0,0,w,h);GUI.DrawTexture(full,layer.paper);
            Func<float,float,Vector2> project=(x,y)=>layer.Screen(x,y,w,h);
            var focus=project(p.x,p.y);
            bool expanded=w>600;
            float factor=expanded?1.45f:1;
            float compassSize=MapControls.BenchDiameter(expanded?31:21,pinScale.Value,wideGuide?.84f:1.1f);
            var gates=new List<Vector2>();
            var labels=new List<string>();
            var avoid=new List<Rect>{At(focus,expanded?72:41)};
            var hpos=here==r.s && hero?project(hero.transform.position.x,hero.transform.position.y):new Vector2(-100,-100);
            if(full.Contains(hpos))avoid.Add(At(hpos,32*factor));
            foreach(var g in r.exits){
                var at=project(g.x,g.y);
                if(!full.Contains(at) || gates.Exists(m=>Dist(m,at)<264*factor*factor) || Dist(at,focus)<370*factor*factor)continue;
                gates.Add(at);
                float s=15*factor;
                avoid.Add(At(at,s+6));
                Tint(Seal(),At(at,s+3),ink);Gem(at.x,at.y,s,aqua,false);Gem(at.x,at.y,s*.44f,aqua,true);
                if(expanded){
                    var dest=Find(g.to);
                    var area=dest!=null?dest.main:null;
                    labels.Add(area!=null && !string.IsNullOrEmpty(area.label) && CanShow(area.name)?area.label:null);
                }
            }
            if(expanded){
                foreach(var q in r.pins){
                    if(q==p || q.locked || !(q.Service || q.cat=="任务板" || q.cat=="地图商人" || q.cat=="商铺") || !visible.Contains(q))continue;
                    var at=project(q.x,q.y);
                    var rect=At(at,36);
                    if(!full.Contains(rect.min)||!full.Contains(rect.max)||avoid.Exists(t=>t.Overlaps(rect)))continue;
                    avoid.Add(rect);Symbol(q,at,(q.kind=="bench" || q.cat=="长椅")?compassSize:29,false,false);
                }
                for(int i=0;i<gates.Count;i++){
                    string label=labels[i];if(label==null)continue;
                    var at=gates[i];float bw=Mathf.Clamp(label.Length*15+21,64,172);
                    for(int place=0;place<4;place++){
                        float x=place<2?Mathf.Clamp(at.x-bw*.5f,6,w-bw-6):place==2?at.x+17:at.x-17-bw;
                        var box=new Rect(x,place==0?at.y-42:place==1?at.y+17:at.y-12,bw,24);
                        if(!full.Contains(box.min) || !full.Contains(box.max) || avoid.Exists(t=>t.Overlaps(box)) || !layer.Clear(box,w,h))continue;
                        avoid.Add(new Rect(box.x-3,box.y-3,bw+6,30));
                        RectFill(box,Ghost(ink,.83f));Hair(box.x+5,box.yMax-1,bw-10,Ghost(aqua,.36f));
                        Text(box,label,14,aqua,TextAnchor.MiddleCenter);break;
                    }
                }
            }
            if(full.Contains(hpos) && Dist(hpos,focus)>280*factor*factor)Symbol("hero",hpos,compassSize);
            if(r.lines.Length==0){
                Text(new Rect(6,h-30,w-12,24),"此房间仅有定位信息",14,fade,TextAnchor.MiddleCenter);
            }
            float side=expanded?55:37;
            Tint(Mist(),At(focus,side*1.75f),Ghost(sun,.29f));
            Destination(focus,side*1.24f);
            Tint(Seal(),At(focus,14*factor),ink);Gem(focus.x,focus.y,12*factor,sun,true);
            Hair(1,0,w-2,bronze);Hair(1,h-1,w-2,bronze);
        }finally{GUI.EndGroup();}
    }
}
}
