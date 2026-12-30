using System;
using System.Collections.Generic;
using UnityEngine;
namespace Loom {
public sealed partial class Atlas {
    // Use named inventory entries for unique objects, never a total to guess which of several
    // possible rooms was visited. Consumed objects are checked against their own hand-in state.
    static bool HasMaterial(PlayerData d,string item){
        return d!=null && d.Collectables!=null && !string.IsNullOrEmpty(item) && d.Collectables.GetData(item).Amount>0;
    }
    static bool Finished(PlayerData data,string quest){
        if(data==null || data.QuestCompletionData==null || string.IsNullOrEmpty(quest))return false;
        var q=data.QuestCompletionData.GetData(quest);
        return q.IsCompleted || q.WasEverCompleted;
    }
    static bool? RewardRecord(string id,PlayerData d){
        if(d==null)return null;
        switch(id){
            case TroupeSpool:return d.MetCaravanTroupeLeaderJudge;
            case ShermaSpool:return Finished(d,"Save Sherma");
            case "478043":return d.hasJournal;
            case "478252":return d.pinGalleriesCompleted>0?(bool?)true:null;
            case "478993":return d.gotPickledRoachEgg || d.GourmandGivenEgg || HasMaterial(d,"Pickled Roach Egg") || Finished(d,"Great Gourmand");
            case "479166":return d.GourmandGivenNectar || HasMaterial(d,"Vintage Nectar") || Finished(d,"Great Gourmand");
            case "479174":return d.GourmandGivenMeat || HasMaterial(d,"Courier Supplies Gourmand") || Finished(d,"Great Gourmand");
            case "479220":return d.GourmandGivenStew || HasMaterial(d,"Mossberry Stew") || Finished(d,"Great Gourmand");
            case "479219":return d.GourmandGivenCoral || HasMaterial(d,"Coral Ingredient") || Finished(d,"Great Gourmand") ? (bool?)true:null;
            case "479256":return HasMaterial(d,"Snare Soul Churchkeeper") || Finished(d,"Soul Snare");
            case "479258":return HasMaterial(d,"Snare Soul Bell Hermit") || Finished(d,"Soul Snare");
            case "478863":return HasMaterial(d,"Snare Soul Swamp Bug") || Finished(d,"Soul Snare") ? (bool?)true:null;
            case "479433":return HasMaterial(d,"Plasmium Gland") || Finished(d,"Extractor Blue Worms");
            case "479470":return HasMaterial(d,"Craw Summons") || d.OpenedCrowSummonsDoor || d.encounteredCrowCourt || d.defeatedCrowCourt;
            case "506757":return HasMaterial(d,"White Flower") || Finished(d,"Black Thread Pt6 Flower");
            case "479289":return d.ConstructedFarsight || HasMaterial(d,"Farsight") ? (bool?)true:null;
            case "478783":return HasMaterial(d,"Wood Witch Item") || Finished(d,"Wood Witch Curse") ? (bool?)true:null;
            case "478457":return HasMaterial(d,"Broken SilkShot") || (d.Tools!=null && (d.Tools.GetData("WebShot Forge").IsUnlocked ||
                    d.Tools.GetData("WebShot Architect").IsUnlocked || d.Tools.GetData("WebShot Weaver").IsUnlocked))?(bool?)true:null;
            case "480956":return HasMaterial(d,"Extractor Machine Pins") || d.BelltownDoctorCuredCurse || Finished(d,"Doctor Curse Cure") ? (bool?)true:null;
            case "478348":return Finished(d,"Crow Feathers");
            case "479233":return d.GotGourmandReward || Finished(d,"Great Gourmand");
            case "479167":return Finished(d,"Journal");
            case "1116818":return d.pickedUpLightningBulb || HasMaterial(d,"Bay Lightning Shield") || Finished(d,"Obtain Lightning Shield");
            case "1116913":return d.collectedPirateLodestone || HasMaterial(d,"Bay Wayfinder Stone");
            default:return null;
        }
    }
    // Countable sources are distinct from the wish's total. A dropped bell may move before it is picked up.
    static readonly string[] bellUpper={"2cac4d162ca3bf","8d1f34b2ecf42a","1802b0dfc156bf","1c64a71d84cfe5","0a0b75ca4346fa","340cc575b4f9a1","22b48342d8098d"};
    static readonly string[] bellLower={"8dd94799b6d8de","46ede02de07cf1","8f76de9391d4cf","6b9abf32c9dbe0","946cf667607002","058552e1e01bc8","1d1b84cb0dc7b4"};
    static string BellOwner(string room,string anchor){
        var ids=room=="Belltown_04"?bellUpper:room=="Belltown_basement_03"?bellLower:null;
        if(ids==null || string.IsNullOrEmpty(anchor))return null;
        for(int i=0;i<ids.Length;i++)if(anchor==(i==0?"Quest Bell Dropper":"Quest Bell Dropper ("+i+")"))return ids[i];
        return null;
    }
    static bool IsBellSource(Pin p){return p.q=="Shiny Bell Goomba" && p.cat=="任务道具";}
    static bool SharedSource(Pin p){return IsBellSource(p) || p.q=="Mossberry Collection 1" || p.q=="Skull King";}
    static string ItemForSinglePickup(Pin p){
        switch(p.q){
            case "Skull King":return "Skull King Fragment";
            case "Giant Gull Hunt":return "Giant Gull Remains";
            case "Beastfly Hunt":return "Beastfly Remains";
            case "Ant Trapper":return "Ant Trapper Item";
            case "Broodmother Hunt":return "Broodmother Remains";
            case "Doctor Curse Cure":return "Extractor Machine Pins";
        }
        return null;
    }
    static bool CollectedRelic(PlayerData d,string name){
        if(d.Relics==null)return false;
        var item=d.Relics.GetData(name);
        return item.IsCollected || item.IsDeposited;
    }
    // An exchanged key, displayed memento or donated relic may already have left the bag.
// Counts come exclusively from the current PlayerData. Do not consult account-wide achievements.
    // __COUNTS__
    static readonly string[] missing481034={"深坞","远野","灰沼","钟心镇","风蚀长阶","圣堡钟道","罪石牢狱","壳木林","腐汁泽","腐殖渠"};
    static readonly string[] missing481031={"圣咏殿","圣堡工厂","圣堡钟道","高庭","始源钟殿","忆廊"};
    static readonly string[] missing481036={"阿特拉织巢地图","圣咏殿地图","罪石牢狱地图","巨扉圣门地图","圣堡工厂地图","机枢核心地图","低语书库地图","高庭地图","白愈厅地图","摇篮圣所地图","忆廊地图","腐殖渠地图","深渊地图","翠庭地图","苔藓之地地图","髓骨洞窟地图","深坞地图","远野地图","猎者小径地图","沙噬虫道地图","卡拉卡沙川地图","雪灵山地图","罪途地图","灰沼地图","腐汁泽地图","钟心镇地图","壳木林地图","风蚀长阶地图","纺络湾地图","岛屿地图集","劫掠者堡垒地图","加莫加地图","溺亡海渊地图"};
    static bool CollectionTally(PlayerData d,string id,out int done,out int limit,out ulong missing,out string[] names){
        done=limit=0;missing=0;names=null;
        if(d==null)return false;
        switch(id){
            case "481027":case "481033":
                done=Math.Max(0,(d.silkMax-9)*2+d.silkSpoolParts);limit=id=="481027"?2:18;return true;
            case "481029":case "481038":
                done=Math.Max(0,(d.maxHealthBase-5)*4+d.heartPieces);limit=id=="481029"?4:20;return true;
            case "481034": limit=10; names=missing481034;
                if(d.UnlockedDocksStation)done++;else missing|=1UL<<0;
                if(d.UnlockedBoneforestEastStation)done++;else missing|=1UL<<1;
                if(d.UnlockedGreymoorStation)done++;else missing|=1UL<<2;
                if(d.UnlockedBelltownStation)done++;else missing|=1UL<<3;
                if(d.UnlockedCoralTowerStation)done++;else missing|=1UL<<4;
                if(d.UnlockedCityStation)done++;else missing|=1UL<<5;
                if(d.UnlockedPeakStation)done++;else missing|=1UL<<6;
                if(d.UnlockedShellwoodStation)done++;else missing|=1UL<<7;
                if(d.UnlockedShadowStation)done++;else missing|=1UL<<8;
                if(d.UnlockedAqueductStation)done++;else missing|=1UL<<9;
                return true;
            case "481031": limit=6; names=missing481031;
                if(d.UnlockedSongTube)done++;else missing|=1UL<<0;
                if(d.UnlockedUnderTube)done++;else missing|=1UL<<1;
                if(d.UnlockedCityBellwayTube)done++;else missing|=1UL<<2;
                if(d.UnlockedHangTube)done++;else missing|=1UL<<3;
                if(d.UnlockedEnclaveTube)done++;else missing|=1UL<<4;
                if(d.UnlockedArboriumTube)done++;else missing|=1UL<<5;
                return true;
            case "481036": limit=33; names=missing481036;
                if(d.mapAllRooms){done=limit;return true;}
                if(d.HasWeavehomeMap)done++;else missing|=1UL<<0;
                if(d.HasHallsMap)done++;else missing|=1UL<<1;
                if(d.HasSlabMap)done++;else missing|=1UL<<2;
                if(d.HasSongGateMap)done++;else missing|=1UL<<3;
                if(d.HasCitadelUnderstoreMap)done++;else missing|=1UL<<4;
                if(d.HasCogMap)done++;else missing|=1UL<<5;
                if(d.HasLibraryMap)done++;else missing|=1UL<<6;
                if(d.HasHangMap)done++;else missing|=1UL<<7;
                if(d.HasWardMap)done++;else missing|=1UL<<8;
                if(d.HasCradleMap)done++;else missing|=1UL<<9;
                if(d.HasArboriumMap)done++;else missing|=1UL<<10;
                if(d.HasAqueductMap)done++;else missing|=1UL<<11;
                if(d.HasAbyssMap)done++;else missing|=1UL<<12;
                if(d.HasCloverMap)done++;else missing|=1UL<<13;
                if(d.HasMossGrottoMap)done++;else missing|=1UL<<14;
                if(d.HasBoneforestMap)done++;else missing|=1UL<<15;
                if(d.HasDocksMap)done++;else missing|=1UL<<16;
                if(d.HasWildsMap)done++;else missing|=1UL<<17;
                if(d.HasHuntersNestMap)done++;else missing|=1UL<<18;
                if(d.HasCrawlMap)done++;else missing|=1UL<<19;
                if(d.HasCoralMap)done++;else missing|=1UL<<20;
                if(d.HasPeakMap)done++;else missing|=1UL<<21;
                if(d.HasDustpensMap)done++;else missing|=1UL<<22;
                if(d.HasGreymoorMap)done++;else missing|=1UL<<23;
                if(d.HasSwampMap)done++;else missing|=1UL<<24;
                if(d.HasBellhartMap)done++;else missing|=1UL<<25;
                if(d.HasShellwoodMap)done++;else missing|=1UL<<26;
                if(d.HasJudgeStepsMap)done++;else missing|=1UL<<27;
                if(d.HasBayTownMap)done++;else missing|=1UL<<28;
                if(d.HasBaySeaMap)done++;else missing|=1UL<<29;
                if(d.HasBayFortMap)done++;else missing|=1UL<<30;
                if(d.HasBlueIslandMap)done++;else missing|=1UL<<31;
                if(d.HasBayKelpForestMap)done++;else missing|=1UL<<32;
                return true;
            default:return false;
        }
    }
    // __COUNTS_END__
    string lastCounter,baseHint,cachedHint;
    int lastCount;
    ulong lastMissing;
    string CollectionHint(PlayerData d,string id,string note){
        int done,limit;ulong missing;string[] names;
        if(!CollectionTally(d,id,out done,out limit,out missing,out names))return note;
        if(id==lastCounter && done==lastCount && missing==lastMissing && note==baseHint)return cachedHint;
        lastCounter=id;lastCount=done;lastMissing=missing;baseHint=note;
        var output=new System.Text.StringBuilder();
        output.Append("本档进度　").Append(Math.Min(done,limit)).Append(" / ").Append(limit);
        if(done>=limit)output.Append("　已满足条件");
        else if(names!=null){
            output.Append("\n还缺　");
            bool first=true;
            for(int i=0;i<names.Length;i++)if((missing&(1UL<<i))!=0){
                if(!first)output.Append("、");
                output.Append(names[i]);first=false;
            }
        }else output.Append("　还差 ").Append(limit-done).Append(" 枚");
        output.Append("\n").Append(note);
        return cachedHint=output.ToString();
    }
    // __COLLECTION_END__
    bool? ExtraRecord(string id){
        int completed,threshold;ulong missing;string[] names;
        if(CollectionTally(pd,id,out completed,out threshold,out missing,out names))return completed>=threshold;
        if(id=="479359")return Finished(pd,"Shakra Final Quest");
        if(id=="479346")return Finished(pd,"Great Gourmand");
        switch(id){
            case "479326":return pd.pinGalleriesCompleted>=2;
            case "480058":return Flag("HasMelodyArchitect") && Flag("HasMelodyConductor") && Flag("HasMelodyLibrarian");
            case "479721":return pd.MateriumCollected!=null && pd.MateriumCollected.GetData("Smeltstone").IsCollected;
            case "479225":return pd.MateriumCollected!=null && pd.MateriumCollected.GetData("Voltstone").IsCollected;
            case "479619":return pd.MateriumCollected!=null && pd.MateriumCollected.GetData("Magnetite").IsCollected;
            case "478247":return Saved("Bone_04","Rock Roller_item_Rock Rollers") || Saved("Bone_06","Rock Roller_item_Rock Rollers");
            case "1117088":return pd.BayMansionAttendantGaveKey || HasMaterial(pd,"Mansion Bedroom Key") ||
                Saved("Bay_Mansion_Interior_top","bay_mansion_key_gate");
            case "1117071":return pd.bayTownGreeter_gaveFlag || HasMaterial(pd,"Hornet House Flag") || pd.BelltownHouseFlagInstalled;
            case "479542":return HasMaterial(pd,"Memento Surface") || (pd.MementosDeposited!=null && pd.MementosDeposited.GetData("Memento Surface").IsDeposited);
            case "478530":return CollectedRelic(pd,"Psalm Cylinder Grindle");
            case "479251":return CollectedRelic(pd,"Seal Chit City Merchant");
            case "479265":return pd.UnlockedFastTravelTeleport;
            default:return null;
        }
    }
    static string MaterialEvidence(Pin p){
        if(p.mark!=null && p.mark.cat=="成就")switch(p.mark.id){
            case "479359":case "479346":return "祈愿完成记录";
            case "481031":case "481034":return "独立站点开通记录";
            case "481036":return "地区地图持有记录";
            case "481027":case "481029":case "481033":case "481038":return "已合成与零散碎片";
        }
        switch(MarkId(p)){
            case "479326":return "投针第二项领奖记录";
            case "480058":return "三段旋律的学习记录";
            case "479087":return "升降机解锁";
            case "479048":case "479360":case "479202":case "481024":return "在此与努努交谈";
            case "479721":case "479225":case "479619":return "物质库登记";
            case "478247":case "478249":case "478250":return "燧晶拾取记录";
            case "1116890":return "钥匙拾取或开门记录";
            case "1117088":return "盐仆交付或开门记录";
            case "1117071":return "布拉克赠送或挂旗记录";
            case "479542":case "479251":case "478530":return "收取或陈列记录";
            case "479265":return "唤兽曲解锁";
            case TroupeSpool:return "穆什卡的领奖对话";
            case ShermaSpool:return "谢尔玛的救援任务";
            case "478043":return "猎人日志";
            case "479436":return "蚤托邦领奖记录";
            case "478252":return "投针首胜或第三幕拾取";
            case "479233":return "珍馐任务领奖";
            case "478993":case "479166":case "479174":case "479220":case "479219":
            case "479256":case "479258":case "478863":case "479433":case "479470":
            case "506757":case "479289":case "478783":case "478457":case "480956":
            case "1116818":case "1116913":return "持有或交付记录";
            case "478348":case "479167":return "任务奖励";
        }
        if(p.cat=="苔莓" && p.n=="Mossberry Pickup")return "飞虫掉落拾取记录";
        if(IsBellSource(p))return "现场拾取记录";
        if(p.cat=="任务道具" && ItemForSinglePickup(p)!=null)return "持有或交付记录";
        return null;
    }
    bool CheckMaterial(Pin p,out bool done){
        var data=pd;
        string id=MarkId(p);
        bool? v=RewardRecord(id,data);
        if(v.HasValue){done=v.Value;return true;}
        done=false;
        if(id=="478252"){done=Saved("Bone_12","Ladybug Craft Pickup");return true;}
        if(id=="479436"){done=Saved("Aqueduct_05","Caravan Troupe Leader Fleatopia NPC");return true;}
        if(IsBellSource(p)){
            done=IsCollectedHere(p) || (profile.found.Contains("bell/"+p.id) && (Finished(data,p.q)||HasMaterial(data,"Silver Bellclapper")));
            return true;
        }
        if(p.cat=="任务道具"){
            if(p.q=="Giant Gull Hunt" && data.collectedGiantGullRemains){done=true;return true;}
            string single=ItemForSinglePickup(p);
            if(single!=null && (HasMaterial(data,single)||Finished(data,p.q))){done=true;return true;}
        }
        return false;
    }
}
}

