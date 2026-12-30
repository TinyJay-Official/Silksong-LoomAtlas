using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Newtonsoft.Json;
namespace Loom {
public sealed partial class Atlas {
    sealed class DropSite {public string q,s,n,persist;public float x,y;public bool loot;}
    readonly HashSet<Pin> questCandidates=new HashSet<Pin>(),markedQuest=new HashSet<Pin>();
    readonly Dictionary<string,List<Pin>> hunts=new Dictionary<string,List<Pin>>();
    readonly HashSet<Pin> corpseSites=new HashSet<Pin>();
    readonly Dictionary<Pin,HashSet<string>> variants=new Dictionary<Pin,HashSet<string>>();
    bool Permitted(Pin p){return p!=null && (allowed.Contains(p)||questCandidates.Contains(p));}
    void IncludeGoal(Pin p){
        if(!allowed.Add(p))return;
        eligible.Add(p);total[p.cat]++;
    }
    // Supplemental candidates are never placed in a user's filter list, nor assigned a copied guide.
    void ReadQuestSites(){
        var path=Path.Combine(folder,"quest-sites.json");
        if(!File.Exists(path))return;
        try{
            var input=JsonConvert.DeserializeObject<DropSite[]>(File.ReadAllText(path));
            var additions=new List<Pin>();
            foreach(var v in input){
                if(v==null || string.IsNullOrEmpty(v.s)||string.IsNullOrEmpty(v.n)||string.IsNullOrEmpty(v.q))continue;
                Floor room;
                if(!levels.TryGetValue(v.s,out room)||!(v.x>0&&v.y>0&&v.x<room.w&&v.y<room.h))continue;
                var pos=new Vector2(v.x,v.y);
                var same=variants.Keys.FirstOrDefault(z=>z.room==room && z.hunt==v.q && Dist(new Vector2(z.x,z.y),pos)<.64f);
                if(same!=null){variants[same].Add(v.n);if(v.loot)corpseSites.Add(same);continue;}
                var model=room.pins.FirstOrDefault(z=>z.kind=="fight" && z.n==v.n && z.cat!="首领" && all.Contains(z));
                var p=v.q!="Extractor Blue Worms" && v.q!="Huntress Quest" && model!=null && model.hunt==null && model.mark==null && Dist(new Vector2(model.x,model.y),pos)<.64f ? model : null;
                if(p==null){
                    var key=string.Format(CultureInfo.InvariantCulture,"hunt_{0}_{1}_{2:F3}_{3:F3}",v.q,v.s,v.x,v.y);
                    p=new Pin{id=key,n=v.n,x=v.x,y=v.y,room=room,cat=model==null?"敌群":model.cat,kind="fight",
                        loc=model==null?"":model.loc,title=v.q=="Crow Feathers"?"鸦虫出没地":v.q=="Extractor Blue Worms"?"生质血提取点":v.q=="Huntress Quest"?"内脏采集点":"任务猎物",key="",pid=v.persist??"",desc="",flag="",q="",routeOnly=true};
                    additions.Add(p);
                }
                p.hunt=v.q;if(v.loot)corpseSites.Add(p);variants[p]=new HashSet<string>{v.n};
            }
            all.AddRange(additions);
            Logger.LogInfo("任务掉落点 "+variants.Count+" 处，已合并同位置变体");
        }catch(Exception e){Logger.LogWarning("未能读取任务掉落点，使用原生标记 "+e.GetType().Name);}
    }
    // Observe only loaded objects. No changes to enemy state, saved items or quest counters.
    sealed class Contact {
        internal HealthManager unit;
        internal Pin site;
        internal bool live;
    }
    readonly List<Contact> contacts=new List<Contact>();
    readonly HashSet<Pin> localHunts=new HashSet<Pin>(),living=new HashSet<Pin>(),depleted=new HashSet<Pin>();
    readonly Dictionary<Gate,List<TransitionPoint>> localDoors=new Dictionary<Gate,List<TransitionPoint>>();
    readonly HashSet<Gate> closedDoors=new HashSet<Gate>(),walked=new HashSet<Gate>(),avoid=new HashSet<Gate>();
    float observeAfter,rescanAfter;
    bool scanned,wasResting,watchingRoom;
    readonly Dictionary<string,HashSet<string>> huntRooms=new Dictionary<string,HashSet<string>>();
    void AddHuntRoom(string quest,string room){
        HashSet<string> rooms;
        if(!huntRooms.TryGetValue(quest,out rooms))huntRooms.Add(quest,rooms=new HashSet<string>());
        rooms.Add(room);
    }
    bool HuntHere(string quest){
        HashSet<string> rooms;
        return quest!=null && huntRooms.TryGetValue(quest,out rooms) && rooms.Contains(here);
    }
    bool NeedsLoot(){
        if(Watching && !MutedMarks && !NeedsAdvice(profile.wish) && HuntHere(profile.wish) &&
           (watch==null || watch.id!=profile.wish || !watch.ready))return true;
        if(TaskPage)foreach(var row in wishes)if(!row.ready && !NeedsAdvice(row.id) && HuntHere(row.id))return true;
        return false;
    }
    void StopRoomWatch(){
        if(!watchingRoom)return;
        watchingRoom=false;contacts.Clear();living.Clear();lastLiving.Clear();localHunts.Clear();
        remains.Clear();dropped.Clear();findLootAt=0;
    }
    void ResetPassages(){
        ClearLocks();walked.Clear();depleted.Clear();avoid.Clear();localDoors.Clear();closedDoors.Clear();
        contacts.Clear();living.Clear();localHunts.Clear();scanned=watchingRoom=false;wasResting=false;
        remains.Clear();dropped.Clear();findLootAt=0;ResetAffinity();
    }
    void ObservePassage(string from){
        Floor old;
        if(!transit && !string.IsNullOrEmpty(from) && levels.TryGetValue(from,out old) && !string.IsNullOrEmpty(gm.entryGateName)){
            Gate found=null;
            foreach(var g in old.exits){
                if(g.to!=here || g.dest!=gm.entryGateName)continue;
                if(found!=null){found=null;break;}
                found=g;
            }
            // Learn only the direction crossed. Never assume a return trip is possible.
            if(found!=null && located && old.main!=null && Dist(Project(old,Owner(old,found.x,found.y),found.x,found.y),player)<2500)walked.Add(found);
        }
        ClearLocks();contacts.Clear();localHunts.Clear();living.Clear();closedDoors.Clear();localDoors.Clear();
        remains.Clear();dropped.Clear();findLootAt=0;
        depleted.RemoveWhere(p=>p.room.s==here);
        scanned=watchingRoom=false;observeAfter=now+.38f;rescanAfter=0;
        previewEpoch++;
    }
    static bool Living(HealthManager unit){
        return unit && unit.gameObject.activeInHierarchy && unit.hp>0 && !unit.isDead && !unit.HasClearedItemDrops;
    }
    static string ActorName(string n){
        if(n.EndsWith("(Clone)",StringComparison.Ordinal))n=n.Substring(0,n.Length-7).TrimEnd();
        int i=n.LastIndexOf(" (",StringComparison.Ordinal);
        int suffix;
        return i>0 && n.EndsWith(")",StringComparison.Ordinal) && int.TryParse(n.Substring(i+2,n.Length-i-3),out suffix)?n.Substring(0,i):n;
    }
    static readonly System.Reflection.FieldInfo extractable=HarmonyLib.AccessTools.Field(typeof(HealthManager),"isBluebloodExtractable");
    static readonly System.Reflection.FieldInfo noMeat=HarmonyLib.AccessTools.Field(typeof(HealthManager),"dontDropMeat");
    void MatchUnit(HealthManager unit){
        if(!unit || unit.gameObject.scene.name!=here)return;
        string key=ActorName(unit.name);
        Pin best=null;float least=float.MaxValue;
        foreach(var p in localHunts){
            HashSet<string> names;
            if(p.n!=key && (!variants.TryGetValue(p,out names)||!names.Contains(key)))continue;
            float d=Dist(unit.transform.position,new Vector2(p.x,p.y));
            if(d<least){best=p;least=d;}
        }
        if(best==null)return;
        // The loot table may change with enemy forms. Never rely on the journal kill counter.
        // Blueblood is extracted from a live enemy. It is not a normal item drop.
        bool drop=best.hunt=="Extractor Blue Worms" && extractable!=null && (bool)extractable.GetValue(unit);
        if(best.hunt=="Huntress Quest"){
            if(noMeat==null || (bool)noMeat.GetValue(unit) || least>256f || gm.IsMemoryScene())return;
            drop=true;
        }
        if(!drop && !corpseSites.Contains(best))foreach(var item in unit.EnumerateItemDrops())if(item && item.name==best.hunt){drop=true;break;}
        if(!drop && !corpseSites.Contains(best) && variants.ContainsKey(best) && !unit.isDead)return;
        contacts.Add(new Contact{site=best,unit=unit,live=Living(unit)});
    }
    void IndexLocalTargets(Floor floor,bool doors,bool units){
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(!scene.IsValid() || !scene.isLoaded || scene.name!=here)return;
        if(doors){localDoors.Clear();StartLocks(floor);}
        if(units && !watchingRoom){
            localHunts.Clear();
            foreach(var batch in hunts.Values)foreach(var p in batch)if(p.room==floor)localHunts.Add(p);
        }
        if(localHunts.Count==0 && !doors)return;
        contacts.Clear();
        foreach(var root in scene.GetRootGameObjects()){
            if(doors)AddLocks(root);
            if(doors)foreach(var door in root.GetComponentsInChildren<TransitionPoint>(true)){
                foreach(var gate in floor.exits){
                    if(door.name!=gate.n || door.targetScene!=gate.to || door.entryPoint!=gate.dest)continue;
                    List<TransitionPoint> list;
                    if(!localDoors.TryGetValue(gate,out list))localDoors.Add(gate,list=new List<TransitionPoint>());
                    list.Add(door);
                }
            }
            if(units && localHunts.Count>0)foreach(var unit in root.GetComponentsInChildren<HealthManager>(true)){
                try{MatchUnit(unit);}catch(Exception err){if(debug.Value)Logger.LogWarning("无法识别敌人 "+err.GetType().Name);}
            }
        }
        scanned=true;watchingRoom=units;rescanAfter=now+4f;
    }
    static readonly System.Reflection.FieldInfo lootList=HarmonyLib.AccessTools.Field(typeof(CorpseItems),"pickupItems");
    static readonly System.Reflection.FieldInfo lootObject=HarmonyLib.AccessTools.Field(typeof(CorpseItems),"pickupObject");
    static System.Reflection.FieldInfo lootValue;
    static readonly System.Reflection.FieldInfo takenField=HarmonyLib.AccessTools.Field(typeof(CollectableItemPickup),"activatedRead");
    static bool LooseItem(CollectableItemPickup pickup){
        // The object can stay enabled in the pool long after a successful collection.
        return pickup && pickup.isActiveAndEnabled && (takenField==null || !true.Equals(takenField.GetValue(pickup)));
    }
    static string LootKey(SavedItem item){return item?item.name:"";}
    readonly List<CorpseItems> remains=new List<CorpseItems>();
    readonly List<CollectableItemPickup> dropped=new List<CollectableItemPickup>();
    readonly HashSet<Pin> lastLiving=new HashSet<Pin>();
    float findLootAt;
    void MatchDrop(SavedItem item,Vector2 pos){
        if(!item)return;
        string key=LootKey(item);
        Pin best=null;float dist=55*55;
        foreach(var p in localHunts){
            if(living.Contains(p) || (p.hunt!=key && !((p.hunt=="Crow Feathers" && key=="Crow Feather") ||
                (p.hunt=="Rock Rollers" && key=="Rock Roller Item") || (p.hunt=="Fine Pins" && key=="Fine Pin") ||
                (p.hunt=="Pilgrim Rags" && key=="Pilgrim Rag") || (p.hunt=="Song Pilgrim Cloaks" && key=="Song Pilgrim Cloak") ||
                (p.hunt=="Roach Killing" && key=="Roach Corpse Item"))))continue;
            float d=Dist(pos,new Vector2(p.x,p.y));if(d<dist){best=p;dist=d;}
        }
        if(best!=null)living.Add(best);
    }
    // Pooled pickups may stay in Unity's persistent scene while active. Keep
    // the room and item constraints in MatchDrop, and forget objects at transitions.
    bool InDropScene(Component item){
        if(!item || !item.gameObject.activeInHierarchy)return false;
        string scene=item.gameObject.scene.name;
        return scene==here || scene=="DontDestroyOnLoad";
    }
    void UpdateDrops(bool refresh){
        if(localHunts.Count==0)return;
        if(refresh || now>=findLootAt || findLootAt==0){
            remains.Clear();dropped.Clear();
            foreach(var item in UnityEngine.Object.FindObjectsByType<CorpseItems>(FindObjectsSortMode.None))
                if(InDropScene(item))remains.Add(item);
            foreach(var item in UnityEngine.Object.FindObjectsByType<CollectableItemPickup>(FindObjectsSortMode.None))
                if(InDropScene(item))dropped.Add(item);
            findLootAt=opened?now+7f:now+1.8f;
        }
        foreach(var item in dropped)if(LooseItem(item))MatchDrop(item.Item,item.transform.position);
        if(lootList==null)return;
        foreach(var corpse in remains){
            if(!corpse || !corpse.gameObject.activeInHierarchy)continue;
            var pickup=lootObject==null?null:lootObject.GetValue(corpse) as Component;
            if(pickup && !pickup.gameObject.activeInHierarchy)continue;
            var items=lootList.GetValue(corpse) as System.Collections.IList;
            if(items==null || items.Count==0)continue;
            foreach(var entry in items){
                if(entry==null)continue;
                if(lootValue==null)lootValue=HarmonyLib.AccessTools.Field(entry.GetType(),"Item");
                if(lootValue!=null)MatchDrop(lootValue.GetValue(entry) as SavedItem,corpse.transform.position);
            }
        }
    }
    void ObserveTargets(){
        if(pd.atBench && !wasResting && depleted.Count!=0){depleted.Clear();eventDirty=true;}
        wasResting=pd.atBench;
        if((!Watching || MutedMarks) && !TaskPage && target==null){StopRoomWatch();return;}
        if(now<observeAfter || transit || gm.RespawningHero || pd.health<=0)return;
        observeAfter=now+.28f;
        try{
            Floor floor;
            if(!levels.TryGetValue(here,out floor))return;
            bool first=!scanned,units=NeedsLoot();
            if(!units)StopRoomWatch();
            bool entering=units && !watchingRoom;
            bool rescan=units && !opened && now>=rescanAfter;
            if(first || entering || rescan)IndexLocalTargets(floor,first,units);
            if(!scanned || (entering && !watchingRoom))return;
            bool changed=CheckLocks() || first || entering;
            foreach(var pair in localDoors){
                bool active=false;
                foreach(var door in pair.Value)if(door && door.isActiveAndEnabled && !door.isInactive && door.targetScene==pair.Key.to && door.entryPoint==pair.Key.dest){active=true;break;}
                changed|=active?closedDoors.Remove(pair.Key):closedDoors.Add(pair.Key);
            }
            if(!units){if(changed)eventDirty=true;return;}
            lastLiving.Clear();lastLiving.UnionWith(living);living.Clear();
            bool fallen=false;
            foreach(var entry in contacts){
                bool active=Living(entry.unit);
                if(active)living.Add(entry.site);
                if(active!=entry.live){entry.live=active;fallen|=!active;changed=true;}
                if(!active && (!entry.unit || entry.unit.isDead || entry.unit.hp<=0))depleted.Add(entry.site);
            }
            foreach(var p in living)depleted.Remove(p);
            if(localHunts.Count!=0){
                try{UpdateDrops(first || entering || fallen);}
                catch(Exception err){findLootAt=now+5;if(debug.Value)Logger.LogWarning("掉落信息暂不可读 "+err.GetType().Name);}
            }
            if(fallen)findLootAt=now+.26f;
            changed|=!lastLiving.SetEquals(living);
            if(changed)eventDirty=true;
        }catch(Exception e){
            scanned=watchingRoom=false;observeAfter=now+5;ClearLocks();closedDoors.Clear();localHunts.Clear();
            if(debug.Value)Logger.LogWarning("暂用静态目标 "+e.GetType().Name);
        }
    }
    bool AvailableSite(Pin p){
        if(string.IsNullOrEmpty(p.hunt))return true;
        if(scanned && watchingRoom && localHunts.Contains(p))return living.Contains(p);
        if(p.hunt=="Extractor Blue Worms"){
            if(Saved(p.storage??p.room.s,p.pid))return false;
            if(p.room.s.StartsWith("Bay_",StringComparison.Ordinal) && !Reached(p.room.s))return false;
        }
        if(p.room.s=="Room_CrowCourt" && here!=p.room.s && !Reached(p.room.s))return false;
        return !depleted.Contains(p);
    }
}
}
