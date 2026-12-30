using System;
namespace Loom {
internal static class QuestPlaces {
    // A game quest can be referenced by the board, the giver, and the objective.
    // Only use vetted pairs of native quest and room keys. Never synthesize coordinates.
    internal static string Role(string id,string room){
        switch(id){
        case "Save Courier Short":return room=="Aspid_01"?"寻找蒂普":null;
        case "Save Courier Tall":return room=="Dust_04"?"寻找皮尔":null;
        case "Save Sherma":return room=="Ward_09"?"营救谢尔玛":null;
        case "Save City Merchant":return room=="Song_07"?"商人线索":null;
        case "Save City Merchant Bridge":return room=="Arborium_11"?"商人线索":null;

        case "Pinstress Battle":return room=="Peak_07"?"挑战地点":null;
        case "Tormented Trobbio":return room=="Library_13b"?"任务线索":null;
        case "Diving Bell Pt1 Inspect":return room=="Dock_12"?"潜水钟线索":null;
        case "Save the Fleas Pre":return room=="Bone_10"?"旅团团长":null;
        case "Mossberry Collection Pre":return room=="Mosstown_02c"?"委托人":null;
        case "Courier Delivery Bonebottom":return room=="Bonetown"?"送达地点":null;
        case "Courier Delivery Dustpens Slave":return room=="Dust_11"?"送达地点":null;
        case "Courier Delivery Songclave":return room=="Song_Enclave"?"送达地点":null;
        case "Courier Delivery Bay":return room=="Bay_01"?"送达地点":null;
        default:return null;
        }
    }
    // For deliveries without a second quest object, use the named recipient in
    // the correct room. A character's other story locations must not match.
    internal static string Recipient(string room,string actor,string title){
        if((room=="Bone_East_10_Room" || room=="Bone_East_10") && (actor=="Pilgrims Rest Shop" || title=="莫特"))return "Courier Delivery Pilgrims Rest";
        if(room=="Aqueduct_05" && title!=null && title.Contains("穆什卡"))return "Courier Delivery Fleatopia";
        // Peak_05d is the map tile. The recipient lives in the interior scene.
        if(room=="Peak_Mask_Maker" && (actor=="Peak Mask Maker" || title=="面具制作师"))return "Courier Delivery Mask Maker";
        if(room=="Bone_10" && title!=null && title.Contains("弗利克"))return "Courier Delivery Fixer";
        return null;
    }
    internal static bool Delivery(string id){return id!=null && id.StartsWith("Courier Delivery ",StringComparison.Ordinal);}
    internal static string Fallback(string id){
        return Delivery(id)?"发货处":"任务关联地点";
    }
    internal static string Note(string role){
        if(role=="海盗谜题线索")return "调查海盗谜题可推进下一阶段。此处只标谜题，不代表遗骸的位置。";
        if(role=="谜题线索")return "请核对岛上的谜题提示。";
        if(role=="第三幕剧情起点")return "此处仅标剧情起点。下一阶段在圣歌盟地醒来时触发，无需折返。";
        if(role=="发货处")return "仅确认发货处，收件位置请看任务说明。";
        if(role=="任务关联地点")return "此处可能是委托人或起点，请核对任务说明。";
        if(role=="收件人线索")return "按收件人定位，角色可能随剧情移动。";
        if(role=="送达地点")return "出发前请确认已携带货物。";
        if(role!=null && role.EndsWith("线索",StringComparison.Ordinal))return "人物位置可能随剧情变化。";
        return "";
    }
    internal static string Missing(int visible,int spent,bool limited,bool hunt,bool pickup){
        if(visible>0 && spent==visible)return hunt?"可见猎物暂不可用":pickup?"可见来源均已记录":"暂无可选目标";
        if(limited && visible==0)return "探索范围内暂无目标";
        return pickup?"暂无可见收集点":hunt?"暂无可用猎物":"暂无可见点位";
    }
}
}
