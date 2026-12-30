using System;
using System.Collections.Generic;
namespace Loom {
public sealed partial class Atlas {
    // Only sources backed by a particular tool (or its lender) are indexed here.
    static readonly HashSet<string> KitKeys=MakeKitKeys(false),KitMarks=MakeKitKeys(true);
    static HashSet<string> MakeKitKeys(bool marks){
        var result=new HashSet<string>(StringComparer.Ordinal);
        foreach(var r in QuestKit.Organs)foreach(var m in r.choices)result.Add(marks?m.source:m.key);
        result.Add(marks?QuestKit.Reel.source:QuestKit.Reel.key);
        result.Add(marks?QuestKit.Dice.source:QuestKit.Dice.key);
        return result;
    }
    readonly Dictionary<string,Pin> kitSources=new Dictionary<string,Pin>(StringComparer.Ordinal);
    // Keep the active search result through the transition from gathering to turn-in.
    static string KitSearch(string id){
        var recipes=QuestKit.For(id);
        if(recipes==null)return "";
        var s=new System.Text.StringBuilder();
        foreach(var row in recipes){
            s.Append(row.name).Append(' ');
            foreach(var m in row.choices)s.Append(m.name).Append(' ');
        }
        return s.ToString();
    }
    readonly Dictionary<string,string> kitIcons=new Dictionary<string,string>(StringComparer.Ordinal);
    void IndexKitSource(Pin p){
        if(p==null || p.related || p.routeOnly)return;
        var id=MarkId(p);
        if(id!=null && KitMarks.Contains(id))kitSources[id]=p;
    }
    bool? KitOwned(string key){
        if(pd==null || pd.Tools==null)return null;
        try{return pd.Tools.GetData(key).IsUnlocked;}catch{return null;}
    }
    Pin SourceFor(QuestKit.Method tool){
        Pin p;
        if(!kitSources.TryGetValue(tool.source,out p) || !allowed.Contains(p))return null;
        if(tool==QuestKit.Phial)return p.room.s=="Crawl_08"?p:null;
        return p.key==tool.key || (p.mark!=null && (p.mark.tool==tool.key || p.mark.title==tool.name))?p:null;
    }
    static bool MissingSampler(Wish w){
        if(w.id!="Extractor Blue" || w.kit==null)return false;
        var c=w.kit.Get(0,0);
        return c!=null && c.known && !c.owned;
    }
    static void SetDeliveryCopy(Wish w){
        switch(w.id){
        case "Huntress Quest":w.description="三类内脏已备齐。回腐殖渠找女猎手交付。";break;
        case "Huntress Quest Runt":w.description="三类内脏已备齐。回腐殖渠找幼兽交付。";break;
        case "Extractor Blue":w.description="把生质液带回沙噬虫道顶部，交给炼金师奇洛托并归还储液针管。";break;
        case "Extractor Blue Worms":w.description="带着生质血和储液针管，回沙噬虫道顶部找奇洛托。";break;
        case "Great Gourmand":w.description="回圣咏殿的圣堡餐厅找梅尔格温，交出剩下的食材。";break;
        case "Shiny Bell Goomba":w.description="银光铃铛已集齐，回钟心镇祈愿墙交付。";break;
        }
    }
    static string RecipientName(string id){
        switch(id){
        case "Huntress Quest":return "女猎手";
        case "Huntress Quest Runt":return "幼兽";
        case "Great Gourmand":return "梅尔格温";
        case "Bay Final Treasure":return "米戈";
        case "Journal":return "努努";
        case "Extractor Blue":case "Extractor Blue Worms":return "奇洛托";
        case "Brolly Get":return "织姬";
        case "Roach Killing":return "克鲁尔与班金";
        default:return "交付人";
        }
    }
    void ChapterList(Wish row){
        if(row.id=="Citadel Ascent Melodies"){
            var missing=new List<string>(3);
            bool cylinder=NeedCylinder();
            if(!Flag("HasMelodyConductor"))missing.Add("指挥家");
            if(!Flag("HasMelodyArchitect"))missing.Add("建筑师");
            if(!Flag("HasMelodyLibrarian"))missing.Add(cylinder?"管理员（先找圣歌音筒）":"管理员（带去音筒）");
            row.counts=(3-missing.Count)+"/3 段";
            row.chapterComplete=missing.Count==0;
            row.checklist=missing.Count==0?"旋律已学齐 · 返回升降机合奏":"未学 · "+string.Join("、",missing.ToArray());
        }
        if(row.id=="Black Thread Pt5 Heart"){
            int got=HeartCount();
            row.counts=Math.Min(3,got)+"/3 颗";
            row.checklist=got>=3?"古之心已足够 · 回颓败教堂":"还需 "+(3-got)+" 颗古之心 · 可选剩余来源";
        }
    }
    void ChapterNote(Wish row){
        if(row.id=="Black Thread Pt5 Heart" && row.stageState=="HeartsReturn")
            row.advice="回颓败教堂找蜗牛萨满。已有三颗就能推进，不用继续找第四颗。";
        if(row.id!="Citadel Ascent Melodies")return;
        if(row.chapterComplete){row.advice="前往圣堡核心的升降机，在雕像前演奏三重旋律。";return;}
        if(row.point==null)return;
        if(MarkId(row.point)=="479717"){row.advice="先取走圣歌音筒，再回管理员身边播放。";return;}
        switch(ProgressFlag(row.point)){
        case "HasMelodyLibrarian":row.advice=NeedCylinder()?"先寻找圣歌音筒，再带回低语书库。":"圣歌音筒已经拿到，交给管理员播放。";break;
        case "HasMelodyArchitect":row.advice="到机枢核心，解开四柱谜题学习建筑师的旋律。";break;
        case "HasMelodyConductor":row.advice="在高庭的镀金穹顶找到指挥家，学会指挥家的旋律。";break;
        }
    }
    bool CarryingRasher(){
        return !pd.GourmandGivenMeat && HasMaterial(pd,"Courier Supplies Gourmand");
    }
    // The rasher decays. When it is on hand, even a partial turn-in takes priority over other food.
    bool PlanMeal(Wish row){
        DestinationSet dest;
        if(CarryingRasher()){
            if(stageTargets.TryGetValue("Return:Great Gourmand",out dest))
                OptionsFor(row,dest.pins,false,false,"先送熏肉");
            else row.kind="尽快送到圣堡餐厅";
            return true;
        }
        List<Pin> meals;
        if(!supplies.TryGetValue(row.id,out meals))return false;
        // The cellar is locked until the tavern keeper has been paid. Do not modify the shared source list.
        bool pay=!pd.HalfwayNectarPaid && !pd.GourmandGivenNectar && !row.fulfilled.Contains("Vintage Nectar");
        var legs=new List<Pin>(meals.Count);
        foreach(var p in meals){
            string mark=MarkId(p);
            if(mark=="479166" && pay){
                if(!pd.IsAnyCursed && stageTargets.TryGetValue("Kreg",out dest))legs.AddRange(dest.pins);
                continue;
            }
            if(mark=="479174" && (pd.GourmandGivenMeat || row.fulfilled.Contains("Courier Supplies Gourmand")))continue;
            legs.Add(p);
        }
        OptionsFor(row,legs,true,false,"食材来源");
        return true;
    }
    void GourmandNote(Wish row){
        if(CarryingRasher()){
            row.advice="熏肉会变质，先送到圣堡餐厅交给梅尔格温。其余食材可以之后再送。";
            return;
        }
        if(row.point!=null && row.point.n=="HH Bartender"){
            row.kind=row.role="购买陈年蜜露";
            row.advice="先找克雷吉付钱，再进酒馆地下室。解决伏击后取走陈年蜜露。";
            return;
        }
        switch(row.point==null?null:MarkId(row.point)){
        case "479220":row.advice="接取委托后去苔栖乡，和苔藓德鲁伊交谈领取苔莓浓汤。";break;
        case "479166":row.advice="已付过钱，去中途酒馆地下室解决伏击，再拿陈年蜜露。";break;
        case "479174":row.advice="先救出送货员，再到钟心镇领熏肉。它会变质，领到就送去圣堡餐厅。";break;
        case "479219":row.advice="在卡拉卡沙川检查可破坏的墙壁和地板，进入隐藏通道取硬壳果。";break;
        case "478993":row.advice="到罪途挑战厨师，获胜后取走腌淤秽蛆。入口需要二段跳。";break;
        default:
            if(pd.IsAnyCursed && !pd.HalfwayNectarPaid && !row.fulfilled.Contains("Vintage Nectar"))
                row.advice="受诅咒期间暂时无法购买陈年蜜露。解除后回中途酒馆找克雷吉。";
            break;
        }
    }
}
}
