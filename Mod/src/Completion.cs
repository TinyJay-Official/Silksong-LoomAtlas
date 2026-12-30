using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Key=InControl.InputControlType;
namespace Loom {
public sealed partial class Atlas {
    bool scorePanel,viaScore,scoreQuick,scoreTemporary;
    void ScoreMenu(){
        SetMenu();scoreQuick=scorePanel=true;scorePage=scorePick=0;
    }
    void ScoreBack(){
        scorePanel=false;if(scoreQuick)editing=false;scoreQuick=false;
    }
    void ExitSearch(){
        bool back=viaScore && !TaskPage && audit;
        EndFind();viaScore=false;
        if(back){RestoreScoreView();pick=3;confirm=-1;editing=scorePanel=true;}
    }
    int scorePage,scorePick,score=-1;
    string scoreSummary;
    readonly List<string> missingScore=new List<string>();
    string ScoreText {get{return score<0?"待核对":"完成度 "+score+"%";}}
    void RestoreScoreView(){
        if(scoreTemporary)AuditView(false);
        scoreTemporary=false;
    }
    void MissingUpgrade(string label,int value,int cap){
        if(value<cap)missingScore.Add(label+" · "+Math.Max(0,value)+"/"+cap);
    }
    int ScorePages {get{return Math.Max(1,(missingScore.Count+11)/12);}}
    // Mirror the installed PlayerData.CountGameCompletion. Never update the save or completionPercentage.
    void ReadScore(){
        missingScore.Clear();score=-1;scoreSummary="";
        try{
            var ownedTools=ToolItemManager.GetUnlockedTools().ToList();
            int tools=ToolItemManager.GetCount(ownedTools,null);
            int crests=ToolItemManager.GetUnlockedCrestsCount()-1;
            int ability=0;
            foreach(bool b in new[]{pd.hasNeedolin,pd.hasDash,pd.hasWalljump,pd.hasHarpoonDash,pd.hasSuperJump,
                                     pd.hasChargeSlash,pd.HasBoundCrestUpgrader,pd.HasWhiteFlower,pd.upgradedSeafarerCrest})
                if(b)ability++;
            int health=pd.maxHealthBase-5,spools=pd.silkMax-9;
            int upgrades=pd.nailUpgrades+pd.ToolKitUpgrades+pd.ToolPouchUpgrades;
            score=tools+crests+ability+health+spools+upgrades+pd.silkRegenMax;
            scoreSummary="工具与技能 "+tools+"   ·   纹章 "+crests+"   ·   特殊能力等 "+ability+"   ·   丝之心 "+pd.silkRegenMax+
                "\n面具 "+health+"   ·   丝线轴 "+spools+"   ·   织针 "+pd.nailUpgrades+"   ·   制作匣 "+pd.ToolKitUpgrades+"   ·   工具袋 "+pd.ToolPouchUpgrades;
            var keys=new HashSet<SavedItem>(ownedTools.Where(o=>o.IsCounted).Select(o=>o.CountKey));
            foreach(var tool in ToolItemManager.GetAllTools()){
                if(!tool || !tool.IsCounted || !keys.Add(tool.CountKey))continue;
                string label=tool.DisplayName;
                missingScore.Add(string.IsNullOrEmpty(label)?"待核对工具":label);
            }
            foreach(var crest in ToolItemManager.GetAllCrests())
                if(crest && !crest.IsHidden && crest.IsBaseVersion && !crest.IsUnlocked)missingScore.Add(crest.DisplayName.ToString().Replace("纹章","")+"纹章");
            if(!pd.hasNeedolin)missingScore.Add("织忆弦针");
            if(!pd.hasDash)missingScore.Add("疾风步");
            if(!pd.hasWalljump)missingScore.Add("蛛攀术");
            if(!pd.hasHarpoonDash)missingScore.Add("飞针冲刺");
            if(!pd.hasSuperJump)missingScore.Add("灵丝升腾");
            if(!pd.hasChargeSlash)missingScore.Add("织针攻击");
            if(!pd.HasBoundCrestUpgrader)missingScore.Add("与伊娃结合");
            if(!pd.HasWhiteFlower)missingScore.Add("永绽花");
            if(!pd.upgradedSeafarerCrest)missingScore.Add("远航者纹章升级");
            MissingUpgrade("武器升级",pd.nailUpgrades,4);
            MissingUpgrade("制作匣升级",pd.ToolKitUpgrades,4);
            MissingUpgrade("工具袋升级",pd.ToolPouchUpgrades,4);
            MissingUpgrade("面具升级",health,5);
            MissingUpgrade("丝线轴",spools,9);
            MissingUpgrade("丝之心",pd.silkRegenMax,3);
        }catch(Exception e){score=-1;missingScore.Clear();scoreSummary="当前无法读取完成度，请以游戏存档为准。";Logger.LogWarning(e.GetType().Name);}
    }
    void ScoreLookup(int i){
        if(i<0 || i>=missingScore.Count)return;
        string key=missingScore[i];
        int separator=key.IndexOf(" · ",StringComparison.Ordinal);
        if(separator>=0)key=key.Substring(0,separator);
        if(key=="面具升级")key="面具碎片";
        if(key=="与伊娃结合")key="风灵谣";
        scoreTemporary=!audit;
        if(!audit){
            AuditView(true);
            if(!BuildMap()){RestoreScoreView();return;}
            rebuild=false;Locate();ScanFull();
        }
        editing=scorePanel=false;
        OpenBook(true,false,key);
    }
    static int MoveScore(int at,int count,int dx,int dy,int page){
        if(count==0)return 0;
        if(page!=0){
            int start=(at/12+page)*12;
            return start<0 || start>=count?at:Math.Min(start+at%12,count-1);
        }
        if(dx<0 && at%2==0 || dx>0 && at%2!=0)return at;
        int next=at+dx+dy*2;
        if(dy==1 && next==count && count%2==1)next--;
        return next<0 || next>=count?at:next;
    }
    static Rect ScoreCell(int i){
        return new Rect(34+i%2*328,193+i/2*35,320,34);
    }
    void ScoreInput(Vector2 at,bool down,float wheel){
        if(Down(Key.LeftBumper)||Press(openKey.Value)){Close();return;}
        if(Press(KeyCode.UpArrow)||Press(KeyCode.DownArrow)||Press(KeyCode.LeftArrow)||Press(KeyCode.RightArrow)||Press(KeyCode.PageDown)||Press(KeyCode.PageUp)||Press(KeyCode.Return))padMode=false;
        if(Down(Key.Action2)||Down(Key.Action4)||Press(KeyCode.Y)||Press(KeyCode.Escape)||Input.GetMouseButtonDown(1)||
            down&&(!new Rect(0,0,724,576).Contains(at)||new Rect(650,13,56,48).Contains(at)||new Rect(259,491,206,54).Contains(at))){ScoreBack();return;}
        int page=Down(Key.LeftTrigger)||Press(KeyCode.PageUp)||wheel>0||down&&new Rect(26,491,205,54).Contains(at)?-1:
                 Down(Key.RightTrigger)||Press(KeyCode.PageDown)||wheel<0||down&&new Rect(493,491,205,54).Contains(at)?1:0;
        int dy=Down(Key.DPadDown)||Press(KeyCode.DownArrow)?1:Down(Key.DPadUp)||Press(KeyCode.UpArrow)?-1:0;
        int dx=Down(Key.DPadLeft)||Press(KeyCode.LeftArrow)?-1:Down(Key.DPadRight)||Press(KeyCode.RightArrow)?1:0;
        if(page!=0 || dx!=0 || dy!=0){
            scorePick=MoveScore(scorePick,missingScore.Count,dy==0?dx:0,dy,page);
            scorePage=scorePick/12;return;
        }
        if(Down(Key.Action1)||Press(KeyCode.Return)||Press(KeyCode.KeypadEnter)){ScoreLookup(scorePick);return;}
        if(down)for(int i=0;i<12 && scorePage*12+i<missingScore.Count;i++){
            if(ScoreCell(i).Contains(at)){scorePick=scorePage*12+i;ScoreLookup(scorePick);return;}
        }
    }
    void DrawScore(float x,float y){
        string gap=score<0?"":score>=100?"   ·   已达到 100%":"   ·   距 100% 还差 "+(100-score)+" 点";
        Text(new Rect(x+33,y+16,610,51),"全收集补漏   ·   "+ScoreText+gap,21,sun,TextAnchor.MiddleLeft,true);
        Text(new Rect(x+650,y+13,56,48),"×",29,cream,TextAnchor.MiddleCenter);
        Text(new Rect(x+36,y+71,655,66),scoreSummary,17,cream);
        Hair(x+26,y+144,672,bronze);
        Text(new Rect(x+36,y+150,650,40),"待核对 "+missingScore.Count+" 项   ·   升级按整级计算",18,aqua,TextAnchor.MiddleLeft,true);
        Text(new Rect(x+545,y+150,136,40),"第 "+(scorePage+1)+" / "+ScorePages+" 页",16,cream,TextAnchor.MiddleRight);
        int first=scorePage*12;
        for(int i=0;i<12 && first+i<missingScore.Count;i++){
            var r=WithinMenu(ScoreCell(i),x,y);
            bool selected=first+i==scorePick,hover=!padMode&&r.Contains(mouse);
            if(selected || hover)FocusBand(r,true,selected?bronze:fade);
            if(selected)KeyBadge(r.x+4,r.y+4,padMode?"A":"回车",padMode?new Color(.50f,.96f,.68f):cream);
            else Gem(r.x+20,r.y+17,11,hover?sun:fade,false);
            Text(new Rect(r.x+45,r.y,219,34),ShortText(missingScore[first+i],13),16,selected?sun:cream);
            if(selected||hover)Text(new Rect(r.x+265,r.y,50,34),"查找",15,sun,TextAnchor.MiddleCenter,true);
        }
        if(missingScore.Count==0)Text(new Rect(x+36,y+205,650,48),score<0?"当前无法读取缺项。":"已核对的计分项都已取得。",17,fade);
        Hair(x+26,y+410,672,bronze);
        string hint="方向键选择   "+(padMode?"A":"回车或点击")+(audit?" 查找未完成地点":" 在全图查找未完成地点，返回时恢复筛选");
        Text(new Rect(x+36,y+417,655,60),hint+"\n不同分支可能共用计分项。地图勾选不增加游戏完成度。",16,fade);
        SchemeAction(new Rect(x+26,y+491,205,54),"上一页",padMode?"LT":"Pg↑",true,scorePage>0);
        SchemeAction(new Rect(x+259,y+491,206,54),"返回",padMode?"B":"Esc",true);
        SchemeAction(new Rect(x+493,y+491,205,54),"下一页",padMode?"RT":"Pg↓",true,scorePage+1<ScorePages);
    }
}
}
