using System;
using UnityEngine;
namespace Loom {
public sealed partial class Atlas {
    PathNode DeathNode(string scene,Vector2 pos,bool cocoon){
        var room=Find(scene);
        if(room==null || room.w<=0 || room.h<=0 || float.IsNaN(pos.x) || float.IsNaN(pos.y) ||
            Math.Abs(pos.x)>room.w+12 || Math.Abs(pos.y)>room.h+12 || pos.x< -12 || pos.y< -12)return null;
        var area=Owner(room,pos.x,pos.y);if(area==null)return null;
        var at=Project(room,area,pos.x,pos.y);
        var record=new PathNode{area=area.name,x=at.x,y=at.y,cocoon=cocoon};
        return TrailRecorder.Valid(record) && at!=Vector2.zero?record:null;
    }
    void RememberDeath(Vector2 pos){
        recorder.Break();
        var marker=DeathNode(here,pos,false);
        if(marker==null && located && previousScene==here && TrailRecorder.Valid(Node()))marker=Node();
        if(marker==null)return;
        profile.deaths.Add(marker);dirty=true;Save();
    }
    void RecoverCocoon(){
        if(TrailRecorder.LastDeath(profile.deaths)!=null || string.IsNullOrEmpty(pd.HeroCorpseScene) ||
           pd.HeroDeathScenePos==Vector2.zero)return;
        // A native cocoon can sit on a safe ledge away from the actual point of death.
        var marker=DeathNode(pd.HeroCorpseScene,pd.HeroDeathScenePos,true);
        if(marker==null)return;
        profile.deaths.Add(marker);dirty=true;Save();
    }
    void DrawDeath(PathNode marker,Vector2 actual,Rect bounds,bool small,Vector2 heroAt,float heroSize){
        var delta=actual-bounds.center;
        float edge=small?15:25,u,v;
        bool outside=TrailRecorder.OnEdge(delta.x,delta.y,bounds.width*.5f-edge,bounds.height*.5f-edge,out u,out v);
        Vector2 at=bounds.center+new Vector2(u,v);
        bool playerShown=located && CanShow(playerArea);
        float bubble=playerShown?heroSize*.5f+4:0;
        bool shifted=playerShown && DeathLayout.ClearPlayer(ref at.x,ref at.y,bounds.width,bounds.height,edge,
                heroAt.x,heroAt.y,bubble+(small?12:19));
        if(outside){
            Vector2 dir=delta.normalized,normal=new Vector2(-dir.y,dir.x);
            var tip=at+dir*(small?10:16);var tail=tip-dir*(small?5:8);
            Line(tip,tail+normal*(small?4:6),2,berry);Line(tip,tail-normal*(small?4:6),2,berry);
        }else if(shifted){
            var direction=(at-actual).normalized;
            var stem=actual+direction*Mathf.Max(0,bubble-Vector2.Distance(actual,heroAt));
            if(Vector2.Distance(stem,heroAt)<bubble)stem=heroAt+(at-heroAt).normalized*bubble;
            Line(at,stem,1.5f,berry);
        }
        float r=small?3:5;
        Tint(Seal(),At(at,small?17:27),ink);
        Tint(Edge(),At(at,small?17:27),berry);
        var diag=new Vector2(r,r);Line(at-diag,at+diag,small?2:3,berry);
        diag.x=-r;Line(at-diag,at+diag,small?2:3,berry);
        if(small || outside)return;
        float w=marker.cocoon?144:88;
        float left,top;
        if(!DeathLayout.Caption(at.x,at.y,bounds.width,bounds.height,w,heroAt.x,heroAt.y,bubble,out left,out top))return;
        var tag=new Rect(left,top,w,26);
        RectFill(tag,Ghost(ink,.92f));
        Text(tag,marker.cocoon?"上次死亡 · 遗茧":"上次死亡",14,berry,TextAnchor.MiddleCenter,true);
    }
}
}
