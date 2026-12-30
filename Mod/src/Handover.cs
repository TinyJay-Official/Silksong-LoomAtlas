using System;
namespace Loom {
public sealed partial class Atlas {
    // A quest can accept turn-in events without belonging to any wall.
    // Only select its owning board, or an independent recipient in the same quest phase.
    static string OwnerRoom(string id){
        switch(id){
        case "Skull King":return "Bonetown";
        case "Save the Fleas Pre":return "Bonetown";
        case "Building Materials (Statue)":return "Bonetown";
        case "Building Materials":return "Bonetown";
        case "Mossberry Collection Pre":return "Bonetown";
        case "Rock Rollers":return "Bonetown";
        case "Pilgrim Rags":return "Bonetown";
        case "Building Materials (Bridge)":return "Bonetown";
        case "Shakra Final Quest":return "Belltown";
        case "Destroy Thread Cores":return "Belltown";
        case "Soul Snare Pre":return "Belltown";
        case "Beastfly Hunt":return "Belltown";
        case "Flea Games Pre":return "Belltown";
        case "Sprintmaster Pre":return "Belltown";
        case "Courier Bay Access Pre":return "Belltown";
        case "Belltown House Mid":return "Belltown";
        case "Crow Feathers Pre":return "Belltown";
        case "Save Courier Short":return "Belltown";
        case "Save Courier Tall":return "Belltown";
        case "Shiny Bell Goomba":return "Belltown";
        case "Ant Trapper":return "Belltown";
        case "Belltown House Start":return "Belltown";
        case "Pinstress Battle Pre":return "Belltown";
        case "Garmond Black Threaded":return "Belltown";
        case "Save City Merchant":return "Song_Enclave";
        case "Save Sherma":return "Song_Enclave";
        case "Save City Merchant Bridge":return "Song_Enclave";
        case "Songclave Donation 2":return "Song_Enclave";
        case "Songclave Donation 1":return "Song_Enclave";
        case "Tormented Trobbio":return "Song_Enclave";
        case "Song Knight":return "Song_Enclave";
        case "Fine Pins":return "Song_Enclave";
        case "Broodmother Hunt":return "Song_Enclave";
        case "Song Pilgrim Cloaks":return "Song_Enclave";
        case "Giant Gull Hunt Pre":return "Bay_01";
        case "Bay Gull Eggs":return "Bay_01";
        case "Bay Donation 1":return "Bay_01";
        case "Retrieve Fishing Hooks":return "Bay_01";
        case "Bay Final Treasure Pre":return "Bay_01";
        default:return null;
        }
    }
    static string RecipientRoom(string id){
        switch(id){
        case "Extractor Blue":case "Extractor Blue Worms":return "Crawl_08";
        case "Bay Final Treasure":return "Bay_Fort_12";
        case "Journal":return "Halfway_01";
        case "Great Gourmand":return "Song_09b";
        case "Bay Linecaster":return "Bay_Mansion_Interior";
        case "A Pinsmiths Tools":return "Belltown_Room_pinsmith";
        case "Save the Fleas":return "Bone_10";
        case "Shell Flowers":return "Room_Witch";
        case "Huntress Quest":return "Room_Huntress";
        case "Huntress Quest Runt":return "Room_Huntress";
        case "Mossberry Collection 1":return "Mosstown_02c";
        case "Roach Killing":return "Dust_Shack";
        case "Doctor Curse Cure":return "Belltown_Room_doctor";
        case "Giant Gull Hunt":return "Bay_Island_Tavern_Interior";
        case "Crow Feathers":return "Halfway_01";
        case "Bay Donation 2":return "Bay_01";
        case "Brolly Get":return "Bone_East_Umbrella";
        case "Steel Sentinel":return "Coral_37";
        case "Sprintmaster Race":return "Sprintmaster_Cave";
        default:return null;
        }
    }
    // Prefer a known destination over the map sheet that contains the room.
    static string Venue(Pin p){
        switch(p.room.s){
        case "Song_Enclave":return "圣歌盟地";
        case "Mosstown_02c":return "苔栖乡";
        case "Halfway_01":return "中途酒馆";
        case "Aspid_01":if(p.key=="Save Courier Short" || p.n=="Courier Short")return "壳木林下层";break;
        }
        return p.area.label;
    }
    static string NamedWall(string text){
        if(string.IsNullOrEmpty(text))return null;
        string[] towns={"骸底镇","钟心镇","圣歌盟地","纺络湾"};
        string[] rooms={"Bonetown","Belltown","Song_Enclave","Bay_01"};
        for(int i=0;i<towns.Length;i++){
            string town=towns[i];
            if(text.Contains(town+"的祈愿墙") || text.Contains(town+"祈愿墙"))return rooms[i];
        }
        return null;
    }
    bool Handover(Wish row){
        if(!row.ready || QuestPlaces.Delivery(row.id) || (!row.board && row.stepsTotal==0))return false;
        string wall=NamedWall(row.description)??OwnerRoom(row.id);
        if(wall!=null){
            Pin board=boards.Find(p=>p.room.s==wall && Permitted(p));
            if(board==null)board=boards.Find(p=>p.room.s==wall && !p.related);
            if(board!=null){OptionsFor(row,new System.Collections.Generic.List<Pin>{board},false,false,"祈愿墙");return true;}
            // Native map without a wall icon may still contain the quest object at the wall.
            DestinationSet marker;
            if(stageTargets.TryGetValue("Wall:"+row.id,out marker) && marker.pins[0].room.s==wall){
                OptionsFor(row,marker.pins,false,false,"祈愿墙");return true;
            }
            row.kind="祈愿墙位置待确认";return true;
        }
        DestinationSet recipient;
        if(row.id=="Crow Feathers" && stageTargets.TryGetValue("Kreg",out recipient)){
            OptionsFor(row,recipient.pins,false,false,"克雷吉");return true;
        }
        if(stageTargets.TryGetValue("Return:"+row.id,out recipient)){
            OptionsFor(row,recipient.pins,false,false,RecipientName(row.id));return true;
        }
        if(!row.board)return false;
        row.kind="交付地点待确认";return true;
    }
}
}
