using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using System.Text.RegularExpressions;
namespace Loom {
public sealed partial class Atlas {
    // Both wishes use the same repeatable sources. The killing tool determines which counter changes.
    static bool Feast(string key){return key=="Huntress Quest" || key=="Huntress Quest Runt";}
    readonly List<Pin> journalTargets=new List<Pin>();
    // One row per game quest. A source is a possible pickup, not a unit of inventory progress.
    sealed class Wish {
        internal string id,title,counts="",description="",stageState;
        internal bool ready,board,textOnly;
        internal string advice="";
        internal List<Pin> choices;
        internal bool pickup,keepRoute;
        internal readonly List<Pin> available=new List<Pin>();
        internal readonly HashSet<string> fulfilled=new HashSet<string>();
        internal Pin point,planned;
        internal int plannedAt=-1;
        internal string kind,role;
        internal string checklist="";
        internal int stepsMet,stepsTotal,remaining;
        internal bool shipmentMissing,chapterComplete;
        internal string missing="";
        internal QuestKit kit;
    }
    readonly List<Wish> wishes=new List<Wish>(),hits=new List<Wish>();
    readonly Dictionary<string,List<Pin>> supplies=new Dictionary<string,List<Pin>>(),anchors=new Dictionary<string,List<Pin>>();
    readonly List<Pin> boards=new List<Pin>();
    readonly TravelGuide arrival=new TravelGuide();
    Wish watch;
    Pin arrivedPin;
    bool wishesKnown;
    float readAt;
    int lastQuestVersion;
    bool Watching{get{return profile!=null && !string.IsNullOrEmpty(profile.wish);}}
    bool taskDesk;
    bool TaskPage{get{return finding && taskDesk;}}
    static void Put(Dictionary<string,List<Pin>> group,string key,Pin p){
        if(string.IsNullOrEmpty(key))return;
        List<Pin> list;
        if(!group.TryGetValue(key,out list))group[key]=list=new List<Pin>();
        list.Add(p);
    }
    // These jobs have distinct noticeboard, objective and reward locations.
    // Use native scene / object ids, without assuming that a posting is a goal.
    readonly List<Pin> finalTrail=new List<Pin>(),citadelEnd=new List<Pin>();
    // Resolve game keys once. A marker may represent two successive story stages.
    static string StoryStage(Pin p){
        if(p.kind=="quest")return QuestId(p);
        if(p.cat=="主线任务"){
            switch(p.title){
            case "等候终局":return "Black Thread Pt1 Shamans";
            case "纺络王冕":return "Citadel Ascent Lift";
            case "苍白君主":return "Citadel Ascent Silk Defeat";
            case "指挥家的旋律":case "建筑师的旋律":case "管理员的旋律":return "Citadel Ascent Melodies";
            case "力量之心":case "森林之心":case "野性之心":return "Black Thread Pt5 Heart";
            }
        }
        return null;
    }
    static string SourceStage(Pin p){
        if(p.room.s=="Belltown_basement_03" && p.key=="Soul Snare")return "Soul Snare";
        if(!string.IsNullOrEmpty(p.q))return p.q;
        if(p.mark!=null && !string.IsNullOrEmpty(p.mark.need))return p.mark.need;
        if(p.cat=="任务道具"){
            if(p.key=="Journal")return "Journal";
            if(p.key=="Bay Lightning Shield")return "Obtain Lightning Shield";
            if(p.key=="Bay Wayfinder Stone")return "Bay Final Treasure";
        }
        return null;
    }
    readonly Dictionary<string,List<Pin>> objectives=new Dictionary<string,List<Pin>>();
    readonly Dictionary<string,List<Pin>> recipients=new Dictionary<string,List<Pin>>();
    readonly HashSet<Pin> objectivePins=new HashSet<Pin>();
    void IndexWishes(){
        kitSources.Clear();
        stageTargets.Clear();objectives.Clear();recipients.Clear();objectivePins.Clear();huntRooms.Clear();
        boards.Clear();supplies.Clear();anchors.Clear();hunts.Clear();finalTrail.Clear();citadelEnd.Clear();journalTargets.Clear();
        foreach(var p in all){
            IndexKitSource(p);
            if(p.cat=="任务板")boards.Add(p);
            if(string.IsNullOrEmpty(p.hunt) && p.kind=="fight" && p.n=="Crow" && p.room.s.StartsWith("Greymoor_",StringComparison.Ordinal)
               && !variants.Keys.Any(v=>v.room==p.room && v.hunt=="Crow Feathers" && Dist(new Vector2(v.x,v.y),new Vector2(p.x,p.y))<.64f))
                p.hunt="Crow Feathers";
            if(!string.IsNullOrEmpty(p.hunt)){Put(hunts,p.hunt,p);AddHuntRoom(p.hunt,p.room.s);}
            if(p.routeOnly){
                p.stage=p.hunt;
                if(p.hunt=="Huntress Quest"){
                    p.altStage="Huntress Quest Runt";Put(hunts,p.altStage,p);AddHuntRoom(p.altStage,p.room.s);
                }
                continue;
            }
            if(!p.related && p.mark!=null && !string.IsNullOrEmpty(p.mark.enemy) && (p.cat=="猎人日志" || MarkId(p)=="1116952"))
                journalTargets.Add(p);
            if(p.cat=="蚤群" && !p.related)Put(supplies,"Save the Fleas",p);
            if(p.cat=="黑线核心" && !p.related && !string.IsNullOrEmpty(p.pid))Put(supplies,"Destroy Thread Cores",p);
            if(!p.related && p.room.s=="Shadow_24"){
                if(MarkId(p)=="479242"){ finalTrail.Clear();finalTrail.Add(p); }
                else if(finalTrail.Count==0 && p.kind=="quest" && p.key=="Shakra Final Quest")finalTrail.Add(p);
            }
            if(p.room.s=="Cradle_03" && p.cat=="主线任务" && p.title=="苍白君主")citadelEnd.Add(p);
            if(!p.related && (p.cat=="商铺" || p.cat=="角色")){
                string recipient=QuestPlaces.Recipient(p.room.s,p.n,p.mark==null?p.title:p.mark.title);
                if(recipient!=null){Put(recipients,recipient,p);objectivePins.Add(p);}
            }
            if(!p.routeOnly && p.kind=="quest" && !string.IsNullOrEmpty(p.key)){
                if(p.room.s==RecipientRoom(p.key))TargetAt("Return:"+p.key,"交付人线索",p);
                if(p.room.s==OwnerRoom(p.key))TargetAt("Wall:"+p.key,"祈愿墙",p);
            }
            IndexStage(p);
            p.stageBackup=false;p.altStage=null;
            string need=SourceStage(p);
            p.stage=need;
            if(!string.IsNullOrEmpty(need)){
                // The gland comes from the alchemist, never from the enemies that supply blood.
                if(!p.related && MarkId(p)!="479433")Put(supplies,need,p);
            }
            else if(p.kind=="reward")p.stage=p.source;
            else if(p.cat=="主线任务" || p.cat=="任务"){
                p.stage=StoryStage(p);
                if(MarkId(p)=="479443")p.altStage="Pinstress Battle Pre";
                if(p.kind=="quest" && !string.IsNullOrEmpty(p.key) && p.key!=p.stage)p.altStage=p.key;
                if(p.room.s=="Room_Forge" && p.key=="Diving Bell Pt2 Ballow")p.altStage="Black Thread Pt2 Abyss";
                Put(anchors,p.stage,p);Put(anchors,p.altStage,p);
                if(p.kind=="quest" && !p.related && QuestPlaces.Role(p.key,p.room.s)!=null){
                    Put(objectives,p.key,p);objectivePins.Add(p);
                }
            }else if(p.mark!=null && !string.IsNullOrEmpty(p.mark.quest))p.stage=p.mark.quest;
        }
        // An accepted phase may only have a native pin even with the optional layer installed.
        foreach(var group in anchors.Values){
            if(!group.Any(p=>p.mark!=null && !p.related))
                foreach(var p in group)if(!p.related && p.mark==null)p.stageBackup=true;
        }
        // Native-only installations can lack supplemental objective points.
        foreach(var p in all){
            
            if(citadelEnd.Count==0 && p.room.s=="Cradle_03" && p.n=="Silk Boss")citadelEnd.Add(p);
        }
    }
    void ResetWatch(){
        proseStages.Clear();nextProse.Clear();hiddenMarks=clearedMarks=false;preference.Clear();markedQuest.Clear();wishes.Clear();hits.Clear();watch=null;arrivedPin=null;wishesKnown=false;readAt=0;arrival.Reset();
    }
    void StopWatch(){
        hiddenMarks=clearedMarks=false;avoid.Clear();markedQuest.Clear();profile.wish=null;watch=null;arrivedPin=null;arrival.Reset();
    }
    static readonly string[] soulIds={"Snare Soul Churchkeeper","Snare Soul Bell Hermit","Snare Soul Swamp Bug","Silk Snare"};
    static readonly string[] soulNames={"侍女之魂","隐者之魂","追寻者之魂","陷阱设置器"};
    static string SoulKey(Pin p){
        switch(p.room.s){
            case "Bonetown":return soulIds[0];
            case "Belltown_basement_03":return soulIds[1];
            case "Shadow_Bilehaven_Room":case "Shadow_18":return soulIds[2];
            case "Weave_14":return soulIds[3];
            default:return "";
        }
    }
    static string Plain(string s){
        return string.IsNullOrEmpty(s)?"":Regex.Replace(s.Replace("<br>"," ").Replace("\r"," ").Replace("\n"," "),"<[^>]+>","").Trim();
    }
    static readonly string[] festivalNames={"跳蚤耍耍","跳蚤溜溜","跳蚤蹦蹦"};
    static string IngredientName(string key){
        switch(key){
            case "Mossberry Stew":return "苔莓浓汤";
            case "Vintage Nectar":return "陈年蜜露";
            case "Courier Supplies Gourmand":return "送货员的熏肉";
            case "Coral Ingredient":return "硬壳果";
            case "Pickled Roach Egg":return "腌淤秽蛆";
            default:return null;
        }
    }
    string BellSummary(){
        var left=new List<string>(5);
        if(!pd.bellShrineBoneForest)left.Add("髓骨洞窟");
        if(!pd.bellShrineWilds)left.Add("远野");
        if(!pd.bellShrineGreymoor)left.Add("灰沼");
        if(!pd.bellShrineBellhart)left.Add("钟心镇");
        if(!pd.bellShrineShellwood)left.Add("壳木林");
        return left.Count==0?"五口古钟均已敲响 · 返回巨扉圣门":"未响 · "+string.Join("、",left.ToArray());
    }
    Wish ReadWish(FullQuestBase q){
        string name=q.DisplayName;
        var row=new Wish{id=q.name,title=Plain(name)};
        if(row.title.Length==0)row.title=row.id;
        try{
            row.ready=q.GetIsReadyToTurnIn(false);
            row.board=row.ready && q.GetIsReadyToTurnIn(true);
            var recipes=QuestKit.For(row.id);
            if(!row.ready && recipes!=null)row.kit=new QuestKit(recipes);
            foreach(var pair in q.TargetsAndCountersNotHidden){
                int maximum=pair.Item1.Count;
                // The engine includes hidden prerequisites (the loaned phial) even in this enumerable.
                if(maximum<=0 || pair.Item1.HideInCount)continue;
                if(row.kit!=null && pair.Item1.Counter)row.kit.Count(pair.Item1.Counter.name,pair.Item2,maximum);
                row.stepsTotal++;
                int left=maximum-Math.Max(0,Math.Min(maximum,pair.Item2));
                if(QuestPlaces.Delivery(row.id))row.shipmentMissing=pair.Item2<=0;
                if(row.stepsTotal==1)row.remaining=left;else row.remaining=0;
                if(left>0){
                    string missing=null;
                    if(row.id=="Great Gourmand" && pair.Item1.Counter)missing=IngredientName(pair.Item1.Counter.name);
                    if(row.id=="Flea Games" && row.stepsTotal<=festivalNames.Length)missing=festivalNames[row.stepsTotal-1];
                    if(!string.IsNullOrEmpty(missing))row.missing+=(row.missing==""?"":"、")+missing;
                }
                if(pair.Item2>=maximum)row.stepsMet++;
                if(pair.Item2>=maximum && pair.Item1.Counter)row.fulfilled.Add(pair.Item1.Counter.name);
                if(row.counts!="")row.counts+=" · ";
                if(Feast(row.id) && pair.Item1.Counter){
                    string key=pair.Item1.Counter.name;
                    if(key=="Enemy Morsel Seared")row.counts+="烤焦 ";
                    if(key=="Enemy Morsel Shredded")row.counts+="切碎 ";
                    if(key=="Enemy Morsel Speared")row.counts+="穿透 ";
                }
                row.counts+=Math.Max(0,Math.Min(maximum,pair.Item2))+"/"+maximum;
            }
        }catch(Exception e){if(debug.Value)Logger.LogWarning("任务计数不可用 "+e.GetType().Name);}
        // GetIsReadyToTurnIn rejects quests with a next step, even after the
        // lodestone is in the inventory. The next step is a conversation, not a board.
        if(row.id=="Bay Final Treasure" && row.stepsTotal==1 && row.stepsMet==1 && q.IsAccepted && !q.IsCompleted && q.CanComplete){
            row.ready=true;row.board=false;
        }
        // A story step with no counters can report ready by vacuous completion.
        if(!row.board && row.counts=="" && (row.id=="Citadel Ascent Silk Defeat" || row.id=="Shakra Final Quest" || objectives.ContainsKey(row.id) || stageTargets.ContainsKey(row.id) || QuestPlaces.Delivery(row.id)))row.ready=false;
        if(row.id=="Grand Gate Bellshrines" || row.id=="Mr Mushroom"){row.ready=false;row.board=false;}
        if(QuestPlaces.Delivery(row.id) && row.stepsTotal==1){
            // The number shown by the game is cargo integrity. It does not count completed deliveries.
            row.counts=row.shipmentMissing?"需取货":"货物 "+row.counts;
        }
        if(TaskPage || row.ready)try{row.description=Plain(q.GetDescription(BasicQuestBase.ReadSource.Inventory));}catch{}
        if(row.stepsTotal>1){
            row.checklist=row.counts;
            row.counts=row.stepsMet+"/"+row.stepsTotal+" 项";
        }
        if(row.id=="Grand Gate Bellshrines")row.checklist=BellSummary();
        if(row.id=="Great Gourmand" || row.id=="Flea Games"){
            if(row.missing!="")row.checklist=(row.id=="Great Gourmand"?"尚缺 · ":"未夺冠 · ")+row.missing;
            else if(row.stepsTotal>0 && row.stepsMet==row.stepsTotal)row.checklist=row.id=="Great Gourmand"?"五种食材均已备齐":"三项挑战均已夺冠";
        }
        if(row.id=="Mr Mushroom" && row.stepsTotal>0)row.checklist=row.stepsMet>=7?"已完成七次相遇":"已相遇 "+row.stepsMet+" 次";
        if(row.id=="Soul Snare"){
            row.description=string.Join("、",soulNames);
            row.counts=row.fulfilled.Count+"/4 项";
        }
        if(row.kit!=null){
            bool returned=Finished(pd,"Extractor Blue") && Finished(pd,"Extractor Blue Worms");
            row.kit.Sort(KitOwned,returned);
            if(Feast(row.id))row.description="用对应伤害完成最后一击，拾取内脏。";
            if(row.id=="Extractor Blue Worms" || row.id=="Extractor Blue" || row.id=="Bay Linecaster")row.description=FieldNotes(row.id);
        }
        if(row.ready)SetDeliveryCopy(row);
        if(row.id=="Journal" && !row.ready)row.description=pd.hasJournal?"击败 100 种不同敌人，每种只计一次。":"先到中途酒馆向努努领取猎人日志。";
        row.stageState=ResolveStage(row.id);
        ChapterList(row);
        if(row.id=="Citadel Ascent Melodies")row.stageState+="|"+MelodyState();
        if(row.id=="Great Gourmand")row.stageState+="|"+pd.HalfwayNectarPaid+"|"+CarryingRasher()+"|"+pd.GourmandGivenMeat+"|"+pd.IsAnyCursed;
        if(row.id=="Steel Sentinel" && pd.SteelQuestSpots!=null)
            foreach(var spot in pd.SteelQuestSpots)if(spot!=null&&!spot.IsSeen)row.stageState+="|"+spot.SceneName;
        return row;
    }
    bool ReadWishes(bool force){
        if(!force && now<readAt && lastQuestVersion==QuestManager.Version)return false;
        readAt=now+(TaskPage?1.2f:.65f);
        try{
            if(pd.QuestCompletionData==null){
                bool stale=wishesKnown;wishesKnown=false;wishes.Clear();return stale;
            }
            lastQuestVersion=QuestManager.Version;
            var next=new List<Wish>();
            foreach(var q in QuestManager.GetActiveQuests()){
                if(!q || !q.IsAccepted || q.IsCompleted || q.IsHidden || (!TaskPage && q.name!=profile.wish))continue;
                if(!next.Any(t=>t.id==q.name))next.Add(ReadWish(q));
            }
            bool changed=!wishesKnown || next.Count!=wishes.Count;
            for(int i=0;!changed && i<next.Count;i++){
                var a=wishes[i];var b=next[i];
                changed=a.stageState!=b.stageState || a.id!=b.id || a.title!=b.title || a.ready!=b.ready || a.board!=b.board ||
                    a.counts!=b.counts || a.remaining!=b.remaining || a.checklist!=b.checklist || a.description!=b.description ||
                    (a.kit==null?-1:a.kit.ownership)!=(b.kit==null?-1:b.kit.ownership) || !a.fulfilled.SetEquals(b.fulfilled);
            }
            wishesKnown=true;
            if(changed){wishes.Clear();wishes.AddRange(next);}
            return changed;
        }catch(Exception e){
            if(wishesKnown || debug.Value)Logger.LogWarning("任务列表暂时不可用 "+e.GetType().Name);
            bool stale=wishesKnown;
            wishesKnown=false;wishes.Clear();return stale;
        }
    }
    bool hiddenMarks,clearedMarks;
    bool MutedMarks {get{return hiddenMarks || clearedMarks;}}
    Rect marksButton {get{return new Rect(W-674,15,123,52);}}
    void ToggleMarks(){
        if(!Watching)return;
        hiddenMarks=!MutedMarks;clearedMarks=false;
        highlight=null;arrival.Reset();RefreshPins(true);
        Say(hiddenMarks?"已隐藏任务标记 · 继续记录进度":"已恢复任务标记");
    }
    readonly Dictionary<string,Pin> preference=new Dictionary<string,Pin>();
    Pin Pinned(Wish row){
        if(row.choices==null)return null;
        Pin p;
        if(row.id==profile.wish && !string.IsNullOrEmpty(profile.goal)){
            foreach(var v in row.choices)if(v.id==profile.goal)return v;
        }
        if(preference.TryGetValue(row.id,out p) && row.choices.Contains(p))return p;
        return null;
    }
    bool Selectable(Pin p,bool pickup){
        return Permitted(p) && (!pickup || (!p.done && !profile.manual.Contains(p.id)));
    }
    bool CounterMet(Wish row,Pin p){
        if(row.fulfilled.Count==0)return false;
        if(!string.IsNullOrEmpty(p.key) && row.fulfilled.Contains(p.key))return true;
        return p.mark!=null && !string.IsNullOrEmpty(p.mark.asset) && row.fulfilled.Contains(p.mark.asset);
    }
    void OptionsFor(Wish row,List<Pin> sites,bool pickup,bool hunt,string purpose){
        row.choices=row.available;row.pickup=pickup;
        int visibleHere=0,spent=0;
        foreach(var p in sites){
            if(!Permitted(p))continue;
            visibleHere++;
            if((pickup && (p.done || profile.manual.Contains(p.id) || CounterMet(row,p))) ||
               (hunt && (!AvailableSite(p)||profile.manual.Contains(p.id)))){spent++;continue;}
            if(!row.available.Contains(p))row.available.Add(p);
        }
        if(row.choices.Count==0){row.kind=QuestPlaces.Missing(visibleHere,spent,ExploreView,hunt,pickup);return;}
        row.kind=row.role=purpose;
        // Show a stable order in the preview and in the "next" action. Keep only feasible goals.
        row.available.Sort((a,b)=>{
            int rankA=a.room.s==here?0:Reached(a.room.s)?1:2,rankB=b.room.s==here?0:Reached(b.room.s)?1:2;
            if(rankA!=rankB)return rankA.CompareTo(rankB);
            float d1=Dist(a.xy,player),d2=Dist(b.xy,player);
            return d1==d2?StringComparer.Ordinal.Compare(a.id,b.id):d1.CompareTo(d2);
        });
        row.point=Pinned(row);
        if(row.point!=null)return;
        float best=float.MaxValue;
        foreach(var p in row.choices){
            float distance=p.room.s==here?AccessCost(p,hero.transform.position):10000+(located?(float)Math.Sqrt(Dist(player,p.xy)):0);
            if(distance<best){best=distance;row.point=p;}
        }
    }
    void SelectWishPoint(Wish row){
        row.textOnly=false;row.advice=FieldNotes(row.id);
        row.available.Clear();row.role=null;row.point=null;row.kind="暂无可靠坐标";row.choices=null;row.pickup=false;
        if(!row.ready && (NeedsAdvice(row.id) || MissingSampler(row))){
            if(row.id=="Journal" && !pd.hasJournal)row.advice="先到灰沼的中途酒馆找努努领取猎人日志。拿到后，击败 100 种不同的敌人。";
            ReadOnlyWish(row,"文字指引");return;
        }
        SelectVerifiedPoint(row);
        if(row.point==null)ReadOnlyWish(row,row.kind);
        if(row.ready && !string.IsNullOrEmpty(row.description))row.advice=row.description;
        else if(row.shipmentMissing)row.advice="当前没有可送的货物。先回钟心镇找送货员确认补领，再前往收件人处。";
        else if(row.id=="Great Gourmand")GourmandNote(row);
        else if(!row.ready)ChapterNote(row);
    }
    void SelectVerifiedPoint(Wish row){
        List<Pin> list;
        if((row.id=="Courier Delivery Fleatopia" || row.id=="Flea Games Pre" || row.id=="Flea Games") &&
            pd.CaravanTroupeLocation!=GlobalEnums.CaravanTroupeLocations.Aqueduct){
            row.kind="旅团尚未抵达蚤托邦";return;
        }
        if(row.id=="Save the Fleas Pre" || (row.id=="Save the Fleas" && row.ready)){
            DestinationSet camp;
            if(stageTargets.TryGetValue("TroupeLeader",out camp))
                OptionsFor(row,camp.pins.FindAll(p=>p.campOnly==1+(int)pd.CaravanTroupeLocation),false,false,"穆什卡");
            return;
        }
        if(QuestPlaces.Delivery(row.id) && row.shipmentMissing && !row.ready){
            DestinationSet depot;
            if(stageTargets.TryGetValue("DeliveryDepot",out depot))
                OptionsFor(row,depot.pins,false,false,"先取货");
            else row.kind="请先检查货物";
            return;
        }
        if(row.id=="Soul Snare" || row.id=="Mr Mushroom" || row.id=="Grand Gate Bellshrines" || row.id=="Flea Games"){
            StageGoal(row);return;
        }
        if(!row.ready){
            if(row.id=="Great Gourmand" && PlanMeal(row))return;
            if(row.id=="Shakra Final Quest"){OptionsFor(row,finalTrail,false,false,"导师所在的瀑布");return;}
            if(row.id=="Citadel Ascent Silk Defeat"){OptionsFor(row,citadelEnd,false,false,"主线目标");return;}
            if(supplies.TryGetValue(row.id,out list)){
                OptionsFor(row,list,true,false,"收集点");
                if((row.id=="Wood Witch Curse" || row.id=="Black Thread Pt6 Flower") && row.available.Count==0 && list.Count>0 && list.All(p=>p.done))
                    StageGoal(row);
                return;
            }
        }
        if(Handover(row))return;
        if(row.ready && !QuestPlaces.Delivery(row.id)){row.kind="交付地点待确认";return;}
        if(StageGoal(row))return;
        if(recipients.TryGetValue(row.id,out list)){
            OptionsFor(row,list,false,false,"收件人");return;
        }
        if(objectives.TryGetValue(row.id,out list))
            OptionsFor(row,list,false,false,QuestPlaces.Role(row.id,list[0].room.s));
        // Never fall back to a generic board, an unrelated giver, or the nearest enemy.
    }
    void CycleWish(int i){
        if(!TaskPage || i<0 || i>=hits.Count)return;
        var row=hits[i];
        if(row.textOnly)return;
        if(row.point==null || row.available.Count<2){Say("当前没有其他可选目标");return;}
        // Stable ordering guarantees that repeated presses visit every eligible point once.
        var ordered=row.available;
        var next=ordered[(ordered.IndexOf(row.point)+1)%ordered.Count];
        preference[row.id]=next;arrivedPin=null;
        if(row.id==profile.wish){
            hiddenMarks=clearedMarks=false;avoid.Clear();
            if(!string.IsNullOrEmpty(profile.goal)){profile.goal=null;dirty=true;}
            RefreshPins(true);
        }else Search(false);
        SelectHit(i);
    }
    void ChooseQuestRoute(Pin pin){
        hiddenMarks=clearedMarks=false;
        bool stop=target==pin;
        avoid.Clear();arrivedPin=null;arrival.Reset();
        preference[profile.wish]=pin;profile.goal=stop?null:pin.id;
        dirty=true;ReadWishes(true);RefreshPins(true);Save();
        if(stop)Say("已关闭引路 · 保留任务标记");
        else if(watch!=null && watch.role=="发货处" && steps.Count>0)Say("引路至发货处 · "+RouteNotice);
        else SayRoute(pin);
    }
    void Detour(int i){
        if(!TaskPage || i<0 || i>=hits.Count || hits[i].id!=profile.wish || target==null)return;
        if(route.Count>0)avoid.Add(route[0]);
        else if(avoid.Count!=0)avoid.Clear();
        else return;
        RefreshPins(true);
        Say(steps.Count==0?"没有确认过的替代路线 · 保留标记":"改道 · "+nextGate);
    }
    void GuideWish(int i){
        if(!TaskPage || i<0 || i>=hits.Count || hits[i].point==null)return;
        Pin chosen=hits[i].point;string id=hits[i].id;
        if(profile.wish!=id){
            StopWatch();profile.wish=id;profile.goal=null;target=null;
        }
        EndFind();browseList=false;highlight=null;
        ChooseQuestRoute(chosen);
        center=chosen.xy;reticle=zone.center;
    }
    void SyncWatch(){
        if(!wishesKnown){target=null;watch=null;return;}
        var row=wishes.Find(w=>w.id==profile.wish);
        if(row==null){
            var state=pd.QuestCompletionData.GetData(profile.wish);
            target=null;watch=null;arrivedPin=null;
            if(state.IsCompleted || !state.IsAccepted){
                StopWatch();profile.goal=null;dirty=true;Save();Say(state.IsCompleted?"任务完成 · 已结束追踪":"已结束任务追踪");
            }
            return;
        }
        SelectWishPoint(row);
        if(row.textOnly){
            preference.Remove(row.id);profile.goal=null;target=null;highlight=null;
            StopWatch();dirty=true;Save();
            Say(row.title+(HasKit(row)?" · 请查看工具指引":" · 当前阶段仅提供文字指引"));return;
        }
        if(watch!=null && watch.id==row.id && !opened && (watch.ready!=row.ready || watch.counts!=row.counts || watch.checklist!=row.checklist))
            Say(row.title+"   "+(row.ready?"可交付":row.checklist!="" && row.stepsTotal<=3?row.checklist:row.counts));
        foreach(var p in row.available){
            markedQuest.Add(p);
            if(!MutedMarks && questCandidates.Contains(p))IncludeGoal(p);
        }
        if(!string.IsNullOrEmpty(profile.goal) && (row.point==null || row.point.id!=profile.goal)){
            profile.goal=null;dirty=true;avoid.Clear();arrival.Reset();
        }
        if(arrivedPin!=row.point)arrivedPin=null;
        target=!MutedMarks && !string.IsNullOrEmpty(profile.goal)?row.point:null;
        row.keepRoute=target!=null;watch=row;
        if(opened && !MutedMarks && target==null)PreviewRoute(row);
    }
    void ToggleWatch(int index){
        if(!TaskPage || index<0 || index>=hits.Count || !wishesKnown)return;
        var row=hits[index];
        if(row.textOnly || row.point==null)return;
        if(profile.wish==row.id){EndFind();highlight=null;Objective(null);Say("已取消任务追踪");return;}
        StopWatch();profile.wish=row.id;profile.goal=null;target=null;highlight=null;
        EndFind();browseList=false;dirty=true;Save();RefreshPins(true);
        if(watch!=null && watch.point!=null){center=watch.point.xy;reticle=zone.center;}
        Say("追踪 · "+row.title+"    "+(markedQuest.Count>0?"已标记 "+markedQuest.Count+" 处":row.kind));
    }
    void WatchBar(){
        string name=watch==null?"任务进度待同步":watch.title+"  "+watch.counts;
        string status=watch==null?"":arrivedPin!=null?"已到达":watch.ready?"可交付":watch.kind;
        if(target!=null)status+=steps.Count>0?"  "+nextGate:"  路线未确认";
        else if(markedQuest.Count!=0)status=(watch!=null && !string.IsNullOrEmpty(watch.role)?watch.role+" · ":"")+"已标记 "+markedQuest.Count+" 处";
        if(!MutedMarks && target==null && watch!=null && watch.point!=null && markedQuest.Contains(watch.point))
            status=(watch.ready?"可交付 · ":"金环 · ")+Venue(watch.point)+" · "+(watch.ready && markedQuest.Count==1?watch.kind:markedQuest.Count+" 处");
        if(MutedMarks)status="标记已隐藏 · 追踪中";
        Tag(marksButton,(MutedMarks?"显示标记":"隐藏标记")+(padMode?"  ←":"  J"),false);
        float w=W-1265;
        Text(new Rect(581,6,w,30),ShortText(name,(int)(w/16)),16,sun);
        Text(new Rect(581,36,w,29),ShortText(status,(int)(w/15)),15,aqua);
    }
    static string ShortText(string s,int n){return s.Length<=n?s:s.Substring(0,n-1)+"…";}
    bool GuideMovement(){
        var state=hero.cState;
        if(state==null)return false;
        bool running=state.isSprinting || state.isBackSprinting || state.dashing || state.airDashing || state.isHarpoonDashing || state.superDashing;
        bool blocked=transit || settings || gm.isPaused || gm.RespawningHero || pd.health<=0 || pd.isInventoryOpen ||
            Time.timeScale<=0 || ToolItemManager.IsInCutscene || state.dead || state.hazardDeath || state.hazardRespawning ||
            hero.transitionState!=0 || state.transitioning;
        return TravelGuide.Moving(blocked,hero.CanInput(),running);
    }
    void CheckArrival(){
        var p=target;var pos=hero.transform.position;
        bool valid=located && here==p.room.s && allowed.Contains(p) && CanShow(playerArea) && GuideMovement();
        if(!arrival.Reached(p.id,valid,pos.x-p.x,pos.y-p.y,now))return;
        if(Watching){arrivedPin=p;profile.goal=null;target=null;dirty=true;avoid.Clear();RefreshPins(true);}
        else Objective(null);
        Say("已到达 · "+p.text);
    }
}
}
