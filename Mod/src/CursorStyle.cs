using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using UnityEngine;
using BepInEx.Configuration;
using Stroke=Loom.CursorArt.State;
namespace Loom {
public sealed partial class Atlas {
    public enum Crosshair { 绢翼, 弦月, 经典 }
    ConfigEntry<Crosshair> cursorStyle;
    ConfigEntry<float> cursorSize;
    ConfigEntry<bool> softwareMouse;
    readonly Texture2D[,] tipsArt=new Texture2D[2,5];
    bool artFailed;
    readonly MarkLayout layout=new MarkLayout();
    readonly List<int> hitIds=new List<int>();
    Pin lastFocus;
    float selectedAt;
    void ConfigurePointer(){
        cursorStyle=Config.Bind("指针","外观",Crosshair.绢翼,"绢翼带有细卷纹，弦月更简洁。经典保留原十字环和系统鼠标。");
        cursorSize=Config.Bind("指针","大小",1f,new ConfigDescription("只改变指针外观，不改变点击范围。",new AcceptableValueRange<float>(.80f,1.45f)));
        softwareMouse=Config.Bind("指针","地图内使用自定义鼠标",true,"指针仅在地图画布内接管鼠标。菜单和筛选栏始终保留系统箭头。");
    }
    bool modern{get{return !artFailed && cursorStyle!=null && cursorStyle.Value!=Crosshair.经典;}}
    bool MouseArt(){
        return !padMode && modern && softwareMouse.Value && opened && !modal && !browseList && !settings &&
            Application.isFocused && zone.Contains(mouse) && tipsArt[StyleIndex,0]!=null;
    }
    int StyleIndex{get{return cursorStyle.Value==Crosshair.弦月?1:0;}}
    Texture2D PenTip(Stroke type){
        int s=(int)type,style=s<2?StyleIndex:0;
        if(tipsArt[style,s])return tipsArt[style,s];
        const int n=CursorArt.Size;
        var raw=new byte[n*n*4];
        using(var data=typeof(Atlas).Assembly.GetManifestResourceStream("Loom.tip"+(style*5+s)))
        using(var zip=new GZipStream(data,CompressionMode.Decompress)){
            int offset=0;
            while(offset<raw.Length){
                int count=zip.Read(raw,offset,raw.Length-offset);
                if(count==0)throw new InvalidDataException("指针资源不完整");
                offset+=count;
            }
        }
        var pixels=new Color32[n*n];
        for(int i=0,u=0;i<pixels.Length;i++,u+=4)
            pixels[i]=new Color32(raw[u],raw[u+1],raw[u+2],raw[u+3]);
        var t=new Texture2D(n,n,TextureFormat.RGBA32,true);
        t.name="Loom "+type;t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Trilinear;
        t.SetPixels32(pixels);t.Apply(true,true);tipsArt[style,s]=t;
        return t;
    }
    bool WarmPointer(){
        if(!modern || tipsArt[StyleIndex,0])return false;
        try{
            if(!tipsArt[0,3])PenTip(Stroke.Destination);
            else if(!tipsArt[0,2])PenTip(Stroke.Pan);
            else if(!tipsArt[StyleIndex,1])PenTip(Stroke.Focus);
            else if(!tipsArt[0,4])PenTip(Stroke.Spark);
            else PenTip(Stroke.Drift);
        }catch(Exception e){artFailed=true;Logger.LogWarning("已切回经典指针 "+e.GetType().Name);}
        return true;
    }
    void PreparePointer(){
        if(!modern || tipsArt[StyleIndex,0])return;
        try{
            PenTip(Stroke.Destination);PenTip(Stroke.Pan);PenTip(Stroke.Focus);PenTip(Stroke.Spark);PenTip(Stroke.Drift);
        }catch(Exception e){artFailed=true;Logger.LogWarning("已切回经典指针 "+e.GetType().Name);}
    }
    void ReleasePointer(){
        foreach(var t in tipsArt)if(t)Destroy(t);
    }
    void Destination(Vector2 point,float size){
        if(!modern||!tipsArt[0,(int)Stroke.Destination]){Symbol("pointer",point,size);return;}
        Tint(PenTip(Stroke.Destination),At(point,size),Color.white);
    }
    void DrawAim(Vector2 at,bool hover,Vector2 hit,bool overHero,float compassSize){
        if(!Application.isFocused || !opened || settings || modal||browseList)return;
        if(!modern || !tipsArt[StyleIndex,0]){
            if(padMode&&!overHero)Symbol("pointer",at,68);
            return;
        }
        if(!padMode&&!MouseArt())return;
        float scale=cursorSize.Value;
        bool pan=dragging&&!touchScroll;
        if(pan){Tint(PenTip(Stroke.Pan),At(at,62*scale),Color.white);lastFocus=null;return;}
        // Snap only the ornamental halo. The true mouse and stick position never moves.
        if(hover&&!overHero){
            float t=Mathf.Clamp01((now-selectedAt)*9.0f);
            float focusSize=Mathf.Max(70*scale,67)+(1-t)*(1-t)*8;
            Tint(PenTip(Stroke.Focus),At(hit,focusSize),Color.white);
            if(Dist(at,hit)>100)Tint(PenTip(Stroke.Spark),At(at,47*scale),Ghost(cream,.98f));
        }else if(overHero){
            Tint(PenTip(Stroke.Drift),At(at,compassSize*1.52f),Ghost(cream,.60f));
        }else{
            float size=(padMode?55:49)*scale;
            Tint(PenTip(Stroke.Drift),At(at,size),Color.white);
            Tint(PenTip(Stroke.Spark),At(at,size),Color.white);
        }
    }
    static Rect ClipMap(Rect f){return new Rect(f.x+1,f.y+1,f.width-2,f.height-2);}
    void LayoutPins(Rect bounds,Vector2 origin,float magnification,bool small){
        if(!layout.Begin(small,origin.x,origin.y,bounds.width,bounds.height,magnification,visible.Count))return;
        // Give tracked markers the group icon, preserving the hit positions of every member.
        // Insert the chosen goal first, even when several task icons overlap.
        var main=Watching && !MutedMarks && watch!=null?(target??watch.point):null;
        int lead=main!=null && markedQuest.Contains(main)?visible.IndexOf(main):-1;
        if(lead>=0){
            var preferred=origin+main.xy*magnification;
            if(bounds.Contains(preferred))layout.Add(lead,preferred.x,preferred.y,main.done,!main.done && profile.manual.Count>0 && profile.manual.Contains(main.id));
        }
        for(int pass=markedQuest.Count==0?1:0;pass<2;pass++)
        for(int i=0;i<visible.Count;i++){
            if(i==lead)continue;
            if(markedQuest.Count!=0 && (pass==0)!=markedQuest.Contains(visible[i]))continue;
            var p=origin+visible[i].xy*magnification;
            if(bounds.Contains(p)){
                var entry=visible[i];
                layout.Add(i,p.x,p.y,entry.done,!entry.done && profile.manual.Count>0 && profile.manual.Contains(entry.id));
            }
        }
    }
    // Call with coordinates local to the clip. Highlighted search results paint on top.
    Pin PointAt(Vector2 pos,Vector2 origin,float magnification,out int hit,out int overlap){
        hit=layout.Resolve(pos.x,pos.y,hitIds);
        Pin head=hit<0?null:visible[layout.points[layout.groups[hit].head].id];
        overlap=hitIds.Count;
        if(highlight!=null && Permitted(highlight)){
            Vector2 h=origin+highlight.xy*magnification;
            if(h.x>=0&&h.y>=0&&h.x<zone.width-2&&h.y<zone.height-2&&Dist(h,pos)<=441){
                bool included=false;
                foreach(int index in hitIds)if(visible[index]==highlight){included=true;break;}
                if(!included)overlap++;
                return highlight;
            }
        }
        return head;
    }
    Pin MapPointAt(Vector2 m){
        var frame=ClipMap(zone);if(!frame.Contains(m))return null;
        var origin=frame.size*.5f-center*zoom;
        LayoutPins(new Rect(Vector2.zero,frame.size),origin,zoom,false);
        int hit,count;return PointAt(m-frame.position,origin,zoom,out hit,out count);
    }
    void PickDisplayed(Vector2 m){
        if(!ClipMap(zone).Contains(m))return;
        options.Clear();var first=MapPointAt(m);
        if(first==null){Say("请对准地图图标");return;}
        options.Add(first);
        foreach(int i in hitIds)if(visible[i]!=first)options.Add(visible[i]);
        if(options.Count==1){Show(first);return;}
        menuIndex=menuTop=0;pickerPointer=mouse;
    }
}
}
