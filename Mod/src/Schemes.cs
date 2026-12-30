using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;
using Key=InControl.InputControlType;
namespace Loom {
public sealed partial class Atlas {
    public sealed class Schemes {
        public Dictionary<string,bool>[] slots=new Dictionary<string,bool>[3];
        public string[] names=new string[3];
        public Dictionary<string,bool> before;
        public Dictionary<string,bool> preview;
    }
    Schemes sets;
    bool setsDirty;
    bool editing;
    // A temporary view over the live data. No fourth writable slot or preference changes.
    bool audit;
    bool ExploreView {get{return !audit && explore.Value;}}
    static readonly HashSet<string> collectionGroups=new HashSet<string>(
        "面具碎片 丝线轴 丝之心 苍白油 工艺金属 蚤群 记忆锁坠 能力 纹章 丝灵技能 工具 装备升级 商品 商铺 主线任务 任务 任务道具 任务板 纪念物 钥匙 首领 试炼 花苞 机关零件 苔莓 遗物 约章钥印 诗篇圆筒 织者记录 骨卷 记忆 记忆球 乐曲 地区地图 黑线核心".Split(' '));
    static bool CollectibleGroup(string k){return collectionGroups.Contains(k);}
    bool CheckedGroup(string k){return audit?CollectibleGroup(k):filters[k];}
    void AuditView(bool on){
        if(audit==on)return;
        audit=on;highlight=null;rebuild=true;
        Say(on?"全收集排查补漏 · 含剧透，不保证游戏 100%":"已退出补漏 · 原筛选已恢复");
    }
    void FixedHint(){Say("固定方案不可编辑 · "+(padMode?"↓ 打开方案，RB 退出补漏":"按 R 退出补漏"));}

