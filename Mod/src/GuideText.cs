using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Newtonsoft.Json;
using Key=InControl.InputControlType;
namespace Loom {
public sealed partial class Atlas {
    Dictionary<string,string> guideNotes=new Dictionary<string,string>();
    readonly List<string> readLines=new List<string>();
    int notePage,perPage=7;
    Pin reading;
    string currentText;
    int pageCount{get{return Math.Max(1,(readLines.Count+perPage-1)/perPage);}}
    float proseTop{get{return HasGallery?331:136;}}
    float cardHeight{get{
        if(HasGallery && readLines.Count>0)return H-192;
        float lines=Math.Min(perPage,readLines.Count);
        return Math.Min(H-192,proseTop+162+(lines>0?38+24*lines:4));
    }}
    Rect textZone{get{var b=panel;return new Rect(b.x+18,b.y+proseTop,b.width-36,b.height-proseTop-162);}}
    sealed class LocalBook {
        public Dictionary<string,string> notes;
        public Dictionary<string,LinkFix> fixes;
    }
    sealed class LinkFix {
        public string previous,need,flag;
        public bool act3,titleOnly;
    }
    Dictionary<string,LinkFix> localLinks;
    void InitGuideFiles(){
        try{
            string path=Path.Combine(folder,"local-guide.gz");
            if(!File.Exists(path))return;
            using(var f=File.OpenRead(path))
            using(var z=new System.IO.Compression.GZipStream(f,System.IO.Compression.CompressionMode.Decompress))
            using(var sr=new StreamReader(z)){
                var book=JsonConvert.DeserializeObject<LocalBook>(sr.ReadToEnd());
                if(book.notes!=null)guideNotes=book.notes;
                localLinks=book.fixes;
            }
            Logger.LogInfo("已载入攻略 "+guideNotes.Count+" 条");
        }catch(Exception ex){Logger.LogWarning("无法打开本机补充攻略 "+ex.GetType().Name);}
    }
    void CheckGuideLink(Placement m){
        LinkFix fix;
        if(localLinks==null || m.links==null || m.links.Length!=1 || string.IsNullOrEmpty(m.id) ||
            !localLinks.TryGetValue(m.id,out fix) || m.links[0]!=fix.previous)return;
        if(fix.titleOnly){m.preferTitle=true;return;}
        m.links=null;m.need=fix.need;m.flag=fix.flag;m.act3=fix.act3;
    }
// The collection is accessed only when a player asks to see this specific entry.
    // Do not use item.Get(), HasSeen or the achievement manager here.
    string matterReport;
    string ReadExhibits(){
        if(pd==null || pd.MateriumCollected==null)return null;
        try{
            var manager=MateriumItemManager.Instance;
            if(manager==null || manager.MasterList==null || manager.MasterList.Count==0)return null;
            var rows=new List<string>();
            var missing=new List<string>();
            var extra=new List<string>();
            var uninspected=new HashSet<string>();
            int total=0,done=0,extras=0,seen=0;
            string[] groups={"常用材料与货币","可现场调查","野外与狩猎","炼金与治病","送货与珍馐","育巢盛宴","海湾工具","魂丝陷阱","古之心","仅普通模式计入","额外陈列"};
            var names=new List<string>[groups.Length+1];
            foreach(var item in manager.MasterList){
                if(item==null)return null;
                int index;
                switch(item.name){
                    case "Silk": case "Shell Shard": case "Rosary Small": case "Rosary Mid": case "Rosary Big": case "Rosary Pearl": case "Tool Metal": case "Common Spine": case "Pale Oil":index=0;break;
                    case "Smeltstone": case "Magnetite": case "Voltstone":index=1;break;
                    case "Mossberry": case "Beastfly Remains": case "Silver Bellclapper": case "Crow Feathers": case "Shell Flower": case "Song Pilgrim Cloak": case "Broodmother Remains": case "Bay Gull Egg": case "Groll Plume":index=2;break;
                    case "Lifeblood": case "Plasmium Blood": case "Extractor Machine Pins":index=3;break;
                    case "Courier Supplies Generic": case "Courier Supplies Mask Maker": case "Courier Supplies Gourmand": case "Vintage Nectar": case "Pickled Roach Egg": case "Crustnut": case "Mossberry Stew":index=4;break;
                    case "Enemy Morsel Seared": case "Enemy Morsel Shredded": case "Enemy Morsel Speared":index=5;break;
                    case "Salt":index=6;break;
                    case "Snare Soul Bell Hermit": case "Snare Soul Churchkeeper": case "Snare Soul Swamp Bug":index=7;break;
                    case "Flower Heart": case "Hunter Heart": case "Coral Heart": case "Clover Heart":index=8;break;
                    case "Courier Supplies Slave":index=9;break;
                    case "Pilgrim Rag": case "Rock Roller Item": case "Skull King Fragment": case "Roach Corpse Item":index=10;break;
                    default:index=groups.Length;break;
                }
                bool required=item.IsRequiredForCompletion;
                bool have=item.IsCollected;
                if(required){total++;if(have)done++;}
                else{extras++;if(have)seen++;}
                if(have)continue;
                string label=item.GetCollectionName();
                if(string.IsNullOrEmpty(label)||label.StartsWith("#")||label.Contains("UNKNOWN"))return null;
                label=System.Text.RegularExpressions.Regex.Replace(label,"<[^>]+>","").Trim();
                if(label.Length==0 || label.Length>80)return null;
                label=label.Replace('\n',' ').Replace('\r',' ');
                if(!required){extra.Add(label);continue;}
                uninspected.Add(item.name);
                if(names[index]==null)names[index]=new List<string>();
                names[index].Add(label);
            }
            if(total==0)return null;
            if(!pd.ConstructedMaterium)rows.Add("在忆廊拾取物质库。给钟居添置书桌后，回家组装。");
            rows.Add("成就材料  "+done+" / "+total+"    "+((int)pd.permadeathMode==1?"钢铁之魂":"普通模式"));
            for(int i=0;i<names.Length;i++)if(names[i]!=null)
                missing.Add((i==groups.Length?"其他":groups[i])+"  ·  "+string.Join("、",names[i].ToArray()));
            if(missing.Count>0)rows.AddRange(missing);
            else rows.Add(pd.ConstructedMaterium?"当前模式所需材料已全部登记。":"材料已齐，组装后才会检查成就。");
            if(uninspected.Contains("Smeltstone"))rows.Add("燧石  ·  深坞左下层，调查装着燧石的桶。");
            if(uninspected.Contains("Magnetite"))rows.Add("磁悬岩  ·  在雪灵山调查露出地面的矿石。");
            if(uninspected.Contains("Voltstone"))rows.Add("电核石  ·  击败伏特维姆后，走到巢穴最右端调查。");
            if(extras>0)rows.Add("额外陈列  "+seen+" / "+extras+"    不计入这项成就");
            if(extra.Count!=0)rows.Add("未登记  ·  "+string.Join("、",extra.ToArray()));
            rows.Add("物质库成就只统计材料。音筒和遗物另计。");
            return string.Join("\n",rows.ToArray());
        }catch(Exception){return null;}
    }

