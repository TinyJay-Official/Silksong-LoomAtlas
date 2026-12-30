using System;
using System.Collections.Generic;
namespace Loom {
public sealed partial class Atlas {
    sealed class DestinationSet {
        internal string label;
        internal readonly List<Pin> pins=new List<Pin>();
    }
    readonly Dictionary<string,DestinationSet> stageTargets=new Dictionary<string,DestinationSet>();
    void TargetAt(string key,string label,Pin p){
        DestinationSet group;
        if(!stageTargets.TryGetValue(key,out group))stageTargets.Add(key,group=new DestinationSet{label=label});
        if(!group.pins.Contains(p))group.pins.Add(p);
        objectivePins.Add(p);
    }
    static string LocalTitle(Pin p){return (p.mark==null?p.title:p.mark.title)??"";}
    static string ProgressFlag(Pin p){
        switch(LocalTitle(p)){
            case "双生之心":return "CollectedHeartClover";
            case "力量之心":case "硬壳之心":return "CollectedHeartCoral";
            case "森林之心":case "花粉之心":return "CollectedHeartFlower";
            case "野性之心":case "猎手之心":return "CollectedHeartHunter";
            case "指挥家的旋律":return "HasMelodyConductor";
            case "建筑师的旋律":return "HasMelodyArchitect";
            case "管理员的旋律":return "HasMelodyLibrarian";
        }
        return null;
    }
    static string BellFlag(string room){
        switch(room){
            case "Bellshrine":return "bellShrineBoneForest";
            case "Bellshrine_02":return "bellShrineGreymoor";
            case "Bellshrine_03":return "bellShrineShellwood";
            case "Bellshrine_05":return "bellShrineWilds";
            case "Belltown_Shrine":return "bellShrineBellhart";
        }
        return null;
    }
    static readonly string[] mushroomRooms={"Tut_03","Bonetown","Bone_East_14b","Greymoor_06","Slab_10c","Peak_08b","Cradle_Destroyed_Challenge_01"};
    void IndexStage(Pin p){
        if(p.related || p.routeOnly)return;
        string s=p.room.s,t=LocalTitle(p),k=p.kind=="quest"?p.key:null;
        if(k=="Grand Gate Bellshrines"){
            if(BellFlag(s)!=null)TargetAt(k,"尚未敲响的古钟",p);
            if(s=="Coral_Judge_Arena"){
                TargetAt("GrandGateReturn","巨扉圣门",p);
                TargetAt("Citadel Seeker","前往巨扉圣门",p);
            }
        }
        if(p.n=="HH Bartender" && s=="Halfway_01"){TargetAt("Crow Feathers Pre","克雷吉",p);TargetAt("Kreg","克雷吉",p);}
        if(s=="Bay_Fort_12" && p.n=="Bay Smeebug")TargetAt("Bay Final Treasure Pre","米戈",p);
        if(MarkId(p)=="479330" && s=="Cradle_Destroyed_Challenge_01")
            TargetAt("MushroomQuestFound7","第 7 次相遇",p);
        if(k=="Mr Mushroom" && s!="Cradle_Destroyed_Challenge_01"){
            int i=Array.IndexOf(mushroomRooms,s);
            if(i>=0)TargetAt("MushroomQuestFound"+(i+1),"第 "+(i+1)+" 次相遇",p);
        }
        if(t.StartsWith("安息处 · ",StringComparison.Ordinal))TargetAt("Steel Sentinel","本档安息处",p);
        if(s=="Coral_37" && p.n=="Steel Sentinel" && p.cat=="角色")TargetAt("Steel Sentinel Pt2","钢之先知梓",p);
        if(s=="Bonetown" && t=="侍女之魂")TargetAt("Soul Snare","缺少的材料",p);
        if(s=="Belltown_basement_03" && k=="Soul Snare")TargetAt("Soul Snare","缺少的材料",p);
        if((s=="Shadow_18" || s=="Shadow_Bilehaven_Room") && t=="追寻者之魂")TargetAt("Soul Snare","缺少的材料",p);
        if(s=="Weave_14" && p.key=="Silk Snare")TargetAt("Soul Snare","缺少的材料",p);
        if(s=="Song_Enclave" && k=="Soul Snare")TargetAt("SnareReturn","交付地点",p);
        if(s=="Song_Enclave" && k=="Soul Snare Pre")TargetAt(k,"看守者线索",p);
        if(p.cat=="纪念物" && ProgressFlag(p)!=null)TargetAt("Black Thread Pt5 Heart","心脏拾取点",p);
        if(k=="Courier Bay Access" && s=="Shadow_23")TargetAt(k,"纺络湾入口",p);
        if(k=="Citadel Investigate" && s=="Coral_10")TargetAt(k,"圣堡入口线索",p);
        if(k=="Black Thread Pt3 Escape" && s=="Abyss_09")TargetAt(k,"上行出口",p);
        if(k=="Huntress Quest" || k=="Huntress Quest Runt")TargetAt(k,"交付地点",p);
        if(k=="Wood Witch Curse" && s=="Room_Witch")TargetAt(k,"女巫线索",p);
        if(k=="Citadel Ascent" && (s=="Song_05" || s=="Song_20"))TargetAt(k,"圣堡线索",p);
        if(p.cat=="主线任务"){
            string flag=ProgressFlag(p);
            if(flag!=null && flag.StartsWith("HasMelody",StringComparison.Ordinal))TargetAt("Citadel Ascent Melodies","未学旋律",p);
            if(t=="纺络王冕" && s=="Cog_Dancers")TargetAt("Citadel Ascent Lift","升降机",p);
            if(t=="魂丝陷阱" && s=="Cradle_03")TargetAt("Silk Defeat Snare","摇篮目标",p);
            if(t=="最终潜跃" && s=="Abyss_05")TargetAt("Black Thread Pt6 Flower","深渊目标",p);
        }
        if(p.cat=="首领"){
            if(t=="失心加蒙德" && s=="Coral_33")TargetAt("Garmond Black Threaded","失心加蒙德",p);
            if(MarkId(p)=="479264" && s==CentipedeRoom)TargetAt("Bellbeast Rescue","噬钟者战场",p);
            if(t=="黑寡妇" && s=="Belltown_Shrine")TargetAt("The Threadspun Town","黑寡妇",p);
        }
        if(MarkId(p)=="479262" && s=="Tut_03")TargetAt("Black Thread Pt1 Shamans","颓败教堂入口",p);
        if(MarkId(p)=="479717" && s=="Library_10")TargetAt("LibrarianCylinder","圣歌音筒",p);
        if(MarkId(p)=="479266" && s=="Tut_04"){
            TargetAt("Black Thread Pt4 Return","蜗牛萨满",p);
            TargetAt("HeartsReturn","蜗牛萨满",p);
        }
        if(s=="Room_Forge" && p.n=="Forge Worker")TargetAt("Diving Bell Pt2 Ballow","寻找巴洛",p);
        if(s=="Dock_12" && p.n=="Ballow Diving Bell NPC")TargetAt("BallowMoved","潜钟旁的巴洛",p);
        if(s=="Dock_12" && t=="潜钟"){
            TargetAt("Diving Bell Pt3 Descend","潜钟",p);TargetAt("Black Thread Pt2 Abyss","潜钟线索",p);
        }
        if(s=="Room_Pinstress" && k=="Pinstress Battle Pre")TargetAt(k,"针姬住处",p);
        if(s=="Hang_17b" && p.cat=="首领" && p.n=="Song Knight")TargetAt("Song Knight","次席戍卫",p);
        if(s=="Sprintmaster_Cave" && p.n=="Sprintmaster Runner")TargetAt("Sprintmaster Pre","疾行大师",p);
        if(s=="Sprintmaster_Cave" && k=="Sprintmaster Race")TargetAt(k,"竞速赛场",p);
        if(p.cat=="角色" && Array.IndexOf(campLeader,MarkId(p))>=0)
            TargetAt("TroupeLeader","穆什卡",p);
        if(s=="Aqueduct_05" && t.Contains("穆什卡")){
            TargetAt("Flea Games Pre","旅团团长",p);TargetAt("Flea Games","穆什卡",p);
        }
        if(s=="Belltown" && MarkId(p)=="478313")TargetAt("DeliveryDepot","取货处",p);
        if(s=="Belltown" && p.n=="Couriers Quest Giver"){
            TargetAt("Courier Bay Access Pre","送货员",p);TargetAt("Courier Bay Access Pt2","送货员",p);
        }
        if(s=="Bay_Island_Tavern" && t=="格莉")TargetAt("Giant Gull Hunt Pre","酒馆线索",p);
        if(s=="Bay_Island_Tavern" && t=="皮普")TargetAt("Obtain Lightning Shield","酒馆瞭望员",p);
        if(k=="Bay Crest Pt2" && s=="Bay_Island_Test"){
            TargetAt(k,"谜题线索",p);
            TargetAt("Bay Crest","海盗谜题线索",p);
        }
        if(t=="坠落之后" && s=="Song_Tower_Destroyed")TargetAt("Black Thread Pt0","第三幕剧情起点",p);
        if(k=="Bay Crest Pt3" && s.StartsWith("Bay_",StringComparison.Ordinal))TargetAt(k,"望远镜线索",p);
        if(s=="Bay_Fort_12" && k=="Bay Final Treasure 2")TargetAt(k,"米戈线索",p);
        if(p.cat=="苍白油" && p.key=="Pale_Oil")TargetAt("A Pinsmiths Tools","苍白油来源",p);
        if(p.n=="Spine Floater" || p.n=="Spine Floater - dynamic")TargetAt("Brolly Get","绒棘虫出没地",p);
        if(p.cat=="任务板"){
            if(s=="Bonetown"){
                TargetAt("Building Materials","碎片捐献",p);
                TargetAt("Building Materials (Bridge)","碎片捐献",p);
                TargetAt("Building Materials (Statue)","碎片捐献",p);
            }
            if(s=="Belltown")TargetAt("Belltown House Mid","念珠捐献",p);
            if(s=="Song_Enclave")TargetAt("Songclave Donation 2","念珠捐献",p);
            if(s=="Bay_01")TargetAt("Bay Donation 1","念珠捐献",p);
        }
        if(k=="Bay Donation 2" && s=="Bay_01")TargetAt(k,"捐献人线索",p);
    }
    string ResolveStage(string key){
        if(key=="Mr Mushroom"){
            for(int i=1;i<=7;i++)if(!Flag("MushroomQuestFound"+i))return "MushroomQuestFound"+i;
            return "";
        }
        if(key=="Diving Bell Pt2 Ballow" && Flag("BallowMovedToDivingBell"))return "BallowMoved";
        if(key=="Black Thread Pt5 Heart" && HeartCount()>=3)return "HeartsReturn";
        return key;
    }
    int HeartCount(){
        return (Flag("CollectedHeartCoral")?1:0)+(Flag("CollectedHeartHunter")?1:0)+(Flag("CollectedHeartFlower")?1:0)+(Flag("CollectedHeartClover")?1:0);
    }
    // Only read the relic record while this particular quest is in scope.
    bool NeedCylinder(){
        return !Flag("HasMelodyLibrarian") && !CollectedRelic(pd,"Librarian Melody Cylinder");
    }
    string MelodyState(){
        return (Flag("HasMelodyConductor")?"1":"0")+(Flag("HasMelodyArchitect")?"1":"0")+
            (Flag("HasMelodyLibrarian")?"2":NeedCylinder()?"0":"1");
    }
    void ResolveMelodies(List<Pin> sites){
        DestinationSet cylinders;
        if(!NeedCylinder() || !stageTargets.TryGetValue("LibrarianCylinder",out cylinders) || cylinders.pins.Count!=1)return;
        for(int i=0;i<sites.Count;i++)if(MarkId(sites[i])=="478611")sites[i]=cylinders.pins[0];
    }
    bool StageGoal(Wish row){
        string id=ResolveStage(row.id);
        if(id==""){row.kind="相遇已完成";return true;}
        DestinationSet set;
        if(!stageTargets.TryGetValue(id,out set))return false;
        List<Pin> sites=set.pins;
        if(id=="Grand Gate Bellshrines"){
            if(sites.Count!=5)return false;
            sites=sites.FindAll(p=>!Flag(BellFlag(p.room.s)));
            if(sites.Count==0 && stageTargets.TryGetValue("GrandGateReturn",out set))sites=set.pins;
        }
        if(id=="Soul Snare"){
            sites=sites.FindAll(p=>!row.fulfilled.Contains(SoulKey(p)));
            if(row.fulfilled.Count>=4 && stageTargets.TryGetValue("SnareReturn",out set))sites=set.pins;
        }
        if(id=="Steel Sentinel"){
            var spots=pd.SteelQuestSpots;
            if(spots==null || spots.Length==0){row.kind="等待安息处记录";return true;}
            sites=sites.FindAll(p=>Array.Exists(spots,v=>v!=null && !v.IsSeen && !string.IsNullOrEmpty(v.SceneName) && v.SceneName==p.room.s));
            if(sites.Count==0){row.kind="暂无可确认的安息处";return true;}
        }
        if(id=="Citadel Ascent Melodies" || id=="Black Thread Pt5 Heart"){
            sites=sites.FindAll(p=>!Flag(ProgressFlag(p)));
            if(id=="Citadel Ascent Melodies")ResolveMelodies(sites);
            if(sites.Count==0){
                if(id=="Citadel Ascent Melodies" && stageTargets.TryGetValue("Citadel Ascent Lift",out set)){
                    OptionsFor(row,set.pins,false,false,"三重旋律演奏处");return true;
                }
                row.kind="本阶段目标已取得";return true;
            }
        }
        OptionsFor(row,sites,id=="A Pinsmiths Tools",false,set.label);
        return true;
    }
}
}