    int pick,confirm=-1;
    bool peeking{get{return sets!=null&&sets.before!=null;}}
    Rect schemeKey {get{return new Rect(24,H-95,169,58);}}
    Rect setsBox {get{return new Rect(W*.5f-362,H*.5f-288,724,576);}}
    string setsPath{get{return Path.Combine(user,"schemes.json");}}
    Dictionary<string,bool> Snapshot(){return new Dictionary<string,bool>(filters);}
    void CopyChecks(Dictionary<string,bool> source){
        if(source==null)return;
        foreach(var pair in source)filters[pair.Key]=pair.Value;
        foreach(string k in groups)if(!source.ContainsKey(k))filters[k]=false;
    }
    void ReadSets(){
        sets=null;
        if(File.Exists(setsPath)){
            try{
                sets=JsonConvert.DeserializeObject<Schemes>(File.ReadAllText(setsPath));
                if(sets==null||sets.slots==null||sets.slots.Length!=3)throw new IOException("筛选方案格式异常");
            }catch(Exception ex){
                Logger.LogWarning(ex.GetType().Name);
                try{File.Copy(setsPath,setsPath+"."+DateTime.UtcNow.Ticks+".bak");}catch{Logger.LogWarning("无法备份旧方案");}
                sets=null;
            }
        }
        setsDirty=sets==null;
        if(sets==null){sets=new Schemes();sets.slots[0]=Snapshot();}
        if(sets.names==null || sets.names.Length!=3)sets.names=new string[3];
        for(int k=0;k<3;k++)sets.names[k]=CleanName(sets.names[k]);
        if(sets.before!=null && sets.preview!=null)CopyChecks(sets.preview);
        else sets.before=sets.preview=null;
    }
    bool SaveSets(){
        try{Write(setsPath,sets);setsDirty=false;return true;}
        catch(Exception e){setsDirty=true;Logger.LogWarning(e.GetType().Name);Say("方案写入失败，请检查配置目录");return false;}
    }
    bool RememberChecks(bool leavingPreview=false){
        bool ok=false;
        try{
            if(peeking){sets.preview=Snapshot();ok=SaveSets();}
            else{
                setsDirty|=leavingPreview;
                Write(Path.Combine(user,"filters.json"),filters);
                ok=!setsDirty || SaveSets();
            }
        }catch(Exception e){Logger.LogWarning(e.GetType().Name);Say("勾选未能保存");}
        Refilter();return ok;
    }
    void PreviewChecks(bool on){
        if(audit){FixedHint();return;}
        if(!peeking)sets.before=Snapshot();
        clearedMarks=!on && Watching;
        if(clearedMarks)highlight=null;
        FilterBook.Set(groups,filters,on);
        sets.preview=Snapshot();Refilter();
        if(SaveSets())Say((on?"已全选":"已全不选")+"   ·   "+(padMode?(browseList?"RB 返回后按 ↓ 再按 RB":"↓ 再按 RB"):"R")+" 还原勾选");
    }
    void RestoreChecks(){
        if(audit){AuditView(false);return;}
        if(!peeking)return;
        clearedMarks=false;CopyChecks(sets.before);sets.before=sets.preview=null;
        if(RememberChecks(true))Say("已还原之前的勾选");
    }
    void SetMenu(){
        scoreTemporary=scorePanel=viaScore=scoreQuick=false;ReadScore();
        editing=true;pressed=dragging=rail=touchScroll=false;confirm=-1;pick=0;
        if(audit){pick=3;return;}
        for(int i=0;i<3;i++){var rowData=sets.slots[i];if(Identical(rowData)){pick=i;break;}}
    }
    bool Identical(Dictionary<string,bool> state){
        return state!=null&&groups.All(k=>filters[k]==(state.ContainsKey(k)&&state[k]));
    }
    static readonly string[] nameOptions={"","日常探索","任务道具","关键收集","跑图传送","狩猎图鉴","遗物探索","资源补给","查漏补缺","自由探索"};
    bool naming;
    string draftName;
    int nameChoice;
    static string CleanName(string value){
        if(string.IsNullOrEmpty(value))return "";
        return new string(value.Where(c=>!char.IsControl(c)&&!char.IsSurrogate(c)&&c!='<'&&c!='>').Take(8).ToArray()).Trim();
    }
    static string DefaultName(Dictionary<string,bool> state,List<string> categories){
        if(state==null)return "空方案";
        var on=categories.Where(k=>state.ContainsKey(k)&&state[k]).ToArray();
        if(on.Length==0)return "清空视野";
        if(on.Length==1)return FilterBook.Label(on[0]);
        if(on.Length==categories.Count)return "全图总览";
        if(on.Length<=5 && on.Contains("长椅") && on.Contains("钟道车站"))return "跑图传送";
        if(on.All(k=>k.Contains("任务")))return "任务追踪";
        if(on.Length<=8 && (on.Contains("敌群") || on.Contains("猎人日志")))return "狩猎图鉴";
        if(on.Length<=10 && (on.Contains("面具碎片") || on.Contains("苍白油")))return "关键收集";
        return "日常探索";
    }
    string SchemeName(int n){
        string name=sets.names[n];
        return (n+1)+"  "+(string.IsNullOrEmpty(name)?DefaultName(sets.slots[n],groups):name);
    }
    void BeginNaming(){
        if(pick==3 || audit){FixedHint();return;}
        confirm=-1;naming=true;draftName=sets.names[pick]??"";nameChoice=Array.IndexOf(nameOptions,draftName);
        originalIme=Input.imeCompositionMode;originalImeCursor=Input.compositionCursorPos;
        Input.imeCompositionMode=IMECompositionMode.On;
        Input.compositionCursorPos=(setsBox.position+new Vector2(85,247))*density;
    }
    void EndNaming(){
        if(!naming)return;
        naming=false;Input.imeCompositionMode=originalIme;Input.compositionCursorPos=originalImeCursor;
    }
    void RenameInput(Vector2 v,bool down){
        if(Down(Key.Action2)||Input.GetMouseButtonDown(1)||Press(KeyCode.Escape)){
            if(string.IsNullOrEmpty(Input.compositionString))EndNaming();return;
        }
        if(Down(Key.LeftBumper)){Close();return;}
        bool click=down && v.y>=183 && v.y<246;
        int dir=Down(Key.DPadLeft)||click && v.x>=52 && v.x<119?-1:Down(Key.DPadRight)||click && v.x>=605 && v.x<672?1:0;
        if(dir!=0){
            nameChoice=(Math.Max(0,nameChoice)+dir+nameOptions.Length)%nameOptions.Length;
            draftName=nameOptions[nameChoice];return;
        }
        if(Press(KeyCode.Delete))draftName="";
        string old=draftName;
        foreach(char c in Input.inputString){
            if(c=='\b'){if(draftName.Length>0)draftName=draftName.Substring(0,draftName.Length-1);}
            else if(!char.IsControl(c) && !char.IsSurrogate(c) && c!='<' && c!='>' && draftName.Length<8)draftName+=c;
        }
        if(old!=draftName || !string.IsNullOrEmpty(Input.compositionString))return;
        if(down && new Rect(387,310,252,53).Contains(v)){EndNaming();return;}
        if(Down(Key.Action1)||Press(KeyCode.Return)||Press(KeyCode.KeypadEnter)||down&&new Rect(85,310,252,53).Contains(v)){
            string prior=sets.names[pick];sets.names[pick]=CleanName(draftName);
            if(!SaveSets())sets.names[pick]=prior;
            EndNaming();
        }
    }
    void DrawNaming(float x,float y){
        Text(new Rect(x+25,y+48,674,60),"重命名方案  "+(pick+1),25,sun,TextAnchor.MiddleCenter,true);
        Text(new Rect(x+35,y+107,654,47),"左右选名称，也可直接输入中文，最多 8 个字",17,fade,TextAnchor.MiddleCenter);
        Tag(new Rect(x+52,y+183,67,63),"←");Tag(new Rect(x+605,y+183,67,63),"→");
        var field=new Rect(x+123,y+183,478,63);Box(field,ink,bronze);
        string shown=draftName+Input.compositionString;
        Text(field,shown.Length==0?"自动 · "+DefaultName(sets.slots[pick],groups):shown+"│",22,shown.Length==0?fade:cream,TextAnchor.MiddleCenter);
        Text(new Rect(x+35,y+250,654,39),"留空恢复自动命名，重命名不会更改勾选",16,fade,TextAnchor.MiddleCenter);
        Tag(new Rect(x+85,y+310,252,53),padMode?"A  保存名称":"回车  保存名称",true);
        Tag(new Rect(x+387,y+310,252,53),padMode?"B  取消":"Esc  取消");
    }
    void StoreSet(){
        if(pick==3 || audit){FixedHint();return;}
        if(sets.slots[pick]!=null && !Identical(sets.slots[pick])&&confirm!=pick){confirm=pick;return;}
        var old=sets.slots[pick];sets.slots[pick]=Snapshot();confirm=-1;
        if(SaveSets()){Say("已保存 · "+SchemeName(pick));editing=false;}
        else sets.slots[pick]=old;
    }
    void ApplySet(){
        if(pick==3){editing=false;AuditView(!audit);return;}
        if(sets.slots[pick]==null)return;
        AuditView(false);clearedMarks=false;CopyChecks(sets.slots[pick]);sets.before=sets.preview=null;
        editing=false;confirm=-1;if(RememberChecks(true))Say("已应用 · "+SchemeName(pick));
    }
    static readonly Rect auditToggle=new Rect(364,355,151,53),auditList=new Rect(525,355,166,53);
    static Rect SchemeHit(int action,int i){
        return new Rect(action==0?355:action==1?456:556,115+i*78,action==0?96:action==1?95:135,47);
    }
    static Rect WithinMenu(Rect a,float x,float y){return new Rect(a.x+x,a.y+y,a.width,a.height);}
    void SchemeAction(Rect r,string labelText,string key,bool selected,bool usable=true,bool primary=false){
        if(!selected||!usable){Tag(r,labelText,false,usable);return;}
        bool hover=!padMode && r.Contains(mouse);
        Color accent=key=="A"?new Color(.50f,.96f,.68f):key=="X"?new Color(.52f,.80f,1f):key=="Y"?new Color(1f,.83f,.36f):key=="B"?new Color(1f,.64f,.55f):cream;
        Box(r,new Color(.07f,.058f,.115f,.91f),hover||primary?sun:bronze);
        float kw=key.Length==1?27:34;
        float w=labelText.Length*18+4;
        float x=r.center.x-(kw+7+w)*.5f;
        KeyBadge(x,r.center.y-13,key,accent);
        Text(new Rect(x+kw+7,r.y,w,r.height),labelText,17,hover||primary?sun:cream,TextAnchor.MiddleCenter,true);
    }
    void SchemePick(float x,float y,bool active){
        if(active)KeyBadge(x-17,y-13,"↑↓",sun);
        else Gem(x,y,17,fade,false);
    }
    void ReadSetsInput(Vector2 m,bool down,float wheel){
        if(scorePanel){ScoreInput(m-setsBox.position,down,wheel);return;}
        if(naming){RenameInput(m-setsBox.position,down);return;}
        if(Input.anyKeyDown && (Press(KeyCode.UpArrow)||Press(KeyCode.DownArrow)||Press(KeyCode.F2)||Press(KeyCode.Return)||Press(KeyCode.Y)||Press(KeyCode.X)||Press(KeyCode.R)))padMode=false;
        if((pick==3||audit) && (Down(Key.Action4)||Press(KeyCode.Y))){
            scorePanel=true;scorePage=scorePick=0;confirm=-1;return;
        }
        if(Press(KeyCode.F2)||Down(Key.DPadRight)){
            if(pick==3 && !audit){Say("固定方案无法改名 · Y 查看缺项");return;}
            BeginNaming();return;
        }
        if(Press(openKey.Value)||tap.Value&&Down(Key.LeftBumper)){Close();return;}
        if(Press(KeyCode.Escape)||Down(Key.Action2)||Input.GetMouseButtonDown(1)||Press(KeyCode.V)){
            if(confirm>=0)confirm=-1;else editing=false;return;
        }
        int dir=Down(Key.DPadDown)||Press(KeyCode.DownArrow)||wheel<0?1:Down(Key.DPadUp)||Press(KeyCode.UpArrow)||wheel>0?-1:0;
        if(dir!=0){pick=(pick+4+dir)%4;confirm=-1;}
        if(Press(KeyCode.Return)||Down(Key.Action1)){ApplySet();return;}
        if(Press(KeyCode.X)||Down(Key.Action3)){
            if(pick==3 && !audit){Say("固定方案无需保存 · Y 查看缺项");return;}
            StoreSet();return;
        }
        if(Press(KeyCode.Y)||Down(Key.Action4)){if(audit){FixedHint();return;}editing=false;PreviewChecks(false);return;}
        if(Press(KeyCode.R)||Down(Key.RightBumper)){editing=false;if(audit||peeking)RestoreChecks();else PreviewChecks(true);return;}
        if(!down)return;
        Rect r=setsBox;
        if(!r.Contains(m)){editing=false;return;}
        Vector2 v=m-r.position;
        if(v.y<60&&v.x>656){editing=false;return;}
        for(int i=0;i<3;i++){
            if(!new Rect(22,103+i*78,680,73).Contains(v))continue;
            if(pick!=i)confirm=-1;pick=i;
            if(SchemeHit(1,i).Contains(v))ApplySet();
            else if(!audit && SchemeHit(2,i).Contains(v))StoreSet();
            else if(!audit && SchemeHit(0,i).Contains(v))BeginNaming();
            return;
        }
        if(new Rect(22,338,680,94).Contains(v)){
            pick=3;confirm=-1;
            if(auditList.Contains(v)){scorePanel=true;scorePage=scorePick=0;}
            else if(auditToggle.Contains(v))ApplySet();
            return;
        }
        if((audit||pick==3) && new Rect(26,448,315,48).Contains(v))return;
        if(new Rect(26,448,315,48).Contains(v)){if(audit){FixedHint();return;}editing=false;PreviewChecks(false);}
        if(new Rect(356,448,341,48).Contains(v)){editing=false;if(audit||peeking)RestoreChecks();else PreviewChecks(true);}
    }
    void DrawSets(){
        RectFill(new Rect(0,0,W,H),new Color(.012f,.007f,.029f,.76f));
        Rect r=setsBox;Crest(r,true);
        float x=r.x,y=r.y;
        if(scorePanel){DrawScore(x,y);return;}
        if(naming){DrawNaming(x,y);return;}
        Text(new Rect(x+28,y+15,351,48),"筛选方案",24,sun,TextAnchor.MiddleLeft,true);
        Text(new Rect(x+384,y+17,262,45),audit?"全图补漏 · 固定分类":(peeking?"临时查看   ·   ":"")+"当前勾选 "+groups.Count(k=>filters[k])+" 类",17,cream,TextAnchor.MiddleRight);
        Text(new Rect(x+655,y+11,56,48),"×",29,cream,TextAnchor.MiddleCenter);
        Text(new Rect(x+29,y+60,672,28),"前三项保存个人勾选。补漏临时显示全图，包含未接任务点。",16,fade);
        Hair(x+23,y+95,678,bronze);
        for(int i=0;i<3;i++){
            var state=sets.slots[i];float top=y+103+i*78;
            bool active=i==pick;bool current=!audit && Identical(state);
            if(active)FocusBand(new Rect(x+20,top,684,72),true,bronze);
            var names=state==null?new string[0]:groups.Where(k=>state.ContainsKey(k)&&state[k]).ToArray();
            string previewLine=state==null?"把当前勾选保存到这里":names.Length==0?"未选分类":string.Join(" · ",names.Take(5).Select(FilterBook.Label).ToArray());
            if(previewLine.Length>24)previewLine=previewLine.Substring(0,24)+"…";else if(names.Length>5)previewLine+=" …";
            SchemePick(x+43,top+35,active);
            Text(new Rect(x+64,top+6,285,31),SchemeName(i)+(current?"  · 当前":""),18,current?aqua:cream,TextAnchor.MiddleLeft,true);
            if(!audit)SchemeAction(WithinMenu(SchemeHit(0,i),x,y),"改名",padMode?"→":"F2",active);
            Text(new Rect(x+64,top+34,285,30),ShortText((state==null?"":names.Length+" 类 · ")+previewLine,18),15,fade);
            SchemeAction(WithinMenu(SchemeHit(1,i),x,y),"应用",padMode?"A":"回车",active,state!=null,confirm!=i);
            if(!audit)SchemeAction(WithinMenu(SchemeHit(2,i),x,y),confirm==i?"确认覆盖":"保存当前","X",active,true,confirm==i||state==null);
        }
        if(pick==3)FocusBand(new Rect(x+20,y+338,684,94),true,bronze);
        SchemePick(x+43,y+383,pick==3);
        Text(new Rect(x+64,y+344,289,35),"全收集排查补漏  ·  "+(audit?"当前":"固定"),18,sun,TextAnchor.MiddleLeft,true);
        Text(new Rect(x+64,y+380,290,39),"游戏"+ScoreText+"   ·   勾选不加分",16,cream);
        SchemeAction(WithinMenu(auditToggle,x,y),audit?"退出补漏":"开启补漏",padMode?"A":"回车",pick==3,true,true);
        SchemeAction(WithinMenu(auditList,x,y),"查看缺项","Y",pick==3||audit);
        if(audit||pick==3)Text(new Rect(x+29,y+448,322,48),"全勾不保证 100%，请核对实际升级。",16,fade);
        else SchemeAction(new Rect(x+26,y+448,315,48),"临时清空","Y",true);
        SchemeAction(new Rect(x+356,y+448,341,48),audit?"退出补漏":peeking?"还原勾选":"临时全选",padMode?"RB":"R",true);
        string help=confirm>=0?"再按 X 覆盖「"+SchemeName(pick)+"」":pick==3?"查看缺项不会改变勾选":"上下选择方案";
        Text(new Rect(x+26,y+509,671,40),help+"      "+(padMode?"B":"Esc")+(confirm>=0?" 取消":" 返回"),16,confirm>=0?sun:fade,TextAnchor.MiddleCenter);
    }
}
}
