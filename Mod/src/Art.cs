using System;
using System.Collections.Generic;
using UnityEngine;
namespace Loom {
public sealed partial class Atlas {
    static readonly Color ink=new Color32(10,9,19,255),pane=new Color32(28,25,42,252),line=new Color32(78,76,97,255),fade=new Color32(175,172,189,255),cream=new Color32(242,239,230,255),sun=new Color32(246,213,160,255),aqua=new Color32(160,219,212,255),berry=new Color32(248,146,138,255),slate=new Color32(92,108,124,255);
    GUIStyle label;
    readonly Dictionary<string,Texture2D> glyphs=new Dictionary<string,Texture2D>();
    static void RectFill(Rect r,Color c){
        var b=GUI.color;c.a*=b.a;GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=b;
    }
    static void Box(Rect r,Color bg,Color rim){
        RectFill(r,rim);RectFill(new Rect(r.x+1,r.y+1,r.width-2,r.height-2),bg);
    }
    void Text(Rect r,string s,int sz,Color c,TextAnchor align=TextAnchor.MiddleLeft,bool bold=false,bool wrap=false){
        if(label==null)label=new GUIStyle(GUI.skin.label){font=font,clipping=TextClipping.Clip,richText=false,padding=new RectOffset()};
        label.fontSize=sz;label.alignment=align;label.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;label.normal.textColor=c;label.wordWrap=wrap;
        GUI.Label(r,s??"",label);
    }
    void Tag(Rect r,string title,bool lit=false,bool can=true){
        Button(r,title,lit,can);
    }
    static void Line(Vector2 a,Vector2 b,float size,Color c){
        var d=b-a;float length=d.magnitude;
        if(length<.1f)return;
        // Draw runs in group-local coordinates. Rotating IMGUI's global matrix loses nested clip offsets.
        var w=Mathf.Abs(d.x);var h=Mathf.Abs(d.y);
        int runs=Mathf.Clamp(Mathf.CeilToInt(Mathf.Min(w,h)/Mathf.Max(1.1f,size*.82f)),1,160);
        var step=d/runs;var t=a;
        for(int i=0;i<runs;i++){
            RectFill(new Rect(Mathf.Min(t.x,t.x+step.x)-size*.5f,Mathf.Min(t.y,t.y+step.y)-size*.5f,Mathf.Abs(step.x)+size,Mathf.Abs(step.y)+size),c);t+=step;
        }
    }
    static bool Between(float x,float a,float b){return x>=a && x<=b;}
    static bool Rune(int i,float x,float y){
        float u=Math.Abs(x),v=Math.Abs(y),r=x*x+y*y;
        switch(i){
        case 0:return (u<17 && (Between(y,2,6) || Between(y,-11,-5))) || (Between(u,10,14)&& Between(y,4,13)) || (Between(u,14,18)&&Between(y,-3,3));
        case 1:return (u<11 && Between(y,-8,13) && r<198 && (u>6 || y>6)) || (u<17 && Between(y,-12,-8)) || (u<4 && Between(y,-18,-11));
        case 2:return u+v*.82f<15 && (u+v*.82f>10 || u+v<4);
        case 3:return r<205&& r>101 || (u<2.5f && v<19) || (v<2.5f && u<19);
        case 4:return (y>0 && (u-7)*(u-7)+(y-5)*(y-5)<62) || (y<=0 && u<14+y);
        case 5:return r<198 && y>-6 && !((u-6)*(u-6)+(y-2)*(y-2)<14) || (Between(y,-12,-4)&&u<9&& (u>5||u<2));
        case 6:return u<12&&v<15&&(u>8||y>10) || v<2 && u<10 || x>=-3 && Math.Abs(x+v-6)<3&&v<10;
        case 7:return x*x+(y-8)*(y-8)<42 || (y<0&&y>-12&&x*x+(y+13)*(y+13)<153);
        case 8:return Math.Abs(u-v)<3&&u<13 || y>4&&Math.Abs(u+y-18)<3 && u<15;
        case 9:return r<187&&r>105 || u<3 && v<8;
        case 10:return (u<4&&Between(y,-8,7))|| (u<3&&Between(y,-15,-11)) || (r<185&&r>85&&y>2&&x>-7);
        case 11:return (u<15 && y<12 && y>-14 && ((x+12)*(x+12)+(y+5)*(y+5)<58||(x-12)*(x-12)+(y+5)*(y+5)<58)) || (r<74);
        case 12:return u<16 && Math.Abs(y-x*.9f)<4 && x>=-6 || (x>=-16 && x<0&& Math.Abs(y+x*.85f+8)<3);
        case 15:return ((x-3)*(x-3)+y*y*2.35f<180 && (x-8)*(x-8)+(y+2)*(y+2)>6) || (x<-7&&x>-18&&v<-x*.58f);
        case 13:return (r>265&&r<337) || (u<2&&v>12&&v<25) || (v<2&&u>12&&u<25) || (r<7);
        default:return (u<16 && v<16 && u+v<20 && (Mathf.Min(u,v)<4 || u+v>15));
        }
    }
    Texture2D Icon(string cat){
        Texture2D tex;if(glyphs.TryGetValue(cat,out tex))return tex;
        int shape=2;Color tint=sun;
        switch(cat){
        case "钓鱼点":case "垂钓物品":shape=15;tint=aqua;break;
        case "长椅":shape=0;tint=new Color32(135,211,255,255);break;
        case "气流管站":case "钟道车站":case "码头":shape=1;tint=aqua;break;
        case "纹章":case "能力":case "丝灵技能":shape=3;tint=new Color32(204,170,255,255);break;
        case "面具碎片":case "丝之心":case "丝线轴":case "生命茧":shape=4;tint=cream;break;
        case "首领":case "强敌":case "战斗场地":case "敌群":shape=5;tint=berry;break;
        case "出入口":case "快速通道":case "传送门":case "机关门":case "隐藏通路":case "单向通路":shape=6;tint=new Color32(153,174,209,255);break;
        case "地图商人":case "角色":case "商铺":shape=7;tint=new Color32(216,190,250,255);break;
        case "工具":case "易碎墙壁":case "工艺金属":case "机关":case "升降机":shape=8;tint=new Color32(246,175,126,255);break;
        case "念珠宝箱":case "念珠矿脉":case "钱袋":shape=9;break;
        case "任务道具":case "任务板":case "任务":case "试炼":shape=10;tint=aqua;break;
        case "蚤群":case "花苞":case "苔莓":shape=11;tint=new Color32(162,225,147,255);break;
        case "auto":case "hand":shape=12;tint=cat=="auto"?(Color)new Color32(111,234,170,255):sun;break;
        case "pointer":shape=13;tint=sun;break;
        case "hero":shape=14;tint=cream;break;
        }
        tex=new Texture2D(64,64,TextureFormat.RGBA32,true);var p=new Color32[4096];
        for(int v=0;v<64;v++)for(int u=0;u<64;u++){
            float x=u-31.5f,y=v-31.5f,r=Mathf.Sqrt(x*x+y*y);
            bool fg=Rune(shape,x,y);Color val=Color.clear;
            if(shape==13){
                if(fg)val=tint;
                else if(Mathf.Abs(r-17)<4 || (Mathf.Min(Mathf.Abs(x),Mathf.Abs(y))<4&&r<25&&r>10))val=ink;
            }else if(shape==12 || shape==14){
                if(r<30)val=(r>=22&&r<=25 || fg)?tint:ink;
            }else if(fg && r<30)val=tint;
            p[u+64*v]=val;
        }
        tex.SetPixels32(p);tex.Apply(true,true);tex.filterMode=FilterMode.Trilinear;tex.wrapMode=TextureWrapMode.Clamp;
        glyphs[cat]=tex;return tex;
    }
    void Symbol(string k,Vector2 pt,float diameter,bool dull=false){
        if(k=="hero" && idleFrames>0 && artWork==null){Compass(pt,diameter);return;}
        if(artWork!=null && k!="hero" && k!="auto" && k!="hand" && k!="pointer"){
            Gem(pt.x,pt.y,diameter*.55f,dull?slate:sun,true);return;
        }
        if(DrawArt(Lookup(categoryArt,k),pt,diameter,dull))return;
        var c=GUI.color;if(dull)GUI.color=new Color(.48f,.48f,.48f,.86f);
        GUI.DrawTexture(new Rect(pt.x-diameter*.5f,pt.y-diameter*.5f,diameter,diameter),Icon(k));GUI.color=c;
    }
}
}
