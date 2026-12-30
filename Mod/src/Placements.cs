using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
namespace Loom {
public sealed partial class Atlas {
    public sealed class Placement {
        public string id,tile,s,cat,title,sprite,asset,need,quest,fish,flag;
        public float mx,my,x,y;
        public string[] links;
        public bool nativePosition,thirdActOnly,bindLocation,steelRest,displayRegion;
        public string eitherId,relicId;
        public int? finish;
        public sealed class CounterPart {public string id;public int? finish;}
        public CounterPart[] coCounters;
        public string previous;
        [JsonIgnore]public bool act3,preferTitle;
        public string enemy,tool,sourceRoom,switchId,counterId;
    }
    // Optional local coordinates. Room data, save keys and travel endpoints stay native.
    BepInEx.Configuration.ConfigEntry<bool> extras;
    // For locations with a complete local list, keep alternate NPC phases and repeated vendor stock optional.
    readonly HashSet<string> referenceGroups=new HashSet<string>();
    static readonly HashSet<string> preferOne=new HashSet<string>(
       "任务 主线任务 角色 工具 面具碎片 丝线轴 丝之心 蚤群 记忆锁坠 诗篇圆筒 约章钥印 骨卷 织者记录 纹章 能力 丝灵技能 地区地图 苍白油 工艺金属".Split(' '));
    bool IsAlternative(Pin p){
        if(p.mark!=null)return false;
        if(p.cat=="角色" && (p.n.StartsWith("Tracking Object") || p.n=="Victory NPC" || p.n=="City Travel Tube" || p.n.StartsWith("Travel Interaction") || p.n.StartsWith("Rock Roller") || p.n.StartsWith("Slab Lock")))return true;
        return !audit && extras!=null && !extras.Value && referenceGroups.Contains(p.cat);
    }
    // Re-key only placements whose old and new IDs are both unique. Resolve from an
    // immutable source set so that swapping two formerly mislabelled NPCs cannot cascade.
    void RestorePinIds(History h){
        if(h==null || h.pinRevision>=1)return;
        var remap=new Dictionary<string,string>();
        foreach(var p in all){
            string prior=p.mark==null?null:p.mark.previous;
            if(!string.IsNullOrEmpty(prior) && prior!=p.id)remap[prior]=p.id;
        }
        if(remap.Count==0)return;
        string replacement;
        if(h.goal!=null && remap.TryGetValue(h.goal,out replacement))h.goal=replacement;
        var previous=h.manual.ToArray();
        h.manual.Clear();
        foreach(string k in previous)if(k!=null)h.manual.Add(remap.TryGetValue(k,out replacement)?replacement:k);
        h.pinRevision=1;
    }
    void ReadPlacements(){
        string file=Path.Combine(folder,"placements.json");
        if(!File.Exists(file))return;
        try{
            var byId=all.ToDictionary(p=>p.id);
            var seen=new HashSet<string>();
            var batch=new List<KeyValuePair<Pin,Placement>>();
            int count=0;
            foreach(var m in JsonConvert.DeserializeObject<Placement[]>(File.ReadAllText(file))){
                CheckGuideLink(m);
                Floor room=Find(m.s);
                if(room==null || string.IsNullOrEmpty(m.id)||string.IsNullOrEmpty(m.cat)||!seen.Add(m.id)||
                   !(m.mx>0&&m.mx<Width&&m.my>0&&m.my<Height))continue;
                // The old marker pointed to a bell tongue pickup for a different wish.
                if(m.title=="隐者之魂" && m.s=="Belltown_basement_03"){
                    var hermit=room.pins.FirstOrDefault(p=>p.kind=="quest" && p.key=="Soul Snare");
                    if(hermit!=null){m.links=new[]{hermit.id};m.need="Soul Snare";m.asset="Snare Soul Bell Hermit";}
                }
                if(m.links!=null){
                    foreach(string id in m.links){
                        Pin p;if(byId.TryGetValue(id,out p))batch.Add(new KeyValuePair<Pin,Placement>(p,m));
                    }
                }else{
                    var p=new Pin{id="note_"+m.id,title=m.title??m.cat,n=m.title??m.cat,cat=m.cat,room=room,x=m.x,y=m.y,
                        flag=m.flag??"",loc="",desc="",pid="",key=m.quest??m.fish??m.asset??"",kind=m.quest!=null?"quest":m.fish!=null?"fish":"reference",q=m.need??""};
                    batch.Add(new KeyValuePair<Pin,Placement>(p,m));
                }
                count++;
            }
            foreach(var e in batch){
                e.Key.mark=e.Value;
                // The curated interior marker and the native NPC describe a single recipient.
                if(e.Value.id=="479046" && e.Key.room.s=="Peak_Mask_Maker"){
                    Pin raw;
                    if(byId.TryGetValue("0c86c9698a6663",out raw) && raw.room==e.Key.room &&
                       raw.n=="Peak Mask Maker" && Math.Abs(raw.x-e.Key.x)<.01f && Math.Abs(raw.y-e.Key.y)<.01f)
                        raw.related=true;
                }
                if(e.Value.id=="480948" && e.Value.sourceRoom=="Bone_10"){
                    // Keep the old note ID so manual checks, photos and routes still resolve.
                    e.Key.cat="记忆锁坠";e.Key.pid=e.Value.switchId;
                    Pin raw;if(byId.TryGetValue("cf2f13d60cf414",out raw) && raw.pid==e.Key.pid)raw.related=true;
                }
                if(e.Value.bindLocation && (
                    (e.Value.id=="481051" && e.Value.switchId=="propeller understore propeller") ||
                    (e.Value.id=="480501" && e.Value.switchId=="understore propeller") ||
                    (e.Value.id=="478596" && e.Value.switchId=="Song_lever_side") ||
                    (e.Value.id=="479688" && e.Value.switchId=="greymoor_drop_propeller"))){
                    // Preserve saved goals and photos. Complete the actual mechanism once activated.
                    e.Key.pid=e.Value.switchId;e.Key.n=e.Value.switchId;
                }
                if(e.Value.bindLocation){
                    // Keep the stable ID and unlock key even where the original object was a prelude.
                    var destination=Find(e.Value.s);
                    if(destination!=null){ e.Key.room=destination;e.Key.x=e.Value.x;e.Key.y=e.Value.y; }
                }
                if(e.Value.cat=="任务道具" && e.Key.cat=="补给品"){
                    e.Key.cat="任务道具";e.Key.q=e.Value.need??"";e.Value.preferTitle=true;
                }
                if(e.Value.id=="483726" || e.Value.id=="483728"){
                    // The reunited traveller stands away from the earlier wounded form.
                    e.Key.x=e.Value.x;e.Key.y=e.Value.y;
                }
                if(e.Value.id=="479258"){
                    e.Key.cat="任务道具";e.Key.kind="item";e.Key.q="Soul Snare";e.Value.preferTitle=true;
                }
                if(e.Key.related && (e.Value.cat=="任务"||e.Value.cat=="主线任务"))e.Key.related=false;
                if(e.Value.cat=="猎人日志")e.Key.cat="猎人日志";
                if(e.Value.cat=="首领" && e.Key.cat=="强敌")e.Key.cat="首领";
                if(e.Value.links==null)all.Add(e.Key);
            }
            // One shared collectible and one real final upgrade, even with extra sources on.
            if(batch.Any(e=>e.Value.id=="1116835")){
                Pin duplicate;if(byId.TryGetValue("259dfaea9bb851",out duplicate) && duplicate.mark==null)duplicate.related=true;
            }
            if(batch.Any(e=>e.Value.id=="1136621")){
                Pin earlier;if(byId.TryGetValue("79bcef563e3663",out earlier) && earlier.mark==null)earlier.related=true;
            }
            // Suffixes under a thread core are scenery children, with no persistent kill state.
            // A shop checking Shakra's quest does not issue the ring.
            Pin stall;
            if(seen.Contains("479242") && byId.TryGetValue("57bf4f1cd8785c",out stall) && stall.mark==null && stall.key=="Shakra Ring")stall.related=true;
            foreach(var pin in all)if(pin.cat=="黑线核心" && pin.mark==null && pin.n.StartsWith("Black_Thread_Core__",StringComparison.Ordinal))pin.related=true;
            // Both possible boss death locations share the same saved pickup name. One wish consumes one crown.
            if(batch.Any(e=>e.Value.id=="478244" && e.Key.q=="Skull King"))
                foreach(var pin in all)if(pin.q=="Skull King" && pin.mark==null && pin.room.s=="Bone_15")pin.related=true;
            foreach(var g in batch.GroupBy(z=>z.Key.cat))if(preferOne.Contains(g.Key)&&g.Count()>0)referenceGroups.Add(g.Key);
            extras=Config.Bind("显示","补充来源",false,"本机参考点齐全的分类中，同时显示额外商人库存、角色阶段、任务阶段与其他候选来源。会增加地点数。");
            extras.SettingChanged+=delegate{rebuild=true;};
            Logger.LogInfo("本机坐标 "+count+"，关联 "+batch.Count+"，参考点 "+all.Count(p=>p.Approx));
        }catch(Exception ex){Logger.LogWarning("无法读取本机坐标 "+ex.GetType().Name);}
    }
}
}
