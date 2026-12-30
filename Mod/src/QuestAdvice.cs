using System;
using System.Collections.Generic;
namespace Loom {
public sealed partial class Atlas {
    // Gating by full quest identifier also covers quests with several localized titles in common.
    static bool NeedsAdvice(string id){
        switch(id){
            case "Bay Crest":
            case "Bay Crest Pt3":
            case "Citadel Ascent":
            case "Black Thread Pt0":
            case "Building Materials":
            case "Building Materials (Bridge)":
            case "Building Materials (Statue)":
            case "Pilgrim Rags":
            case "Rock Rollers":
            case "Brolly Get":
            case "Shiny Bell Goomba":
            case "Flea Games":
            case "Journal":
            case "Belltown House Start":
            case "Belltown House Mid":
            case "A Pinsmiths Tools":
            case "Crow Feathers":
            case "Extractor Blue Worms":
            case "Roach Killing":
            case "Songclave Donation 1":
            case "Songclave Donation 2":
            case "Fine Pins":
            case "Song Pilgrim Cloaks":
            case "Huntress Quest":
            case "Huntress Quest Runt":
            case "Bay Donation 1":
            case "Bay Donation 2":
            case "Obtain Lightning Shield":
            case "Bay Linecaster":
            case "Bay Final Treasure Final":
                return true;
            default:return false;
        }
    }
    static string FieldNotes(string id){
        switch(id){
            case "Citadel Seeker":return "沿朝圣路线前往风蚀长阶的巨扉圣门。大门还没开启时，先查五口古钟的进度。";
            case "The Threadspun Town":return "到钟心镇的钟楼解除丝缚，解决黑寡妇。";
            case "Grand Gate Bellshrines":return "依次敲响尚未激活的古钟。五口都响了就返回巨扉圣门。";
            case "Bay Crest":return "在纺络湾调查劫掠者，追回被抢走的遗骸。等任务明确要求解谜后再找悬铃。";
            case "Bay Crest Pt2":return "按任务给出的顺序和次数敲响四处悬铃，寻找蓝血帮的老巢。每次敲响后等铃声结束。";
            case "Bay Crest Pt3":return "进入劫掠者堡垒，继续搜寻被抢走的遗骸。望远镜只能提供线索。";
            case "Citadel Investigate":return "从巨扉圣门继续调查圣堡入口。穿过后以新出现的主线目标为准。";
            case "Citadel Ascent":return "继续探索圣堡，留意与王冕和三重旋律有关的线索。确定要寻找的旋律后再按分支定位。";
            case "Citadel Ascent Melodies":return "到高庭找指挥家，在机枢核心解四柱谜题。低语书库先拿圣歌音筒，再交给管理员播放。三段齐备后去升降机合奏。";
            case "Citadel Ascent Lift":return "到升降机处演奏已学会的三重旋律。";
            case "Citadel Ascent Silk Defeat":return "登上摇篮，前往主线决战地点。";
            case "Silk Defeat Snare":return "准备好魂丝陷阱后前往摇篮，在剧情允许时使用。";
            case "Black Thread Pt0":return "先完成醒来后的剧情，再查看新的主线目标。无需折返坠落前的地点。";
            case "Black Thread Pt1 Shamans":return "前往骸底镇旁的颓败教堂，与看守者及其家族对话。";
            case "Bellbeast Rescue":return "到遇袭的钟道站，从地面入口下去救钟道兽。图中标出战场，入口随剧情变化。";
            case "Black Thread Pt2 Abyss":return "在深坞找到潜钟，利用它下潜，进入深渊调查黑灾的源头。";
            case "Diving Bell Pt1 Inspect":return "到深坞的潜钟旁检查装置，确认下一步。";
            case "Diving Bell Pt2 Ballow":return "先到工坊找巴洛。若他已经动身，就回潜钟旁与他会合。";
            case "Diving Bell Pt3 Descend":return "回到修好的潜钟，准备完毕后下潜。";
            case "Black Thread Pt3 Escape":return "向上寻找离开深渊的通道。地图只能标出口，房间里仍需自行攀爬。";
            case "Black Thread Pt4 Return":return "回颓败教堂向蜗牛萨满报告深渊的发现。";
            case "Black Thread Pt5 Heart":return "从剩余来源中取得所需的古之心。数量足够后返回蜗牛萨满处。";
            case "Black Thread Pt6 Flower":return "带上永绽花，再按剧情指引前往深渊。已经拿到花时无需返回领取处。";
            case "Building Materials":return "攒够 200 枚碎片后，回骸底镇祈愿墙捐献。";
            case "Building Materials (Bridge)":return "攒够 300 枚碎片后，回骸底镇祈愿墙修桥。";
            case "Building Materials (Statue)":return "攒够 440 枚碎片后，回骸底镇祈愿墙修建丰碑。";
            case "Pilgrim Rags":return "优先找穿披肩的咒蚀朝圣者。击败后靠近尸体拾取披肩，没捡到的不会计数。收齐后回骸底镇祈愿墙。";
            case "Mossberry Collection Pre":return "先到苔栖乡见委托人，确认需要的苔莓。";
            case "Mossberry Collection 1":return "取得 3 枚苔莓。部分苔莓由飞虫携带，不必找齐所有来源。";
            case "Save the Fleas Pre":return "到跳蚤旅团当前的营地找团长穆什卡，确认需要救出的数量。";
            case "Save the Fleas":return "救出所需数量的迷途跳蚤即可，不必清空全图。达标后去找旅团团长。";
            case "Rock Rollers":return "在髓骨洞窟沿石屑和带香味的粪便找燧甲虫。其中一只会随活板门开启转移，两处共一份。打倒后捡起燧晶，收齐 3 份回骸底镇。";
            case "Skull King":return "前往颅骨暴君所在的战场，战后拾取王冠碎片。";
            case "Brolly Get":return "在远野和绒棘虫拉开一点距离。等它发射棘刺，挥针击落飞刺，再拾取掉落的棘刺芯。留着虫子可继续收集。";
            case "Journal":return "击败 100 种不同的敌人，每种一次即可。优先找猎人日志里尚未登记的普通敌人。无需挑战沙克拉，也不用补满研究笔记。";
            case "Belltown House Start":return "备好 250 串念珠，回钟心镇祈愿墙捐献。";
            case "Belltown House Mid":return "备好 400 串念珠，回钟心镇祈愿墙捐献。";
            case "A Pinsmiths Tools":return "取得 1 份苍白油后回钟心镇找制针师。可以先检查已解锁的商铺与尚未领取的祈愿奖励。";
            case "Shiny Bell Goomba":return "银光铃铛会随机出现。沿钟心镇上、下方的钟脉绕行，优先查看钟道站下方。没有磁石骰也能收集。";
            case "Save Courier Short":return "前往壳木林下层寻找蒂普，清除威胁后与他交谈。";
            case "Save Courier Tall":return "到灰沼下层寻找皮尔，救出后与他交谈。";
            case "Courier Delivery Bonebottom":return "从钟心镇取货，把补给交给骸底镇的维修师弗利克。";
            case "Courier Delivery Pilgrims Rest":return "带着补给前往朝圣者憩所，交给莫特。";
            case "Courier Delivery Songclave":return "把补给运至圣歌盟地，交给看守者。";
            case "Courier Delivery Fleatopia":return "蚤托邦必须已有旅团驻扎。取货后到营地找穆什卡。";
            case "Courier Delivery Bay":return "带着补给到纺络湾找布拉克，途中注意剩余货量。";
            case "Courier Delivery Mask Maker":return "护送液状漆到雪灵山的面具制作师处。";
            case "Courier Delivery Dustpens Slave":return "将女王之卵送到罪途，交给斯堤克斯。途中避免货物受损。";
            case "Courier Delivery Fixer":return "把补给交给幸存者营地的弗利克。";
            case "Courier Bay Access Pre":return "到钟心镇与送货员交谈，查看前往海湾的委托。";
            case "Courier Bay Access":return "从蚤托邦附近寻找通往失落之海的路，重新打通海湾通道。";
            case "Courier Bay Access Pt2":return "回钟心镇向送货员报告调查结果。";
            case "Crow Feathers Pre":return "前往灰沼的中途酒馆，与克雷吉交谈。开始收集破毛皮后再去猎杀鸦虫。";
            case "Crow Feathers":return "在灰沼猎杀鸦虫，拾取 25 份破毛皮。优先清理中途酒馆附近的鸦虫，收齐后回去找克雷吉。";
            case "Beastfly Hunt":return "击败残暴的兽蝇后，记得拾取遗骸。";
            case "Shell Flowers":return "逐一采集 6 个花芯。交付后背包数量会减少，已采过的地点仍保留完成记录。";
            case "Wood Witch Curse":return "取得畸芽后将它缚于体内，再按委托要求与女巫交谈。";
            case "Doctor Curse Cure":return "去罪途找克鲁尔与班金取得钢棘，再回钟心镇找雅纳碧移除寄生物。";
            case "Extractor Blue":return "在沙噬虫道下层找生质花苞，用储液针管蓄满力后刺入花苞抽取。";
            case "Extractor Blue Worms":return "在沙噬虫道找受生质液感染的活物。用储液针管蓄满力后刺中活体抽血。普通击杀和采集花苞都不算。";
            case "Roach Killing":return "在罪途猎杀淤秽蟑螂，检查尸体取出内脏。盛宴的三种内脏不能代替蟑螂内脏。收齐后找克鲁尔与班金。";
            case "Songclave Donation 1":return "备好 300 串念珠，回圣歌盟地祈愿墙捐献。";
            case "Songclave Donation 2":return "备好 500 串念珠，回圣歌盟地祈愿墙捐献。";
            case "Fine Pins":return "在圣堡找手持刺针的圣咏虫，击败后拾取精制刺针。看武器辨认猎物，不要求你使用长针。收齐回圣歌盟地祈愿墙。";
            case "Save City Merchant":return "在圣咏殿寻找受困的朱比拉娜，救出后与她交谈。";
            case "Save City Merchant Bridge":return "前往忆廊的室外桥段营救朱比拉娜。普通商铺和她此前停留的地点不推进这一步。";
            case "Song Pilgrim Cloaks":return "在圣堡挑穿披风的圣咏虫，击败后拾取圣咏披风。朝圣者披肩无法代替。收齐后回圣歌盟地祈愿墙。";
            case "Broodmother Hunt":return "前往罪石牢狱的育母战场，击败后拾取遗骸。";
            case "Great Gourmand":return "按清单补齐五种食材。已经给过的食材不用再找，有些需要购买或由送货员运送。";
            case "Save Sherma":return "进入白愈厅寻找并营救谢尔玛。";
            case "Song Knight":return "从圣歌盟地附近循标记前进，前往高庭的决斗场。此前的休息处不会触发最终会面。";
            case "Huntress Quest":case "Huntress Quest Runt":return "找容易刷新的低血量生物，避开机械敌人。用对应伤害完成最后一击，再拾取内脏。";
            case "Bay Donation 1":return "备好 360 串念珠，回纺络湾祈愿墙捐献。";
            case "Bay Donation 2":return "凑足 580 串念珠后，再回纺络湾找捐献人。";
            case "Bay Gull Eggs":return "收齐 6 枚格罗尔蛋。有的蛋在同一个房间内相邻放置，注意分别拾取。";
            case "Retrieve Fishing Hooks":return "按拾取记录找回 4 个斯奎布拟饵，收齐后回纺络湾祈愿墙。";
            case "Obtain Lightning Shield":return "前往纺络湾找船虫，请它载你去加莫加附近的木筏，救援失踪的捕捞者。";
            case "Bay Linecaster":return "用投线器捕获不同种类的水生虫。鱼篓中和已登记的种类都算，同一种只计一次。换水域或换饵寻找新种类。";
            case "Giant Gull Hunt Pre":return "到咸壳酒馆找格莉交谈，了解巨兽的下落。";
            case "Giant Gull Hunt":return "击败贪食者阿伯沙姆，记得拾取遗骸再返回酒馆。";
            case "Bay Final Treasure Pre":return "到劫掠者堡垒上方找米戈交谈，确认宝物的下落。";
            case "Bay Final Treasure":return "前往地下海的溺亡海渊找到失踪的磁石，再回劫掠者堡垒上方找米戈。";
            case "Bay Final Treasure 2":return "到海湾要塞找米戈，继续当前对话。";
            case "Bay Final Treasure Final":return "前往孵育崖，赶在蓝血帮之前夺取岛上的宝物。此时无需返回米戈身边。";
            case "Shakra Final Quest":return "在腐汁泽寻找沙克拉和她的导师，按她的请求演奏丝弦琴。出售地图的位置不推进此任务。";
            case "Soul Snare Pre":return "到圣歌盟地寻找看守者，确认制作陷阱的要求。";
            case "Soul Snare":return "按清单寻找三份灵魂和陷阱设置器。四项齐备后回圣歌盟地找看守者。";
            case "Destroy Thread Cores":return "寻找还未摧毁的黑线核心。达到委托要求后回钟心镇祈愿墙。";
            case "Sprintmaster Pre":return "到远野边际的竞速洞穴与飞毛腿斯威夫特会面。";
            case "Pinstress Battle Pre":return "先到针姬住处确认挑战，再按下一阶段前往决斗地点。";
            case "Pinstress Battle":return "前往雪灵山指定的挑战地点与针姬对决。";
            case "Sprintmaster Race":return "在竞速洞穴参加比赛，按任务要求取得三场胜利。";
            case "Garmond Black Threaded":return "在风蚀长阶的钟道附近寻找心急如焚的虫子，沿线索继续调查加蒙德的去向。";
            case "Tormented Trobbio":return "回到低语书库旁的圣堡剧台，完成特罗比奥的挑战。";
            case "Ant Trapper":return "到深坞与远野之间的钟殿附近，追查偷走吉莉纪念品的窃贼。拿到草娃娃后回钟心镇。";
            case "Flea Games Pre":return "旅团迁到蚤托邦后，与团长穆什卡交谈，确认庆典是否已开始。";
            case "Flea Games":return "在蚤托邦参加清单中尚未夺冠的项目。三场需分别拿到最高分，重复赢同一场不会补齐其他项目。全部达标后找穆什卡。";
            case "Steel Sentinel":return "查看本存档记录的安息处。位置会随存档变化，已经调查过的地点会从目标中移除。";
            case "Steel Sentinel Pt2":return "返回风蚀长阶，向钢之先知梓报告苏拉逃脱的消息。无需返回苏拉的藏身处。";
            case "Mr Mushroom":return "按相遇顺序寻找蘑菇先生。一次只显示下一处，完成当前对话后再查看进度。";
            default:return "";
        }
    }
    static void ReadOnlyWish(Wish row,string reason){
        row.textOnly=true;row.role=null;row.kind=reason;
        row.point=row.planned=null;row.plannedAt=-1;
        row.available.Clear();row.choices=null;row.keepRoute=false;row.pickup=false;
        if(row.ready && !string.IsNullOrEmpty(row.description))row.advice=row.description;
        if(string.IsNullOrEmpty(row.advice))
            row.advice=string.IsNullOrEmpty(row.description)?"请查看游戏任务日志中的最新提示。":row.description;
    }
    readonly HashSet<string> proseStages=new HashSet<string>(),nextProse=new HashSet<string>();
    // Never turn manual categories such as the journal, NPCs, or shops into quest targets.
    bool ReadProseStages(){
        nextProse.Clear();
        if(pd.QuestCompletionData!=null)try{
            foreach(var q in QuestManager.GetActiveQuests()){
                if(!q || !NeedsAdvice(q.name) || !q.IsAccepted || q.IsCompleted || q.IsHidden)continue;
                try{if(q.GetIsReadyToTurnIn(false))continue;}catch{}
                nextProse.Add(q.name);
            }
        }catch{return false;}
        if(proseStages.SetEquals(nextProse))return false;
        proseStages.Clear();proseStages.UnionWith(nextProse);return true;
    }
    bool ProsePin(Pin p){
        if(proseStages.Count==0 || !(p.kind=="quest" || p.cat=="主线任务" || p.cat=="任务" || p.cat=="任务道具" || p.routeOnly))return false;
        return proseStages.Contains(p.stage) || proseStages.Contains(p.altStage) || (p.kind=="quest" && proseStages.Contains(p.key));
    }
}
}