    string OriginalNote(Pin p){
        if(matterReport!=null && p!=null && p==detail && MarkId(p)=="479119")return matterReport;
        if(p!=null && p==troupeReward && pd!=null)return SpoolGuide(pd);
        if(p!=null && p==fortLocket)return fortDeparted?"舰队已出发。去堡垒西侧水面找漂浮的忆境纪念盒。若在潜艇里拿过，这里不会再刷新。":"在堡垒下层找到潜艇入口，进去向左找忆境纪念盒。舰队出发后会换位置，两处只算一份。";
        if(p!=null && p==brew && pd!=null){
            if(pd.CaravanTroupeLocation==GlobalEnums.CaravanTroupeLocations.Bone)return "先推进「迷途跳蚤」，等旅团搬到灰沼再找格里什琴。图上标出迁营后的位置。";
            if(brewStop==3)return "庆典期间标出秘酿补充处。若还没领过工具，先找格里什琴交谈。";
            return "去"+campTitle[brewStop+1]+"营地找格里什琴。秘酿能短时间加快移动和出针速度。";
        }
        if(p!=null && p==crowLetter && pd!=null)return "按传唤令出现时的房间记录定位。到该房间的长椅旁找信件，标记为大致位置。";
        if(p!=null && p==movingRoller && p.room.s=="Bone_04")return "接「爆燃燧甲虫」后到房间右侧找燧甲虫。打开活板门后，它会转到下一个房间。两处算同一份，击败后记得拾取燧晶。";
        if(p!=null && IsBellSource(p) && (p.mark==null || !guideNotes.ContainsKey(p.mark.id)))return "接单后随机出现。收集 8 枚即可交付，地图只勾选实际观察到的拾取点。";
        if(p!=null && Array.IndexOf(campLeader,MarkId(p))>=0 && pd!=null){
            string note=SpoolGuide(pd);
            if(pd.CaravanTroupeLocation==GlobalEnums.CaravanTroupeLocations.Aqueduct)
                return (Festival(pd)?"跳蚤节期间请看赛场主持人位置。":"穆什卡现驻蚤托邦。首次交谈可领工具袋升级。")+"\n"+note;
            return note;
        }
        string text;
        if(p.mark==null || !guideNotes.TryGetValue(p.mark.id,out text) || String.IsNullOrEmpty(text))return null;
        return p.mark.cat=="成就"?CollectionHint(pd,p.mark.id,text):text;
    }
    string What(Pin p){
        string extra=OriginalNote(p);
        if(!string.IsNullOrWhiteSpace(extra))return extra;
        if(p.kind=="reward" && !string.IsNullOrEmpty(Local(p.sourceLoc)))return "完成「"+Local(p.sourceLoc)+"」后领取。";
        if(p.price>0)return "商店售价 "+p.price+" 念珠。";
        if(p.kind=="quest" && !string.IsNullOrEmpty(RewardLabel(p)))return "委托奖励　"+RewardLabel(p);
        if(!(p==detail?HasGallery:PreviewHasGallery(p)))return "";
        if(p.cat=="花苞")return "接取「花芯仪式」后，采集紫色花苞中的花芯片。";
        if(p.key=="Psalm Cylinder Bay Kelp Caves")return "从平台下钩，打捞水中的诗篇圆筒。";
        if(p.kind=="doorMemory")return "用丝弦琴检查绿王子的记忆入口。";
        if(p.kind=="run")return "从这里开始，收集整组记忆球。";
        if(p.kind=="fish" && !String.IsNullOrEmpty(p.title) && p.title!=p.text)return p.title;
        if(!string.IsNullOrEmpty(p.detail) && p.detail!=p.text && !p.Service && p.kind!="geo" && p.cat!="易碎墙壁")return p.detail;
        return "";
    }
    static string Brief(string s){
        s=(s??"").Replace("\r","").Replace("\n","  ");
        return s.Length<=59?s:s.Substring(0,58)+"…";
    }
    void Typeset(Pin p,string text,float width){
        int size=Math.Max(4,Mathf.FloorToInt((H-192-proseTop-162-28)/24f));
        if(reading==p && text==currentText && perPage==size)return;
        reading=p;currentText=text;perPage=size;notePage=0;readLines.Clear();
        if(string.IsNullOrWhiteSpace(text))return;
        var style=new GUIStyle(GUI.skin.label){font=font,fontSize=17,richText=false,padding=new RectOffset()};
        foreach(string raw in text.Replace("\r","").Split('\n')){
            var remaining=raw.Trim();
            while(remaining.Length>0){
                int low=1,high=Math.Min(remaining.Length,80);
                while(low<high){
                    int m=(low+high+1)/2;
                    if(style.CalcSize(new GUIContent(remaining.Substring(0,m))).x<=width-10)low=m;
                    else high=m-1;
                }
                if(low>2 && low<remaining.Length && "。，！？、：）」".Contains(remaining[low].ToString()))low--;
                readLines.Add(remaining.Substring(0,low));remaining=remaining.Substring(low).TrimStart();
            }
        }
    }
    void TextPage(int delta){
        if(pageCount>1)notePage=(notePage+pageCount+delta)%pageCount;
    }
    bool ReadGuideWheel(Vector2 at,float wheel){
        if(pageCount<=1)return false;
        if(Down(Key.DPadLeft)||Press(KeyCode.LeftArrow)||Press(KeyCode.PageUp)){TextPage(-1);return true;}
        if(Down(Key.DPadRight)||Press(KeyCode.RightArrow)||Press(KeyCode.PageDown)){TextPage(1);return true;}
        if(wheel!=0 && textZone.Contains(at)){TextPage(wheel<0?1:-1);return true;}
        return false;
    }
    void ReadGuide(Pin p){
        var r=textZone;
        var note=Explain(p);
        if(target==p && transferHint!="")note="途中换乘  ·  "+transferHint;
        if(HasGallery || (target==p && transferHint!="") || !string.IsNullOrEmpty(Evidence(p)))
            Text(new Rect(r.x+3,panel.yMax-159,r.width-5,31),note,14,fade);
        if(readLines.Count==0)return;
        Hair(r.x+2,r.y-3,r.width-4,bronze);
        Text(new Rect(r.x+3,r.y,158,27),OriginalNote(p)!=null?"地点攻略":"地点信息",15,sun,TextAnchor.MiddleLeft,true);
        if(pageCount>1)Text(new Rect(r.x+140,r.y,r.width-145,27),"←   "+(notePage+1)+" / "+pageCount+"   →     "+(padMode?"左右翻页":"滚轮翻页"),14,aqua,TextAnchor.MiddleRight);
        int start=notePage*perPage;
        for(int i=0;i<perPage && start+i<readLines.Count;i++){
            string str=readLines[start+i];
            bool key=str.StartsWith("条件")||str.StartsWith("奖励")||str.StartsWith("提示")||str.StartsWith("需要");
            Text(new Rect(r.x+3,r.y+28+i*24,r.width-5,24),str,17,key?aqua:cream);
        }
    }
}
}
