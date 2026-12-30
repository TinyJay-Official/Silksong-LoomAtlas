using System;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Loom {
public sealed partial class Atlas {
    System.Collections.IEnumerator Capture(Pin p){
        yield return new WaitForEndOfFrame();
        if(opened || settings || !Playing || target!=p || here!=p.room.s)yield break;
        Texture2D full=null,small=null;RenderTexture rt=null,old=RenderTexture.active;
        try{
            int w=Screen.width,h=Screen.height;
            full=new Texture2D(w,h,TextureFormat.RGB24,false);full.ReadPixels(new Rect(0,0,w,h),0,0);full.Apply();
            int tw=Mathf.Min(1600,w),th=Mathf.RoundToInt((float)h*tw/w);
            rt=RenderTexture.GetTemporary(tw,th,0);Graphics.Blit(full,rt);RenderTexture.active=rt;
            small=new Texture2D(tw,th,TextureFormat.RGB24,false);small.ReadPixels(new Rect(0,0,tw,th),0,0);small.Apply();
            string folderPath=Path.Combine(user,"images");Directory.CreateDirectory(folderPath);
            string file=Path.Combine(folderPath,p.id+".png");
            if(File.Exists(file))File.Move(file,file+"."+DateTime.UtcNow.Ticks+".bak");
            File.WriteAllBytes(file,small.EncodeToPNG());Say("已保存个人定位图 · "+p.text);
        }catch(Exception err){Logger.LogWarning(err.GetType().Name);Say("定位图保存失败");}
        finally{RenderTexture.active=old;if(rt)RenderTexture.ReleaseTemporary(rt);if(small)Destroy(small);if(full)Destroy(full);}
    }
    void Card(Pin p){
        Typeset(p,What(p),418);
        var b=panel;var controls=new CardLayout(b);float x=b.x+20,y=b.y,w=b.width-40;
        Crest(b,true);Symbol(p,new Vector2(x+22,y+39),44,p.locked,false);
        Text(new Rect(x+55,y+16,w-101,47),p.text,Mathf.Clamp((int)((w-103)/Math.Max(1,p.text.Length)),15,23),sun,TextAnchor.MiddleLeft,true);
        Text(controls.close,"×",30,cream,TextAnchor.MiddleCenter);
        Text(new Rect(x,y+55,w,33),Venue(p)+"   /   "+FilterBook.Label(p.cat)+"      "+StateText(p),16,p.done?aqua:fade);
        if(HasGallery){
            var frame=controls.picture;
            DrawGallery(p,frame);
            string hint=PhotoCaption+(padMode?"     ↑ ↓ 切图     A 放大":"     滚轮切图     单击放大");
            Text(new Rect(x,y+298,w,30),hint,15,IsPhoto?sun:aqua);
        }else Text(new Rect(x,y+91,w,35),MissingScene(p),16,fade);
        ReadGuide(p);
        float bottom=b.yMax;
        bool manual=profile.manual.Contains(p.id);
        Tag(controls.mark,p.done&&!manual?"已自动记录":(padMode?"RB    ":"C    ")+(manual?"取消标记":"手动标记"),manual,!p.done||manual);
        if(target==p)Tag(controls.route,padMode?"取消引路   X":"取消引路   N",true);
        else{
            var key=controls.route;
            bool hover=!padMode && key.Contains(mouse);
            FocusBand(key,hover,hover?sun:fade);
            bool story=StoryTrip(p);
            string action=story?"仅标记":"开启引路";
            Text(new Rect(key.x,key.y,key.width,25),action+(padMode?"   X":"   N"),16,cream,TextAnchor.MiddleCenter,hover);
            Text(new Rect(key.x,key.y+24,key.width,21),story?StoryNotice(p):RouteNotice,13,sun,TextAnchor.MiddleCenter);
        }
        if(p.Service){
            var why=Block(p);Tag(controls.teleport,why==""?(padMode?"Y    快速传送":"T    快速传送"):why,why=="",why=="");
        }else if(HasGallery)Text(new Rect(x,bottom-62,w,43),IsPhoto && photos[page].label!=null?"实景仅供定位，角色与物品随进度变化":"绿色为游戏记录，金色为手动标记",15,fade);
    }
}
}
