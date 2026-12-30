using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HarmonyLib;
using HutongGames.PlayMaker;
namespace Loom {
public sealed partial class Atlas {
    readonly HashSet<string> acquired=new HashSet<string>();
    // Bind the actual pickup before the bell drops. A detached pickup can roll under a
    // different dropper, so distance alone is not sufficient evidence of its origin.
    readonly Dictionary<CollectableItemPickup,string> bellSources=new Dictionary<CollectableItemPickup,string>();
    static string SourceAt(Transform node,string scene){
        for(Transform t=node;t;t=t.parent){
            string result=BellOwner(scene,t.name);
            if(result!=null)return result;
        }
        return null;
    }
    readonly Dictionary<string,FsmInt> rockCounter=new Dictionary<string,FsmInt>();
    readonly HashSet<string> rocksStarted=new HashSet<string>();
    readonly Dictionary<string,GeoRockData> probeRocks=new Dictionary<string,GeoRockData>();
    readonly Dictionary<string,FsmBool> inRoom=new Dictionary<string,FsmBool>();
    string trackRoom;
    float warmUp;
    void Watch(){
        Patch(AccessTools.DeclaredMethod(typeof(CollectableItemPickup),"DoPickupAction"),"PickupFinished",true);
    }
    void NewRoom(){
        recorder.Break();
        acquired.Clear();bellSources.Clear();inRoom.Clear();rockCounter.Clear();rocksStarted.Clear();
        trackRoom=here;warmUp=now+.3f;
    }
    // A successful action can precede writing the scene's persistent state.
    static void PickupFinished(CollectableItemPickup __instance,bool __result){
        if(!__result || !inst || !inst.enabled || inst.profile==null || !__instance)return;
        try{
            if(inst.here!=inst.trackRoom)return;
            var f=inst.Find(inst.here);if(f==null)return;
            var obj=__instance.gameObject;
            var scene=obj.scene.name;
            if(scene!=f.s && !scene.StartsWith(f.s+"_",StringComparison.OrdinalIgnoreCase))return;
            var persist=obj.GetComponent<PersistentBoolItem>();
            string pid=persist?persist.GetId():null;
            if(string.IsNullOrEmpty(pid))pid=obj.name;
            Vector2 hit=obj.transform.position;
            bool bell=__instance.Item && (__instance.Item.name=="Shiny Bell Goomba" || __instance.Item.name=="Silver Bellclapper");
            if(bell){
                string exact;
                if(!inst.bellSources.TryGetValue(__instance,out exact))exact=SourceAt(obj.transform,f.s);
                if(exact!=null && f.pins.Any(v=>v.id==exact && IsBellSource(v))){
                    inst.acquired.Add(exact);
                    inst.dirty|=inst.profile.found.Add("bell/"+exact);inst.scanAt=inst.now;return;
                }
                // Do not credit an arbitrary neighbour if a scene variant cannot be resolved.
                inst.scanAt=inst.now;return;
            }
            var matches=f.pins.Where(p=>!p.Service && !IsBellSource(p) && (p.pid==pid || (p.pid=="" && p.n==obj.name && p.kind!="exit"))).OrderBy(p=>Dist(new Vector2(p.x,p.y),hit)).ToList();
            if(matches.Count>0){
                var p=matches[0];
                float dist=Dist(new Vector2(p.x,p.y),hit);
                if(matches.Count==1 || dist<36f){
                    inst.acquired.Add(p.id);
                }
            }
            inst.scanAt=inst.now;
        }catch(Exception e){inst.Logger.LogWarning("读取拾取状态失败 "+e.GetType().Name);}
    }
    void Observe(){
        if(here!=trackRoom || warmUp<0 || now<warmUp)return;
        warmUp=-1;
        var f=Find(here);if(f==null)return;
        var room=hero.gameObject.scene;
        var currentScene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(currentScene.name==here)room=currentScene;
        if(!room.IsValid() || !room.isLoaded || room.name!=here)return;
        // Read only the current scene. Never call a game's save or refresh method to probe status.
        var watchIds=new HashSet<string>(f.pins.Where(p=>p.pid!="" && (p.cat=="任务道具" || p.cat=="花苞" || p.cat=="苔莓" || p.cat=="面具碎片" || p.cat=="丝线轴" || p.cat=="记忆锁坠" || p.cat=="念珠宝箱")).Select(p=>p.pid));
        bool rocks=f.pins.Any(p=>p.kind=="geo");
        bool bells=here=="Belltown_04" || here=="Belltown_basement_03";
        if(watchIds.Count==0 && !rocks && !bells)return;
        foreach(var root in room.GetRootGameObjects()){
            if(bells)foreach(var pickup in root.GetComponentsInChildren<CollectableItemPickup>(true)){
                if(!pickup || !pickup.Item || (pickup.Item.name!="Shiny Bell Goomba" && pickup.Item.name!="Silver Bellclapper"))continue;
                string key=SourceAt(pickup.transform,here);
                if(key!=null)bellSources[pickup]=key;
            }
            if(rocks)foreach(var g in root.GetComponentsInChildren<GeoRock>(true)){
                var fsm=g.GetComponent<PlayMakerFSM>();
                var value=fsm!=null && fsm.FsmVariables!=null?fsm.FsmVariables.FindFsmInt("Hits"):null;
                if(value==null)continue;
                string id=g.geoRockData==null || string.IsNullOrEmpty(g.geoRockData.id)?g.name:g.geoRockData.id;
                rockCounter[id]=value;if(value.Value>0)rocksStarted.Add(id);
            }
            if(watchIds.Count==0)continue;
            foreach(var t in root.GetComponentsInChildren<PersistentBoolItem>(true)){
                string id=t.GetId();if(string.IsNullOrEmpty(id))id=t.name;
                if(!watchIds.Contains(id))continue;
                foreach(var fsm in t.GetComponents<PlayMakerFSM>()){
                    if(fsm.FsmVariables==null)continue;
                    var v=fsm.FsmVariables.FindFsmBool("Activated");
                    if(v!=null){inRoom[id]=v;break;}
                }
            }
        }
    }
    bool IsCollectedHere(Pin p){
        if(p.room.s!=trackRoom)return false;
        FsmBool active;
        return acquired.Contains(p.id) || (!string.IsNullOrEmpty(p.pid) && inRoom.TryGetValue(p.pid,out active) && active.Value);
    }
    static readonly Dictionary<string,System.Reflection.FieldInfo> bitFields=typeof(PlayerData).GetFields().Where(f=>f.FieldType==typeof(ulong)).ToDictionary(f=>f.Name);
    static bool HasBit(ulong value,int index){return index>=0 && index<64 && (value & (1UL<<index))!=0UL;}
    bool CollectedBit(Pin p){
        string[] pair=p.key.Split('|');System.Reflection.FieldInfo field;int ix;
        return pair.Length==2 && bitFields.TryGetValue(pair[0],out field) && int.TryParse(pair[1],out ix) && HasBit((ulong)field.GetValue(pd),ix);
    }
    bool IsBroken(Pin p){
        string id=string.IsNullOrEmpty(p.key)?p.n:p.key;
        FsmInt hits;
        if(p.room.s==trackRoom && rockCounter.TryGetValue(id,out hits)){
            if(hits.Value>0)rocksStarted.Add(id);
            else if(rocksStarted.Contains(id))return true;
        }
        if(SceneData.instance==null)return false;
        GeoRockData ask;
        if(!probeRocks.TryGetValue(p.id,out ask))probeRocks[p.id]=ask=new GeoRockData{sceneName=p.room.s,id=id};
        var state=SceneData.instance.FindMyState(ask);
        return state!=null && state.hitsLeft<=0;
    }
    bool FromQuest(string name){
        if(string.IsNullOrEmpty(name) || pd.QuestCompletionData==null)return false;
        var q=pd.QuestCompletionData.GetData(name);return q.IsCompleted||q.WasEverCompleted;
    }
    static string RewardLabel(Pin p){
        if(p.key=="Lifeblood Syringe" || p.key=="Extractor Blue")return "生质血注射器";
        if(string.IsNullOrEmpty(p.reward))return "";
        string r=p.reward.Contains("|")?Local(p.reward):p.reward;
        return FilterBook.Label(!string.IsNullOrEmpty(r)?r:p.cat);
    }
}
}
