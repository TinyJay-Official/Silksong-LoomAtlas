using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
namespace Loom {
public sealed partial class Atlas {
    Pin landing;
    bool transit;
    void TravelHooks(){
        Patch(AccessTools.DeclaredMethod(typeof(GameManager),"FindEntryPoint"),"ResolveLoomLanding",false);
        Patch(AccessTools.DeclaredMethod(typeof(HeroController),"EnterSceneDreamGate"),"Landed",true);
    }
    bool TravelOn{get{return fastTravel!=null && fastTravel.Value;}}
    // Use the exact same save-dependent access test as the map. Manual ticks, a
    // reference coordinate and a moving bench can never authorize a landing.
    bool VerifiedStop(Pin p){
        return p!=null && p.room!=null && p.Service && !p.locked && !p.Approx &&
               p.n!="RestBench_Boat" && p.n!="TrapBench" && Access(p);
    }
    bool CanTeleport(Pin p){
        return TravelOn && p!=null && p.area!=null && p.area.seen && allowed.Contains(p) && VerifiedStop(p);
    }
    string Block(Pin p){
        if(!TravelOn)return TravelState.Disabled;
        bool exists=p!=null && p.Service && p.room!=null && p.area!=null && p.area.seen && allowed.Contains(p);
        bool fixedPoint=exists && p.n!="RestBench_Boat" && p.n!="TrapBench" && !p.Approx;
        string reason=TravelState.Destination(true,p==null?null:p.kind,exists,fixedPoint,fixedPoint && VerifiedStop(p));
        return reason==""?CurrentTravelState():reason;
    }
    string CurrentTravelState(){
        bool changing=gm && gm.IsInSceneTransition;
        if(!Playing)return TravelState.Reason(false,changing,0,false,false,false,false,false);
        return TravelState.Reason(true,changing,pd.health,pd.atBench,pd.isInventoryOpen,gm.isPaused,
            ToolItemManager.IsInCutscene,hero.BlockSceneTransition);
    }
    void TravelDenied(Pin p,string why){
        Say(why);
        if(debug.Value)Logger.LogInfo("传送取消 · "+here+" → "+(p!=null && p.room!=null?p.room.s:"?")+" · "+why);
    }
    public void Go(Pin p){
        if(transit || !opened)return;
        var denial=Block(p);if(denial!=""){TravelDenied(p,denial);return;}
        transit=true;Close();StartCoroutine(MoveTo(p));
    }
    IEnumerator MoveTo(Pin p){
        try{
            yield return null;yield return null;
            float deadline=now+1.25f;
            while(TravelOn && Playing && now<deadline && CurrentTravelState()=="" && (!hero.CanInput() || Time.timeScale<=0))yield return null;
            var state=Playing?Block(p):CurrentTravelState();
            var why=TravelState.AfterClose(state,Playing && hero.CanInput(),Time.timeScale);
            if(why!=""){TravelDenied(p,why);yield break;}
            if(here==p.room.s){Drop(hero,p);yield break;}
            landing=p;
            gm.BeginSceneTransition(new GameManager.SceneLoadInfo{SceneName=p.room.s,EntryGateName="dreamGate",EntrySkip=true,EntryDelay=0f});
            deadline=now+28;
            while(now<deadline && (landing!=null || gm.IsInSceneTransition))yield return null;
            if(landing!=null){Logger.LogWarning("未确认抵达");Say("未确认抵达，请检查当前位置");}
            if(Playing)gm.FadeSceneIn();
        }finally{landing=null;transit=false;}
    }
    static Vector2 Position(Pin p){return new Vector2(p.x,p.y+(p.kind=="bench"?.85f:.45f));}
    static bool ResolveLoomLanding(string __0,UnityEngine.SceneManagement.Scene __1,ref Vector2? __result){
        if(!inst || inst.landing==null || __0!="dreamGate")return true;
        if((__1.IsValid()?__1.name:inst.here)!=inst.landing.room.s)return true;
        __result=Position(inst.landing);return false;
    }
    static void Landed(HeroController __instance){
        if(!inst || inst.landing==null || inst.landing.room.s!=inst.here)return;
        inst.Drop(__instance,inst.landing);inst.landing=null;
    }
    void Drop(HeroController hc,Pin p){
        recorder.Break();
        var aim=Position(p);
        foreach(var hit in Physics2D.RaycastAll(new Vector2(p.x,p.y+1.65f),Vector2.down,4.5f,1<<8)){
            if(hit.collider && !hit.collider.isTrigger && hit.normal.y>.65f){aim.y=hit.point.y+1.55f;break;}
        }
        var body=hc.GetComponent<Rigidbody2D>();
        if(body){body.linearVelocity=Vector2.zero;body.position=aim;}
        Vector3 exact=new Vector3(aim.x,aim.y,hc.transform.position.z);
        hc.transform.position=exact;hc.SetHazardRespawn(exact,hc.cState.facingRight);
        if(debug.Value)Logger.LogInfo("抵达 "+p.room.s+" "+aim);
    }
}
}
