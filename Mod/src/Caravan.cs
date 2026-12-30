using System;
using System.Linq;
using UnityEngine;
using Stop=GlobalEnums.CaravanTroupeLocations;
namespace Loom {
public sealed partial class Atlas {
    // The rescue counters, the travelling camp, and the item received there are separate records.
    const string TroupeSpool="478820",ShermaSpool="479180";
    static readonly string[] campLeader={"477856","478022","478818","479437"};
    static readonly string[] campRoom={"Bone_10","Greymoor_08","Coral_Judge_Arena","Aqueduct_05"};
    static readonly string[] campTitle={"髓骨洞窟","灰沼","巨扉圣门","蚤托邦"};
    static readonly Vector2[] campPoint={new Vector2(38.39f,16.936f),new Vector2(37.95f,5.03f),new Vector2(29.38f,24.92f),new Vector2(123.043f,9.848f)};
    Pin innHost,innReward,thumper,churchFlea;
    Pin brew,festivalQuest,pavoKey,fortLocket;
    bool fortDeparted;
    // One collectible. This mirrors TestGameObjectActivator.QuestTest.CheckAccepted exactly.
    static bool FortShifted(PlayerData data){
        return data.QuestCompletionData!=null && data.QuestCompletionData.GetData("Bay Final Treasure Final").IsAccepted;
    }
    void PlaceFortLocket(bool departed){
        if(fortLocket==null)return;
        if(departed){AtActor(fortLocket,Find("Bay_Fort_07"),new Vector2(6.626f,10.282f));return;}
        var outside=Find("Bay_Fort_07");var cabin=Find("Bay_Fort_Sub");
        if(outside==null || cabin==null || outside.main==null)return;
        AtActor(fortLocket,outside,new Vector2(111.83f,11.81f));
        // Route terminates inside. The large map keeps its exterior entrance.
        fortLocket.room=cabin;fortLocket.x=12.51f;fortLocket.y=7.2f;
    }
    // Values are authored from four ToolItemStatesLiquid references, not map offsets.
    static int BrewStop(Stop stage,bool festival){
        if(stage==Stop.Aqueduct)return festival?3:2;
        return stage==Stop.CoralJudge?1:0;
    }
    static Vector2 BrewLocation(int phase){
        switch(phase){
            case 1:return new Vector2(39.84f,24.34f);
            case 2:return new Vector2(105.993f,9.4118f);
            case 3:return new Vector2(117.794f,8.049f);
            default:return new Vector2(29.68f,4.36f);
        }
    }
    int brewStop;
    Pin aspidBerry,aspidLate,churchKeeper,churchSoul,movingRoller;
    bool graveSide;
    Pin troupeReward,festivalLeader,festivalKratt,festivalVog,festivalGrishkin,festivalVarga,crowLetter;
    string crowScene;
    bool locatedLetter;
    static bool Festival(PlayerData data){
        // The additive loader selects the festival on its intro flag, before the first visit.
        return data.CaravanTroupeLocation==Stop.Aqueduct && (data.FleaGamesStarted || data.FleaGamesCanStart);
    }
    int campStamp=-1,spoolStage=2;
    static string MarkId(Pin p){return p.mark==null?null:p.mark.id;}
    static int StandingAt(string id){
        switch(id){
            case "477856":case "477854":case "477855":case "483726":case "483727":return 1;
            case "478022":case "478023":case "478026":case "478288":case "483730":return 2;
            case "478818":case "479200":case "483728":case "483729":return 3;
            case "479437":case "481061":case "481062":case "481066":case "483731":return 4;
            default:return 0;
        }
    }
    static int SteelRestState(PlayerData data,string scene){
        if(data==null || data.permadeathMode==GlobalEnums.PermadeathModes.Off ||
           data.SteelQuestSpots==null || data.QuestCompletionData==null)return 0;
        var q=data.QuestCompletionData.GetData("Steel Sentinel");
        if(!q.IsAccepted && !q.IsCompleted)return 0;
        foreach(var spot in data.SteelQuestSpots){
            if(spot!=null && spot.SceneName==scene)return spot.IsSeen?2:1;
        }
        return 0;
    }
    bool AtThisCamp(Pin p,Stop stage,bool act3,bool festival){
        if(p.mark!=null){
            if(p.mark.steelRest)return SteelRestState(pd,p.room.s)!=0;
            if(p.mark.id=="479742" && pd.permadeathMode==GlobalEnums.PermadeathModes.Off)return false;
            if(p.mark.id=="479184" && pd.permadeathMode!=GlobalEnums.PermadeathModes.Off)return false;
        }
        if(p.mark!=null && (p.mark.id=="478222" || p.mark.id=="480948")){
            // The replacement is a child of both Black Thread World and
            // Rock Rollers Quest Not Completed. Only one item can be collected.
            bool replacement=act3 && pd.QuestCompletionData!=null && !Finished(pd,"Rock Rollers");
            return (p.mark.id=="480948")==replacement;
        }
        if(p.mark!=null && p.mark.thirdActOnly && !act3 && !audit)return false;
        if(p==crowLetter)return act3 && locatedLetter;
        if(p.cat=="角色"){
            bool steel=pd.permadeathMode!=GlobalEnums.PermadeathModes.Off;
            if(MarkId(p)=="479995" || p.n=="Grub Farmer Mimic")return steel;
            if(MarkId(p)=="478266" || p.n=="Grub Farmer NPC")return !steel;
            if(MarkId(p)=="478320" || p.n=="Bell Hermit")return !act3 && !pd.soulSnareReady;
        }
        if(MarkId(p)=="478251")return pd.IsPinGallerySetup && !act3;
        if(p.campOnly!=0){
            if(p.campOnly!=1+(int)stage)return false;
            if(festival && !pd.FleaGamesStarted && p!=festivalLeader)return false;
            switch(MarkId(p)){
                case "483726":case "478288":case "483728":case "481062":
                    return pd.CaravanLechReturnedToCaravan || festival && pd.FleaGamesStarted;
                case "483727":case "483730":case "479200":case "481061":
                    return pd.MetTroupeHunterWild || festival && pd.FleaGamesStarted;
            }
            if(p.n=="Caravan Lech Wounded" && pd.CaravanLechReturnedToCaravan)return false;
            return true;
        }
        if(p.kind!="bench")return true;
        switch(p.room.s){
            case "Bone_10":return act3 || stage==Stop.Bone;
            case "Coral_Judge_Arena":return stage==Stop.CoralJudge;
            case "Greymoor_08_caravan":return stage==Stop.Greymoor;
        }
        switch(p.key){
            case "greymoor_08_caravan":return stage==Stop.Greymoor;
            case "aqueduct_05_pre":return stage!=Stop.Aqueduct && !festival;
            case "aqueduct_05_caravan":return stage==Stop.Aqueduct && !festival;
            case "aqueduct_05_festival":return stage==Stop.Aqueduct && festival;
        }
        return true;
    }
    // Both merchant objects use City Merchant Stock. Keep exactly one pin per offer.
    readonly System.Collections.Generic.List<Pin> enclaveShop=new System.Collections.Generic.List<Pin>(11);
    void IndexCaravan(){
        enclaveShop.Clear();
        bool hasChit=all.Exists(q=>MarkId(q)=="479251");
        foreach(var p in all){
            string id=MarkId(p);
            if(id=="479251")enclaveShop.Add(p);
            else if(p.room.s=="Song_Enclave" && p.n!=null && p.n.StartsWith("City Merchant ",StringComparison.Ordinal)){
                if(p.mark==null && (p.id=="bc32d15d432116" || p.id=="d268e4d301418a" || p.id=="0fa99321142605" || p.id=="a8c66251dd8055" || p.id=="7befda164150d0" || p.id=="a785f43d54f46b" || p.id=="3ab01e2aa90824" || p.id=="ee66e1082f2adf" || p.id=="795ed39c2e87de" || p.id=="1bd383d469e656" || p.id=="f29b414139c3cc" || (hasChit && p.n=="City Merchant Seal Chit")))p.related=true;
                else enclaveShop.Add(p);
            }
            if(id=="478141")aspidBerry=p;
            if(id=="478247")movingRoller=p;
            if(id=="478040")innHost=p;
            if(id=="478348")innReward=p;
            if(id=="478224")thumper=p;
            if(id=="478219")churchFlea=p;
            if(id=="478025")brew=p;
            if(id=="1116835")fortLocket=p;
            if(id=="479444")festivalQuest=p;
            if(id=="479171")pavoKey=p;
            if(id=="477833")churchKeeper=p;
            if(id=="479256")churchSoul=p;
            if(p.id=="17ddc789c2b70b")aspidLate=p;
            if(id==TroupeSpool)troupeReward=p;
            if(id=="479437")festivalLeader=p;
            if(id=="481062")festivalKratt=p;
            if(id=="481061")festivalVog=p;
            if(id=="481066")festivalGrishkin=p;
            if(id=="483731")festivalVarga=p;
            if(id=="479470")crowLetter=p;
            if(p.cat=="角色"){
                p.campOnly=StandingAt(id);
                if(p.campOnly==0 && (p.n.StartsWith("Caravan Troup",StringComparison.Ordinal) || p.n=="Caravan Lech Wounded")){
                    int i=Array.IndexOf(campRoom,p.room.s);
                    if(i>=0)p.campOnly=i+1;
                }
            }
        }
        if(aspidBerry!=null && aspidLate!=null)aspidLate.related=true;
    }
    // A single stable pin ID preserves favourites, manual marks and route targets across moves.
    static int StopForSpool(Stop where,bool received){
        return !received && (where==Stop.Bone || where==Stop.Greymoor)?(int)where:2;
    }
    void AtActor(Pin p,Floor place,Vector2 v){
        if(p==null || place==null || place.main==null)return;
        var area=Owner(place,v.x,v.y);
        if(area==null)return;
        p.room=place;p.x=v.x;p.y=v.y;p.area=area;
        p.xy=Project(place,area,v.x,v.y);p.findText=null;
        if(p.mark!=null)p.mark.tile=area.name;
    }
    bool UpdateCaravan(PlayerData data){
        bool eastOpen=Saved("Halfway_01","Hornet_pressure_plate_small_persistent");
        bool departed=FortShifted(data);
        bool festival=Festival(data);
        int stamp=(int)data.CaravanTroupeLocation+(data.MetCaravanTroupeLeaderJudge?8:0)+(festival?16:0)+(data.blackThreadWorld?32:0)+
            (data.FleaGamesStarted?64:0)+(data.MetTroupeHunterWild?128:0)+(data.CaravanLechReturnedToCaravan?256:0)+(data.CaravanLechSaved?512:0)+(data.soulSnareReady?1024:0)+(data.permadeathMode!=GlobalEnums.PermadeathModes.Off?2048:0)+
            (data.bonegraveOpen?4096:0)+(data.churchKeeperBonegraveConvo?8192:0)+(data.bone03_openedTrapdoorForRockRoller?16384:0)+(departed?32768:0)+(eastOpen?65536:0);
        if(stamp==campStamp && crowScene==data.CrowSummonsAppearedScene)return false;
        campStamp=stamp;
        fortDeparted=departed;PlaceFortLocket(departed);
        // Both variants use the same rescue flag. Keep the visible entrance on the map.
        if(churchFlea!=null){
            Vector2 fleaPosition=data.blackThreadWorld?new Vector2(181.0818f,24.4464f):new Vector2(181.6113f,23.1923f);
            churchFlea.x=fleaPosition.x;churchFlea.y=fleaPosition.y;
        }
        if(thumper!=null)AtActor(thumper,Find(data.blackThreadWorld?"Tut_01b":"Tut_01"),data.blackThreadWorld?new Vector2(115.4135f,39.5032f):new Vector2(101.12f,17.42f));
        // Only change the display portal. Routing and target selection use the real bartender.
        var innStreet=Find("Greymoor_03");
        if(innStreet!=null && innStreet.main!=null){
            float x=eastOpen?71.5f:43f;
            var entrance=Project(innStreet,Owner(innStreet,x,15f),x,15f);
            if(innHost!=null)innHost.xy=entrance;
            if(innReward!=null)innReward.xy=entrance;
        }
        if(enclaveShop.Count>0){
            var shopRoom=Find("Song_Enclave");
            var stall=data.blackThreadWorld?new Vector2(101.47f,7.5862f):new Vector2(78.99f,8.14f);
            foreach(var offer in enclaveShop)AtActor(offer,shopRoom,stall);
        }
        // The keeper walks to the graveyard entrance until the first conversation there.
        graveSide=data.bonegraveOpen && !data.churchKeeperBonegraveConvo;
        var keeperPosition=new Vector2(graveSide?31f:71.979f,8.31f);
        var town=Find("Bonetown");
        AtActor(churchKeeper,town,keeperPosition);
        AtActor(churchSoul,town,keeperPosition);
        // One drop moves through the trapdoor. Only update on a camp/door state change.
        if(movingRoller!=null){
            bool opened=data.bone03_openedTrapdoorForRockRoller;
            AtActor(movingRoller,Find(opened?"Bone_06":"Bone_04"),opened?new Vector2(84.94f,40.44f):new Vector2(165.86f,22.31f));
        }
        if(aspidBerry!=null && aspidLate!=null){
            if(data.blackThreadWorld)AtActor(aspidBerry,aspidLate.room,new Vector2(aspidLate.x,aspidLate.y));
            else AtActor(aspidBerry,Find("Bonetown"),new Vector2(282.34f,49.3f));
        }
        if(troupeReward!=null){
            spoolStage=StopForSpool(data.CaravanTroupeLocation,data.MetCaravanTroupeLeaderJudge);
            AtActor(troupeReward,Find(campRoom[spoolStage]),campPoint[spoolStage]);
            troupeReward.text=spoolStage==2?"灵丝轴碎片":"灵丝轴碎片 · 迁营前置";
            if(galleryOwner==troupeReward){ReleaseGallery();if(detail==troupeReward)OpenGallery(troupeReward);}
        }
        brewStop=BrewStop(data.CaravanTroupeLocation,festival);
        AtActor(brew,Find(campRoom[Math.Min(3,brewStop+1)]),BrewLocation(brewStop));
        AtActor(pavoKey,Find("Belltown"),data.blackThreadWorld?new Vector2(75.18f,7.88f):new Vector2(76.7f,8.0038f));
        var place=Find(campRoom[3]);
        AtActor(festivalQuest,place,festival && data.FleaGamesStarted?new Vector2(156.01f,11.452f):new Vector2(153.6917f,11.4067f));
        AtActor(festivalLeader,place,festival?(data.FleaGamesStarted?new Vector2(156.01f,11.452f):new Vector2(153.692f,11.407f)):campPoint[3]);
        AtActor(festivalVog,place,festival?new Vector2(179.14f,9.02f):new Vector2(153.77f,10.08f));
        AtActor(festivalKratt,place,festival?new Vector2(200.91f,7.54f):new Vector2(131.063f,9.429f));
        AtActor(festivalGrishkin,place,festival?new Vector2(113.92f,9.35f):new Vector2(105.993f,9.412f));
        AtActor(festivalVarga,place,festival?new Vector2(175.593f,10.53f):new Vector2(199.54f,8.01f));
        crowScene=data.CrowSummonsAppearedScene;locatedLetter=false;
        if(crowLetter!=null && !string.IsNullOrEmpty(crowScene)){
            var home=Find(crowScene);
            if(home!=null && home.main!=null){
                var benches=home.pins.Where(b=>b.kind=="bench" && AtThisCamp(b,data.CaravanTroupeLocation,data.blackThreadWorld,festival)).ToList();
                var bench=benches.Count==1?benches[0]:benches.FirstOrDefault(b=>home.s==data.respawnScene && b.n==data.respawnMarkerName);
                // A save names a room, not an exact drop. Don't fabricate a precise pickup coordinate.
                if(bench!=null){AtActor(crowLetter,home,new Vector2(bench.x,bench.y));locatedLetter=true;}
                else if(benches.Count>0){AtActor(crowLetter,home,new Vector2(home.w*.5f,home.h*.5f));locatedLetter=true;}
            }
        }
        if(galleryOwner!=null && (galleryOwner==festivalLeader || galleryOwner==festivalVog || galleryOwner==festivalKratt ||
           galleryOwner==festivalGrishkin || galleryOwner==aspidBerry || galleryOwner==crowLetter || galleryOwner==churchKeeper ||
           galleryOwner==churchSoul || galleryOwner==movingRoller || galleryOwner==brew || galleryOwner==festivalQuest || galleryOwner==pavoKey || galleryOwner==fortLocket || galleryOwner==thumper || enclaveShop.Contains(galleryOwner) || MarkId(galleryOwner)=="479435" || MarkId(galleryOwner)=="476892")){
            var changed=galleryOwner;
            ReleaseGallery();
            if(detail==changed)OpenGallery(changed);
        }
        if(target!=null && !AtThisCamp(target,data.CaravanTroupeLocation,data.blackThreadWorld,festival)){
            if(target.cat=="角色" && Array.IndexOf(campLeader,MarkId(target))>=0)
                target=all.Find(p=>p.cat=="角色" && p.campOnly==1+(int)data.CaravanTroupeLocation && Array.IndexOf(campLeader,MarkId(p))>=0);
            else if(MarkId(target)=="478222" || MarkId(target)=="480948"){
                string replacement=MarkId(target)=="478222"?"480948":"478222";
                target=all.Find(p=>MarkId(p)==replacement && AtThisCamp(p,data.CaravanTroupeLocation,data.blackThreadWorld,festival));
            }
            else target=null;
            if(profile!=null){profile.goal=target==null?null:target.id;dirty=true;}
        }
        return true;
    }
    static int Rescued(PlayerData d){
        return d.SavedFleasCount+(d.CaravanLechSaved?1:0)+(d.MetTroupeHunterWild?1:0)+(d.tamedGiantFlea?1:0);
    }
    static string SpoolGuide(PlayerData data){
        int step=(int)data.CaravanTroupeLocation;
        string camp=step>=0&&step<4?campTitle[step]:"未知";
        if(data.MetCaravanTroupeLeaderJudge)
            return "已在末代裁决者战场领到穆什卡的灵丝轴碎片。\n旅团现驻"+camp+"。巨扉圣门顶部还有另一枚碎片。";
        if(step==2)return "旅团已在巨扉圣门外。到原裁决者战场中部，找长椅右侧的穆什卡，听完首次对话即可领奖。\n这里没有地面拾取物。";
        if(step==3)return "旅团已到蚤托邦，但没查到战场领奖记录。请核对碎片总数，旧营地已撤走。";
        int n=Rescued(data);
        string next=step==0?"先在髓骨洞窟帮穆什卡完成「迷途跳蚤」，让旅团迁往灰沼。":
            n<12?"还需找回 "+(12-n)+" 只跳蚤。":
            !data.defeatedLastJudge?"去风蚀长阶击败末代裁决者。":
            !data.SeenLastJudgeGateOpen?"到巨扉圣门前确认大门已开启。":"回灰沼与穆什卡交谈，推进搬迁。";
        return next+"\n条件　已救 "+n+" 只，至少需要 12 只。击败末代裁决者并开启巨扉圣门。\n第二幕可领取。旅团迁到原战场后，与穆什卡对话拿碎片。";
    }
    string CampPhoto(Pin p){
        if(p==troupeReward && spoolStage<2)return campLeader[spoolStage];
        if(p==brew)return brewStop==0?"478023":brewStop==1?"483729":brewStop==2?"481066":null;
        if(p==crowLetter && p.room.s!="Belltown")return null;
        if(p==movingRoller && p.room.s!="Bone_06")return null;
        return MarkId(p);
    }
}
}

