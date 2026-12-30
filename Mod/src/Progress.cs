using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using HarmonyLib;
using Lang=TeamCherry.Localization.Language;
using Caravan=GlobalEnums.CaravanTroupeLocations;
namespace Loom {
public sealed partial class Atlas {
    static readonly Dictionary<string,FieldInfo> fields=typeof(PlayerData).GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Where(f=>f.FieldType==typeof(bool)).GroupBy(f=>f.Name).ToDictionary(g=>g.Key,g=>g.First());
    bool Flag(string s){FieldInfo f;return !string.IsNullOrEmpty(s) && fields.TryGetValue(s,out f) && (bool)f.GetValue(pd);}
    static string Local(string entry){
        if(string.IsNullOrEmpty(entry))return "";
        string[] t=entry.Split('|');if(t.Length!=2)return "";
        try{
            string v=Lang.Get(t[1],t[0]);
            if(string.IsNullOrEmpty(v)||v[0]=='#'||v.Contains("UNKNOWN")||v==t[1])return "";
            return Regex.Replace(v.Replace("<br>","\n"),"<[^>]+>","").Trim();
        }catch{return "";}
    }
    static readonly Dictionary<string,string> common=new Dictionary<string,string>{
        {"Simple Key","简单钥匙"},{"Tool Metal","工艺金属"},{"Pale_Oil","苍白油"},{"Mapper NPC","制图师"},{"Heart Piece","面具碎片"},{"Silk Spool","丝线轴碎片"},{"Silk Heart","丝之心"},{"Skull King Fragment","头骨碎片"},{"Farsight","远见"},{"RestBench_Boat","移动载具长椅"},{"Bay Gull Egg","海鸥蛋"},{"Fishing Hook","鱼钩"},{"Crest Socket Unlocker","忆境纪念盒"},{"Mossberry Pickup","苔莓"},{"Big Flower","花芯片"}
    };
    string Title(Pin p){
        if(p.cat=="角色" && p.mark==null){
            switch(p.n){
                case "Bay Boatbug Boat":case "Bay Boatbug Shop":return "船虫";
                case "Tavern Bartender NPC":return "酒馆老板";
                case "Tavern Singing Pirate":return "歌唱的海盗";
                case "Belltown Shop Scared NPC":return "钟心镇商人";
                case "Bellway Pilgrim":return "钟道朝圣者";
                case "Generic Pilgrim (Pre-Ant-Kill)":return "小朝圣者";
                case "Pilgrim Stomper NPC":return "朝圣者";
                case "Mottled Ant Child NPC Hiding":case "Mottled Ant Child NPC":return "幼蚁";
                case "Crest Get Talk":return "蜗牛萨满";
                case "Leader":if(p.room.s=="Belltown")return "风笛手";break;
                case "NPC":
                    if(p.room.s=="Greymoor_24")return "克拉特";
                    if(p.room.s=="Peak_07")return "针姬";
                    if(p.room.s=="Shellwood_22")return "赛斯";
                    break;
                case "Meet NPC":if(p.room.s=="Hang_07" || p.room.s=="Hang_17b")return "次席戍卫";break;
            }
        }
        if(p.mark!=null && p.mark.preferTitle && !string.IsNullOrEmpty(p.mark.title))return p.mark.title;
        if((p.cat=="角色"||p.cat=="猎人日志"||p.cat=="首领")&&p.mark!=null&&!string.IsNullOrEmpty(p.mark.title))return p.mark.title;
        if(p.cat=="记忆锁坠" || p.key=="Crest Socket Unlocker")return FilterBook.socketName;
        string text=Local(p.loc);
        if(p.kind=="reward"){var prize=RewardLabel(p);return string.IsNullOrEmpty(prize)?p.cat:prize;}
        if(p.cat=="机关零件" && p.key=="Cog Heart Pieces")return "机心碎片";
        if(p.q=="Shiny Bell Goomba"){
            string bell=Local("UI|INV_NAME_BELLCLAPPER_ITEM");
            return string.IsNullOrEmpty(bell)?"银铃舌":bell;
        }
        if(text.Length>0 && text.Length<55)return text;
        if(!string.IsNullOrEmpty(p.title) && p.title!="商店出售" && p.title!="战斗区域" && p.kind!="fish")return p.title;
        if(common.TryGetValue(p.key,out text) || common.TryGetValue(p.n,out text))return text;
        if(p.kind=="fight" && p.title=="战斗区域")return "首领战";
        if(p.kind=="exit"){
            Floor next=Find(p.key);if(next!=null && next.main!=null)return "通向"+next.main.label;
        }
        if(p.cat=="蚤群")return "迷途跳蚤";
        if(p.cat=="地区地图" && p.area!=null && string.IsNullOrEmpty(p.flag))return p.area.label+"地图";
        if(p.cat=="隐藏通路")return "隐蔽通路";
        if(p.cat=="地图商人")return "制图师";
        if(p.cat=="长椅" && p.n=="TrapBench")return "陷阱长椅";
        return p.cat;
    }
    readonly HashSet<string> visits=new HashSet<string>(StringComparer.Ordinal);
    bool Reached(string scene){return visits.Contains(scene);}
    bool Saved(string scene,string id){
        return !string.IsNullOrEmpty(id) && SceneData.instance!=null && SceneData.instance.PersistentBools.GetValueOrDefault(scene,id);
    }
    static readonly Dictionary<string,string> bells=new Dictionary<string,string>{
        {"Bellshrine","bellShrineBoneForest"},{"Bellshrine_02","bellShrineGreymoor"},{"Bellshrine_03","bellShrineShellwood"},{"Bellshrine_05","bellShrineWilds"},{"Bellshrine_Enclave","bellShrineEnclave"},{"Belltown_Shrine","bellShrineBellhart"}
    };
    static readonly HashSet<string> paidRooms=new HashSet<string>(new string[]{"Dust_10","Dock_01","Bone_01c","Bone_East_15","Bellway_03","Shellwood_01b","Shellwood_08c","Coral_02","Bellway_08","Bellway_Peak","Bellway_Aqueduct","Bellway_Shadow"});
    bool Access(Pin p){
        string s=p.room.s;
        if(p.kind=="bell" || p.kind=="tube"){
            if(!string.IsNullOrEmpty(p.flag) && !Flag(p.flag))return false;
            if(p.flag=="UnlockedFastTravel" || s=="Tube_Hub")return Reached(s);
            return true;
        }
        if(p.kind!="bench")return false;
        bool visited=Reached(s);string key;
        if(p.n=="RestBench_Boat" || p.n=="TrapBench")return false;
        if(bells.TryGetValue(s,out key) && !Flag(key))return false;
        if(pd.blackThreadWorld && (s=="Tube_Hub"||s=="Belltown_Shrine"))return false;
        if((s=="Bonetown" && pd.seenBonetownDestroyed) || (s=="Ant_17" && !pd.antBenchTrapDefused))return false;
        if((s=="Dust_11" && !pd.silkFarmBattle1_complete) || (s=="Shadow_18" && !pd.DefeatedSwampShaman))return false;
        if((s=="Greymoor_02" && pd.MapperLeftGreymoor) || (s=="Peak_02" && pd.MapperLeftPeak))return false;
        if((s=="Dock_06_Church"&&p.n.EndsWith("(1)") || s=="Tut_04") && !pd.blackThreadWorld)return false;
        if(!AtThisCamp(p,pd.CaravanTroupeLocation,pd.blackThreadWorld,Festival(pd)))return false;
        if(pd.respawnScene==s && pd.respawnMarkerName==p.n)return true;
        if(profile.found.Contains(p.id))return true;
        if(!visited && (pd.scenesEncounteredBench==null || !pd.scenesEncounteredBench.Contains(s)))return false;
        if(s=="Slab_16")return Reached(p.n=="RestBench"?"Slab_16_bench":"Slab_16_b");
        if(s=="Room_Forge")return Reached("Room_Forge_right");
        if(s=="Mosstown_03")return Reached("Mosstown_03_bot");
        if(s=="Dust_10" && !pd.FixedDustBellBench)return false;
        if(paidRooms.Contains(s))return Saved(s,"bell_toll_machine");
        if(pd.scenesEncounteredBench!=null && pd.scenesEncounteredBench.Contains(s))return true;
        if(p.area!=null && p.area.name!=s)return Reached(p.area.name);
        return bells.ContainsKey(s) || (visited && (p.room.w<=95 || p.room.s.StartsWith("Bellway_")));
    }
    // One boolean purchase can be offered by several merchants or stages.
    // Leave every eligible location selectable, but count its stock once.
    void IndexSharedStock(){
        foreach(var set in all.Where(p=>p.kind=="shop" && !p.related && !string.IsNullOrEmpty(p.flag) &&
                    !string.IsNullOrEmpty(p.key) && fields.ContainsKey(p.flag)).GroupBy(p=>p.flag)){
            if(set.Count()<2)continue;
            var first=set.First();
            if(set.All(p=>p.cat==first.cat && p.key==first.key))foreach(var p in set)p.stockOwner=first;
        }
    }
    readonly HashSet<Pin> countedStock=new HashSet<Pin>(),finishedStock=new HashSet<Pin>();
    bool? ArenaDone(Placement m){
        if(m==null || m.cat!="战斗场地" || (m.switchId==null && m.flag==null))return null;
        // Two distinct battles can share a room and even the same legacy pin.
        // Use the event-specific fields, never the earlier controller's state.
        return (m.flag!=null && Flag(m.flag)) || (m.switchId!=null && Saved(m.sourceRoom,m.switchId)) || (m.eitherId!=null && Saved(m.sourceRoom,m.eitherId));
    }
    string Evidence(Pin p){
        if(p.mark!=null && (p.cat=="主线任务" || p.cat=="纪念物")){
            string record=ProgressFlag(p);
            if(record!=null)return record.StartsWith("CollectedHeart",StringComparison.Ordinal)?"心脏拾取记录":"旋律习得记录";
        }
        if(p.mark!=null && p.mark.steelRest)return "本档安息处调查记录";
        if(p.mark!=null && p.mark.id=="480478")return "跑步机支付记录";
        if(p.mark!=null && p.mark.counterId!=null && p.mark.counterId.StartsWith("Library Sliding Plat",StringComparison.Ordinal))
            return p.mark.finish==2?"第二段箱子移动记录":"箱子移动记录";
        if(p.mark!=null){
            switch(p.mark.id){
                case "477934":return "风岩破坏记录";
                case "481271":return "木板破坏记录";
                case "481051":case "480501":return "风扇开关";
                case "479688":return "悬挂风扇落下记录";
                case "478596":return "活板门拉杆";
                case "480499":return "暗道探索记录";
                case "478488":return "生质液采集记录";
                case "1116833":return "船牢开锁记录";
                case "480620":return "箱子移动记录";
                case "480181":case "479105":return "击败记录，需自行拾取";
                case "478089":return "战后拾取记录";
            }
        }
        if(p.mark!=null && p.mark.cat=="战斗场地" && (p.mark.switchId!=null || p.mark.flag!=null))return "战斗结算";
        if(p.stockOwner!=null)return "多处出售，共用购买记录";
        if(p.Service)return "设施解锁";
        string source=MaterialEvidence(p);if(source!=null)return source;
        if(p.mark!=null && p.cat=="装备升级"){
            if(p.mark.title=="武器升级")return "织针升级 "+pd.nailUpgrades+"/4";
            if(p.mark.title=="猎手纹章升级 1" || p.mark.title=="猎手纹章升级 2")return "猎手纹章阶段";
        }
        if(p.mark!=null && p.mark.title=="风灵谣")return "伊娃结合记录";
        if(p.mark!=null && p.mark.enemy!=null)return "图鉴击杀";
        if(p.kind=="fish")return "鱼种交付";
        if(p.kind=="quest"||p.kind=="reward"||(p.cat=="主线任务" && !string.IsNullOrEmpty(p.stage)))return "任务完成";
        if(p.Approx){
            if(p.mark.relicId!=null)return "收取或陈列记录";
            if(p.mark.switchId=="Silk Grub Large Cocoon")return "本房间破茧记录";
            if(p.mark.switchId!=null)return p.mark.eitherId!=null?"双侧门锁":"场景开关";
            if(p.mark.counterId!=null)return p.mark.finish==-1?"本房间击败记录":p.mark.coCounters!=null?"整组容器已取完":"容器耗尽";
            if(p.mark.enemy!=null)return "图鉴击杀";
            if(p.mark.tool!=null)return "工具解锁";
            if(!string.IsNullOrEmpty(p.flag)&&fields.ContainsKey(p.flag))return "存档记录";
            return "";
        }
        if(p.kind=="exit"||p.kind=="silk")return "到访房间";
        if(p.kind=="geo"||p.kind=="orb"||p.kind=="run")return "场景进度";
        if(p.kind=="tool"||p.kind=="crest"||p.kind=="memento"||p.kind=="relic"||p.kind=="doorMemory")return "收藏记录";
        if(p.kind=="fight" && p.cat=="首领"&&!string.IsNullOrEmpty(p.loc))return "首领击杀";
        if(!string.IsNullOrEmpty(p.flag)&&fields.ContainsKey(p.flag))return "存档记录";
        if(!string.IsNullOrEmpty(p.pid))return "场景开关";
        if(!string.IsNullOrEmpty(p.q))return "任务进度";
        return "";
    }
    // Each counter type stores its own unit. Untouched rosary strings start at -1.
    internal static bool CounterReached(int value,int? finish){
        if(!finish.HasValue)return value<=0;
        if(finish.Value<0)return value==finish.Value;
        return value>=finish.Value;
    }
    static bool ReadCounter(string room,string key,int? finish){
        PersistentItemData<int> item;
        return SceneData.instance!=null && SceneData.instance.PersistentInts.TryGetValue(room,key,out item) && CounterReached(item.Value,finish);
    }
    bool ReferenceDone(Pin p){
        var m=p.mark;
        if(m.relicId!=null)return CollectedRelic(pd,m.relicId);
        if(m.switchId!=null)return Saved(m.sourceRoom,m.switchId) || (m.eitherId!=null && Saved(m.sourceRoom,m.eitherId)) || (m.flag!=null && Flag(m.flag));
        if(m.counterId!=null){
            if(!ReadCounter(m.sourceRoom,m.counterId,m.finish))return false;
            if(m.coCounters!=null)foreach(var part in m.coCounters)if(!ReadCounter(m.sourceRoom,part.id,part.finish))return false;
            return true;
        }
        if(m.enemy!=null && pd.EnemyJournalKillData!=null)return pd.EnemyJournalKillData.GetKillData(m.enemy).Kills>0;
        if(m.tool!=null && pd.Tools!=null)return pd.Tools.GetData(m.tool).IsUnlocked;
        return Flag(p.flag);
    }
    string Explain(Pin p){
        string kind=Evidence(p);
        return (p.Approx?"参考坐标  ·  ":"")+(kind.Length==0?"无独立记录，可手动标记":"自动判定  ·  "+kind);
    }
    static string QuestId(Pin p){return p.mark!=null&&!string.IsNullOrEmpty(p.mark.quest)?p.mark.quest:p.key;}
    string StateText(Pin p){
        if(p.Service)return p.locked?"未解锁":"已解锁";
        if(p.done)return "自动完成";
        if(profile.manual.Contains(p.id))return "手动完成";
        if((p.cat=="任务"||p.cat=="主线任务")&&pd.QuestCompletionData!=null){
            if(AcceptedStage(p.stage)||AcceptedStage(p.altStage))return "进行中";
            return "未接取";
        }
        if(p==troupeReward && spoolStage<2)return "待迁营";
        if(IsBellSource(p) && Finished(pd,p.q))return "来源未记";
        return Evidence(p)==""?"可手动勾选":"待完成";
    }
    bool Complete(Pin p){
        if(p.mark!=null && p.mark.steelRest)return SteelRestState(pd,p.room.s)==2;
        if(p.mark!=null && p.mark.cat=="战斗场地"){
            bool? arena=ArenaDone(p.mark);
            if(arena.HasValue)return arena.Value;
        }
        if(p.Service)return !p.locked;
        if(p.mark!=null){
            if(p.mark.id=="480948" && (IsCollectedHere(p) ||
               (trackRoom=="Bone_10" && acquired.Contains("cf2f13d60cf414"))))return true;
            if(p.mark.id=="1116890" && (HasMaterial(pd,"Bay Island Lab Key") || Saved("Bay_Island","bay_island_lock_machine (1)")))return true;
            if(p.kind=="reference"){
                bool? extra=ExtraRecord(p.mark.id);
                if(extra.HasValue)return extra.Value;
            }
        }
        if(p.cat=="苔莓" && p.n=="Mossberry Pickup"){
            // The same flying carrier relocates from Bonetown in Act III.
            switch(p.room.s){
                case "Bonetown":case "Bone_01b":return pd.bonetownAspidBerryCollected;
                case "Bone_05b":return pd.mosstownAspidBerryCollected;
                case "Bonegrave":return pd.bonegraveAspidBerryCollected;
            }
        }
        bool state;
        if((p.cat=="任务道具" || p.cat=="丝线轴" || p.cat=="装备升级" || p.cat=="苍白油" || MarkId(p)=="479258") && CheckMaterial(p,out state))return state;
        if(p.mark!=null && p.cat=="装备升级"){
            if(p.mark.title=="武器升级")return pd.nailUpgrades>=4;
            if(pd.ToolEquips!=null){
                if(p.mark.title=="猎手纹章升级 1")return pd.ToolEquips.GetData("Hunter_v2").IsUnlocked || pd.ToolEquips.GetData("Hunter_v3").IsUnlocked;
                if(p.mark.title=="猎手纹章升级 2")return pd.ToolEquips.GetData("Hunter_v3").IsUnlocked;
            }
        }
        if(p.mark!=null && p.mark.title=="风灵谣")return pd.HasBoundCrestUpgrader;
        if(p.mark!=null && p.mark.enemy!=null && pd.EnemyJournalKillData!=null)return pd.EnemyJournalKillData.GetKillData(p.mark.enemy).Kills>0;
        if(p.Approx && p.kind=="reference"){
            if(p.cat=="主线任务" && FromQuest(p.stage))return true;
            return ReferenceDone(p);
        }
        if(p.cat=="地区地图")return !string.IsNullOrEmpty(p.flag)?Flag(p.flag):p.area!=null && p.area.owned;
        if(p.kind=="reward")return FromQuest(p.source);
        if(p.kind=="orb")return CollectedBit(p);
        if(p.kind=="doorMemory")return pd.fullyEnteredVerdania||Reached(p.key);
        if(p.kind=="geo")return IsBroken(p);
        if(IsCollectedHere(p))return true;
        if(p.kind=="silk" && !string.IsNullOrEmpty(p.key))return Reached(p.key);
        if(p.kind=="fish" && pd.ReelbugsDeposited!=null)return pd.ReelbugsDeposited.GetData(p.key).IsDeposited;
        if(p.kind=="memento" && pd.MementosDeposited!=null && pd.MementosDeposited.GetData(p.key).IsDeposited)return true;
        if(p.kind=="crest" && pd.ToolEquips!=null)return Flag(p.flag)||pd.ToolEquips.GetData(p.key).IsUnlocked || (p.key=="Seafarer" && pd.upgradedSeafarerCrest);
        if(p.kind=="fight" && p.cat=="首领" && !string.IsNullOrEmpty(p.loc) && pd.EnemyJournalKillData!=null && pd.EnemyJournalKillData.GetKillData(p.n).Kills>0)return true;
        if(p.kind=="exit")return Reached(p.key);
        if(Saved(p.storage??p.room.s,p.pid) || Flag(p.flag))return true;

        if(p.kind=="tool" && p.key!="" && pd.Tools!=null)return pd.Tools.GetData(p.key).IsUnlocked;
        if(p.kind=="relic" && p.key!="" && pd.Relics!=null){var entry=pd.Relics.GetData(p.key);return entry.IsCollected||entry.IsDeposited;}
        if(p.kind=="quest" && string.IsNullOrEmpty(p.q))return FromQuest(QuestId(p));
        return false;
    }
    int scannedQuestVersion=-1;
    // Items cannot be picked up while this map has paused the world. Explicit changes always bypass the timer.
    float NextScan(){return opened && Time.timeScale==0f?1.15f:.72f;}
    void ScanFull(){
        RecoverCocoon();Progress(false);eventDirty=false;scanAt=now+NextScan();
    }
    bool AcceptedStage(string id){
        if(string.IsNullOrEmpty(id) || pd.QuestCompletionData==null)return false;
        var state=pd.QuestCompletionData.GetData(id);
        return state.IsAccepted || state.IsCompleted || state.WasEverCompleted;
    }
    bool AwaitingQuest(Pin p){
        if(!quests.Value)return false;
        if(MarkId(p)=="478457" || MarkId(p)=="479289" || p==crowLetter)return false;
        if(string.IsNullOrEmpty(p.stage))return p.cat=="任务道具" || p.cat=="任务" || p.cat=="主线任务" || p.kind=="reward";
        if(p.key=="Bay Crest Pt2" && p.room.s=="Bay_Island_Test" && AcceptedStage("Bay Crest"))return false;
        if(p.key=="Grand Gate Bellshrines" && p.room.s=="Coral_Judge_Arena" && AcceptedStage("Citadel Seeker"))return false;
        if(p.stage=="Citadel Ascent Lift" && p.room.s=="Cog_Dancers" &&
           AcceptedStage("Citadel Ascent Melodies") && Flag("HasMelodyConductor") &&
           Flag("HasMelodyArchitect") && Flag("HasMelodyLibrarian"))return false;
        return !AcceptedStage(p.stage) && !AcceptedStage(p.altStage);
    }
    void Progress(bool notify){
        // Keep one reference for the synchronous scan only. No data survives a slot switch.
        var prior=scanPlayer;scanPlayer=gm.playerData;
        scannedQuestVersion=QuestManager.Version;
        try{ScanProgress(notify);}finally{scanPlayer=prior;}
    }
    void ScanProgress(bool notify){
        bool changed=UpdateCaravan(pd) || !notify;
        changed|=ReadProseStages();int gained=0;Pin recent=null;
        finishedStock.Clear();
        Wish soul=null;
        if(pd.QuestCompletionData!=null){
            var state=pd.QuestCompletionData.GetData("Soul Snare");
            if(state.IsAccepted && !state.IsCompleted)try{
                foreach(var active in QuestManager.GetActiveQuests())if(active && active.name=="Soul Snare"){
                    soul=ReadWish(active);break;
                }
            }catch{ soul=null; }
        }
        if(pd.scenesVisited.Count!=lastVisit || oldWorld!=pd.blackThreadWorld || submarine!=pd.UnlockedBaySubmersible || owned.Any(v=>v.Value!=Flag(v.Key)))rebuild=true;
        foreach(var p in all){
            if(p.routeOnly){
                bool waitingBefore=p.waiting;p.waiting=AwaitingQuest(p);
                if(waitingBefore!=p.waiting)changed=true;
                continue;
            }
            if(p.kind=="bench" && p.room.s==here && hero && p.n!="RestBench_Boat" &&
               Vector2.Distance(hero.transform.position,new Vector2(p.x,p.y))<2.5f && (pd.atBench || (pd.scenesEncounteredBench!=null && pd.scenesEncounteredBench.Contains(here)))){
                dirty|=profile.found.Add(p.id);
            }
            bool old=p.done,gray=p.locked,waiting=p.waiting;
            p.locked=p.Service&&!Access(p) || p.Approx&&p.cat=="长椅";
            bool end=false;p.waiting=AwaitingQuest(p);
            if(!string.IsNullOrEmpty(p.q) && pd.QuestCompletionData!=null){
                var q=pd.QuestCompletionData.GetData(p.q);
                end=q.IsCompleted || q.WasEverCompleted;
            }
            // Repeatable sources may outnumber the pieces a wish consumes.
            if(quests.Value && p.mark!=null && p.mark.act3 && !pd.blackThreadWorld)p.waiting=true;
            bool pool=SharedSource(p);
            // Only a one-to-one target or a quest requiring every known source can imply a pickup.
            // Unused spawn points and optional sources must never turn green just by handing in.
            bool allRequired=p.q=="Shell Flowers" || p.q=="Retrieve Fishing Hooks" || p.q=="Bay Gull Eggs";
            p.done=(end && allRequired) || Complete(p);
            if(soul!=null && soul.stepsTotal==4 && (p.stage=="Soul Snare" || p.key=="Silk Snare" && p.room.s=="Weave_14")){
                string itemKey=SoulKey(p);
                if(itemKey!="")p.done=p.done || soul.fulfilled.Contains(itemKey);
            }
            if((p.cat=="主线任务" || p.cat=="纪念物") && ProgressFlag(p)!=null)p.done=Flag(ProgressFlag(p));
            if((pool||p.Approx) && end && quests.Value && !p.done)p.waiting=true;
            if(old!=p.done || p.locked!=gray || waiting!=p.waiting)changed=true;
            if(!old && p.done && !p.Service && p.kind!="exit" && p.room.s==here &&
                    (p.stockOwner==null || finishedStock.Add(p.stockOwner))){recent=p;gained++;}
        }
        if(Watching || TaskPage)changed|=ReadWishes(!notify || eventDirty);
        if(changed || eventDirty)RefreshPins(true);
        if(notify && showPickups.Value && gained>0 && gained<=3)Say("已记录 · "+recent.text);
    }
    readonly HashSet<Pin> allowed=new HashSet<Pin>();
    readonly Dictionary<string,int> displayed=new Dictionary<string,int>();
    void Refilter(){RefreshPins(false);}
    readonly List<Pin> eligible=new List<Pin>();
    void RefreshPins(bool routeDirty){
        previewEpoch++;filterDirty=false;eligible.Clear();Pin prior=target;
        bool wasAllowed=target!=null&&allowed.Contains(target);
        layout.Invalidate();
        visible.Clear();total.Clear();cleared.Clear();allowed.Clear();
        foreach(string g in groups)total[g]=cleared[g]=displayed[g]=0;
        questCandidates.Clear();
        var camp=pd.CaravanTroupeLocation;bool act3=pd.blackThreadWorld,festival=Festival(pd);
        foreach(var p in all){
            if(!AtThisCamp(p,camp,act3,festival))continue;
            if(p.area==null || (!audit && p.waiting) || p.related || (!p.area.seen && !(audit && p.mark!=null && CanShow(p.mark.tile))))continue;
            bool suppressed=p!=target && !profile.manual.Contains(p.id) && IsAlternative(p) && !(p.stageBackup && !p.done);
            if(suppressed && !objectivePins.Contains(p))continue;
            if(ExploreView && !Reached(p.room.s) && p.room.s!=p.area.name && !Reached(p.area.name))continue;
            if(ExploreView && p.mark!=null && (!CanShow(p.mark.tile)||p.cat=="成就"))continue;
            if(p.routeOnly || suppressed || ProsePin(p)){questCandidates.Add(p);continue;}
            allowed.Add(p);eligible.Add(p);total[p.cat]++;
        }
        markedQuest.Clear();
        if(Watching)SyncWatch();
        if(target!=null && !Watching && ProsePin(target)){profile.goal=null;target=null;dirty=true;}
        if(highlight!=null && ProsePin(highlight))highlight=null;
        if(target!=null && questCandidates.Contains(target))IncludeGoal(target);
        if(highlight!=null && questCandidates.Contains(highlight))IncludeGoal(highlight);
        // A route search may select a different reachable source. Count and paint that same pin.
        if(routeDirty || prior!=target || (target!=null && wasAllowed!=allowed.Contains(target)))Route();
        countedStock.Clear();finishedStock.Clear();
        foreach(var p in eligible){
            bool done=p.done||profile.manual.Contains(p.id);
            if(p.stockOwner!=null && !countedStock.Add(p.stockOwner))total[p.cat]--;
            if(done && (p.stockOwner==null || finishedStock.Add(p.stockOwner)))cleared[p.cat]++;
            if(!audit && MutedMarks && markedQuest.Contains(p))continue;
            if(p==target || markedQuest.Contains(p) || (CheckedGroup(p.cat) && (audit || !hide.Value || !done || (p.Service && keepServices.Value)))){visible.Add(p);displayed[p.cat]++;}
        }
        if(finding)Search(false);
        if(detail!=null && !Permitted(detail)){detail=null;largePhoto=false;}
        if(options.RemoveAll(p=>!allowed.Contains(p))>0){menuIndex=0;menuTop=0;}
    }
    public void ToggleHidden(){if(audit){FixedHint();return;}hide.Value=!hide.Value;Refilter();Say(hide.Value?"已隐藏完成点位":"已恢复已选分类");}
}
}
