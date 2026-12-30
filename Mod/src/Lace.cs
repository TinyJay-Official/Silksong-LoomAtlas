using System;
using UnityEngine;
namespace Loom {
public sealed partial class Atlas {
    static Rect At(Vector2 p,float d){return new Rect(p.x-d*.5f,p.y-d*.5f,d,d);}
    static void Tint(Texture t,Rect b,Color tint){
        Color c=GUI.color;tint.a*=c.a;GUI.color=tint;GUI.DrawTexture(b,t);GUI.color=c;
    }
    static Color Ghost(Color c,float alpha){c.a=alpha;return c;}
    static Texture2D seal,edge,veil,haze,spindle,trim,petal,lozenge,tick,foot;
    static Texture2D Image(int w,int h,Func<float,float,Color> pixel){
        var obj=new Texture2D(w,h,TextureFormat.RGBA32,true);
        var data=new Color32[w*h];
        for(int j=0;j<h;j++)for(int i=0;i<w;i++)data[j*w+i]=pixel((i+.5f)*2/w-1,(j+.5f)*2/h-1);
        obj.SetPixels32(data);obj.Apply(true,true);obj.filterMode=FilterMode.Trilinear;obj.wrapMode=TextureWrapMode.Clamp;
        return obj;
    }
    static Color Feather(float a){return new Color(1,1,1,Mathf.Clamp01(a));}
    static Texture2D Seal(){if(!seal)seal=Image(96,96,(x,y)=>Feather((.99f-x*x-y*y)*11));return seal;}
    static Texture2D Edge(){if(!edge)edge=Image(96,96,(x,y)=>Feather(1.6f-33*Mathf.Abs(Mathf.Sqrt(x*x+y*y)-.94f)));return edge;}
    // Draw tapered mirrored pen strokes in local units, once per session.
    sealed class Filament {
        int w,h;Color32[] px;
        const int k=3;
        internal Filament(int width,int height){w=width*k;h=height*k;px=new Color32[w*h];}
        internal void Dot(float x,float y,float r){
            x=w*.5f+x*k;y=h*.5f-y*k;r*=k;
            int l=Mathf.Max(0,(int)(x-r-1)),u=Mathf.Min(w-1,(int)(x+r+1));
            for(int v=Mathf.Max(0,(int)(y-r-1));v<=Mathf.Min(h-1,(int)(y+r+1));v++)
            for(int a=l;a<=u;a++){
                float f=r+.5f-Mathf.Sqrt((v+.5f-y)*(v+.5f-y)+(a+.5f-x)*(a+.5f-x));
                if(f<=0)continue;
                var j=(h-1-v)*w+a;var b=(byte)Mathf.RoundToInt(255*Mathf.Min(1,f));
                if(px[j].a<b)px[j]=px[(h-v)*w-a-1]=new Color32(255,255,255,b);
            }
        }
        internal void Pen(float x,float y,float a,float b,float c,float d,float u,float v,float width){
            int n=24+Mathf.CeilToInt((Mathf.Abs(x-a)+Mathf.Abs(a-c)+Mathf.Abs(c-u)+Mathf.Abs(y-b)+Mathf.Abs(b-d)+Mathf.Abs(d-v))*3);
            for(int i=0;i<=n;i++){
                float t=(float)i/n,q=1-t,s=q*q*q,e=t*t*t;
                Dot(s*x+3*q*t*(q*a+t*c)+e*u,s*y+3*q*t*(q*b+t*d)+e*v,.13f+width*(4*q*t));
            }
        }
        internal Texture2D Bake(){
            var t=new Texture2D(w,h,TextureFormat.RGBA32,true);
            t.SetPixels32(px);t.Apply(true,true);t.filterMode=FilterMode.Trilinear;t.wrapMode=TextureWrapMode.Clamp;return t;
        }
    }
    static System.Collections.IEnumerator inkSteps;
    static bool StepPattern(){
        if(foot)return false;
        if(inkSteps==null)inkSteps=MakePattern();
        if(inkSteps.MoveNext())return true;
        inkSteps=null;return false;
    }
    static void Pattern(){while(StepPattern()){}}
    static void ReleasePattern(){
        inkSteps=null;
        foreach(var tex in new[]{seal,edge,veil,haze,spindle,trim,petal,lozenge,tick,foot})
            if(tex)Destroy(tex);
        seal=edge=veil=haze=spindle=trim=petal=lozenge=tick=foot=null;
    }
    static System.Collections.IEnumerator MakePattern(){
        Func<float,float,Color> shade=(x,y)=>{
            float n=(Mathf.PerlinNoise(3.9f*x+8,5*y+6)-.5f)*.04f;
            float light=Mathf.Clamp01(1-x*x*.73f-y*y*.58f+n*6);
            return Color.Lerp(new Color(.016f,.011f,.035f,.994f),new Color(.114f,.105f,.167f,.987f),light);
        };
        const int w=384,h=256;
        var pixels=new Color32[w*h];
        for(int j=0;j<h;j++){
            for(int i=0;i<w;i++)pixels[j*w+i]=shade((i+.5f)*2/w-1,(j+.5f)*2/h-1);
            if(j%16==15)yield return null;
        }
        veil=new Texture2D(w,h,TextureFormat.RGBA32,true);
        veil.SetPixels32(pixels);veil.Apply(true,true);veil.filterMode=FilterMode.Trilinear;veil.wrapMode=TextureWrapMode.Clamp;
        yield return null;
        haze=Image(256,96,(x,y)=>Feather(Mathf.Pow(1-Mathf.Abs(x),.55f)*(1-y*y)*.96f));
        yield return null;
        spindle=Image(384,8,(x,y)=>Feather(Mathf.Sqrt(Mathf.Max(0,1-x*x))*(1-Mathf.Abs(y))));
        lozenge=Image(72,72,(x,y)=>Feather((.87f-Mathf.Abs(x)-Mathf.Abs(y))*16));
        tick=Image(72,72,(x,y)=>Feather((.088f-Mathf.Abs(Mathf.Abs(x)+Mathf.Abs(y)-.80f))*20));
        yield return null;
        var a=new Filament(310,43);
        a.Pen(0,16,1,-1,22,-3,14,-16,1.36f);
        a.Pen(0,13,7,2,25,10,32,-11,.76f);
        a.Pen(5,10,15,5,36,17,54,-4,.86f);
        a.Pen(23,3,62,17,66,-12,106,0,.47f);
        a.Pen(39,3,58,-7,77,-10,86,-8,.55f);
        a.Pen(57,-3,62,-2,104,9,151,0,.34f);
        a.Pen(17,4,29,2,22,-7,32,-11,1.3f);
        a.Pen(18,4,25,4,18,-7,32,-11,.32f);
        a.Pen(14,-15,14,-5,1,-5,0,5,.46f);
        a.Pen(0,-13,0,-7,4,-4,0,1,1.1f);a.Dot(0,17,1.1f);
        a.Dot(40,-4,1.6f);a.Dot(46,-7,.86f);a.Dot(90,2,1.3f);a.Dot(95,3,.68f);
        trim=a.Bake();
        yield return null;
        var b=new Filament(204,24);
        b.Pen(0,10,2,0,12,-2,9,-9,1.14f);b.Pen(1,9,9,-1,26,8,35,-5,.64f);
        b.Pen(15,2,35,1,40,-6,63,0,.48f);b.Pen(32,0,62,4,77,0,100,0,.34f);
        b.Pen(0,4,2,-1,1,-1,0,-5,.92f);b.Dot(22,-3,1.16f);b.Dot(56,3,1);
        petal=b.Bake();
        yield return null;
        var f=new Filament(140,30);
        f.Pen(0,10,10,-3,40,9,65,-7,.64f);f.Pen(4,11,20,-2,27,14,42,1,.55f);
        f.Pen(0,9,3,3,9,2,9,-7,.96f);f.Pen(6,-2,21,2,21,-11,34,-8,.6f);f.Dot(0,-5,1.8f);
        foot=f.Bake();
    }
    static readonly Color silk=new Color32(235,232,223,255),bronze=new Color32(188,170,144,255);
    static void Gem(float x,float y,float d,Color c,bool filled){
        Tint(filled?lozenge:tick,At(new Vector2(x,y),d),c);
    }
    static void Hair(float x,float y,float w,Color c){
        Tint(spindle,new Rect(x,y-1,w,2),c);
    }
    static void Crest(Rect r,bool high=false){
        Pattern();
        float x=r.x,y=r.y,u=r.xMax,v=r.yMax,w=r.width,h=r.height;
        float length=Mathf.Min(w*.72f,300);
        var accent=high?sun:silk;
        RectFill(new Rect(x-3,y-3,w+6,h+6),new Color(.008f,.006f,.02f,.65f));
        Tint(veil,r,Color.white);
        var dim=Ghost(accent,.38f);
        RectFill(new Rect(x+1,y+2,1,h-4),dim);RectFill(new Rect(u-2,y+2,1,h-4),dim);
        Hair(x,y+2,w,accent);Hair(x,v-3,w,accent);
        Hair(x+11,y+7,w-22,dim);Hair(x+11,v-8,w-22,dim);
        Tint(trim,new Rect(r.center.x-length*.5f,y-18,length,38),accent);
        Tint(foot,new Rect(r.center.x-69,v-17,138,29),accent);
        foreach(float s in new[]{x+1,u-1}){
            Gem(s,y+3,12,accent,true);Gem(s,v-4,12,accent,true);
            Gem(s,y+16,6,accent,true);Gem(s,v-17,6,accent,true);
            Gem(s,r.center.y,14,dim,false);
        }
    }
    static void FocusBand(Rect r,bool lit,Color color){
        Tint(haze,r,Ghost(color,lit?.29f:.12f));
        Hair(r.x+4,r.y+1,r.width-8,Ghost(color,lit?.69f:.24f));
        Hair(r.x+4,r.yMax-2,r.width-8,Ghost(color,lit?.69f:.24f));
    }
    static void FrameMap(Rect f,bool small){
        var c=Ghost(silk,.74f);
        Hair(f.x,f.y,f.width,c);Hair(f.x,f.yMax-1,f.width,c);
        foreach(float x in new[]{f.x+1,f.xMax-1}){
            RectFill(new Rect(x,f.y+1,1,f.height-2),Ghost(silk,.31f));
            Gem(x,f.y+1,small?7:13,c,true);Gem(x,f.yMax-2,small?7:13,c,true);
        }
        if(!small){
            Tint(trim,new Rect(f.center.x-143,f.y-19,286,40),silk);
            Tint(petal,new Rect(f.center.x-103,f.yMax-12,206,24),bronze);
        }
    }
    void Button(Rect r,string text,bool lit,bool enabledButton){
        Pattern();
        bool hover=enabledButton && !padMode && r.Contains(mouse);
        Color pen=lit?sun:hover?silk:fade;
        FocusBand(r,lit||hover,enabledButton?pen:slate);
        if(lit||hover){Gem(r.x+10,r.center.y,9,pen,true);Gem(r.xMax-10,r.center.y,9,pen,true);}
        Text(r,text,17,enabledButton?(lit?sun:cream):slate,TextAnchor.MiddleCenter,lit);
    }
}
}
