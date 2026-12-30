using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Key=InControl.InputControlType;
namespace Loom {
public sealed partial class Atlas {
    const int pageRows=9;
    static readonly string[] labelsFind={"当前筛选","未完成","可传送","手动标记","全部地点"};
    public readonly List<Pin> matches=new List<Pin>();
    public bool finding;
    bool returnFind;
    string taskStats="";
    int findTab,offset,cursorIndex,findAxis;
    // Each tab keeps the user's selected identity and visible row for the current query.
    readonly Pin[] tabFocus=new Pin[labelsFind.Length];
    readonly int[] tabRow=new int[labelsFind.Length];
    readonly List<Pin>[] sortedPins=new List<Pin>[labelsFind.Length];
    int sortedEpoch=-1;
    Vector2 sortedOrigin;
    string sortedRoom;
    bool sortedLocated,sortedTravel;
    string lastPhrase;
    int warmWords;
    void ResetTabs(){
        Array.Clear(tabFocus,0,tabFocus.Length);
        lastPhrase=phrase;
    }
    // A new save, projection, route or filter change invalidates the ordering via previewEpoch.
    List<Pin> SearchOrder(){
        string scene=here;
        if(sortedEpoch!=previewEpoch || scene!=sortedRoom || sortedLocated!=located ||
            sortedOrigin!=player || sortedTravel!=TravelOn){
            sortedEpoch=previewEpoch;sortedRoom=scene;sortedOrigin=player;
            sortedLocated=located;sortedTravel=TravelOn;
            Array.Clear(sortedPins,0,sortedPins.Length);
        }
        var list=sortedPins[findTab];
        if(list!=null)return list;
        IEnumerable<Pin> pins=findTab==0?(IEnumerable<Pin>)visible:allowed;
        if(findTab==1)pins=pins.Where(p=>!p.done&&!profile.manual.Contains(p.id));
        if(findTab==2)pins=pins.Where(p=>TravelOn?CanTeleport(p):p.Service&&!p.locked);
        if(findTab==3)pins=pins.Where(p=>profile.manual.Contains(p.id));
        return sortedPins[findTab]=pins.OrderBy(p=>p.room.s==scene?0:1).ThenBy(p=>located?Dist(p.xy,player):0f).ThenBy(p=>p.id,StringComparer.Ordinal).ToList();
    }
    void PageFind(int direction){
        if(matches.Count==0)return;
        findKeyboard=true;findPress=new FindPress();
        int start=Mathf.Clamp(offset+direction*pageRows,0,Mathf.Max(0,matches.Count-pageRows));
        int next=Mathf.Clamp(cursorIndex+direction*pageRows,0,matches.Count-1);
        offset=start;
        SelectHit(next);
    }
    string FindCount(){
        if(matches.Count==0)return "0 处";
        return (offset+1)+"–"+Mathf.Min(matches.Count,offset+pageRows)+" / "+matches.Count+" 处";
    }
    readonly QueryEdit query=new QueryEdit();
    string phrase{get{return query.Value;}set{query.Set(value);}}
    bool composingLast;
    float caretClick=-1;
    float advance,blink;
    IMECompositionMode originalIme;
    Vector2 originalImeCursor;
    Pin highlight;
    Rect findButton{get{return new Rect(107,15,135,52);}}
    Rect taskButton{get{return new Rect(247,15,135,52);}}
    Rect book{get{return new Rect(W*.5f-604,zone.center.y-342,782,684);}}
    public void BeginFind(bool reset){OpenBook(reset,!reset && taskDesk);}
    void BeginTasks(){OpenBook(true,true);}
    void OpenBook(bool reset,bool tasks,string missing=null){
        if(finding || !opened)return;
        taskDesk=tasks;
        LeaveKit();
        if(reset){
            returnKitWish=returnKitTool=null;
            viaScore=missing!=null;findTab=viaScore?1:0;
            phrase=missing??"";cursorIndex=offset=0;ResetTabs();
        }
        caretClick=-1;composingLast=false;query.ResetRepeat();
        findKeyboard=!reset || viaScore;findMouse=mouse;
        returnFind=false;finding=true;pressed=dragging=rail=touchScroll=false;
        originalIme=Input.imeCompositionMode;originalImeCursor=Input.compositionCursorPos;
        Input.imeCompositionMode=IMECompositionMode.On;
        var r=book;Input.compositionCursorPos=new Vector2(r.x+63,r.y+110)*density;
        detail=null;options.Clear();velocity=0;wanted=zoom;findAxis=0;blink=now;
        if(TaskPage)ReadWishes(true);
        findPress=new FindPress();Search(reset);
        if(!reset)ResumeKit();
        if(TaskPage && reset && Watching){
            int tracked=hits.FindIndex(w=>w.id==profile.wish);
            if(tracked>=0){SelectHit(tracked);findKeyboard=true;}
        }
    }
    void EndFind(){
        LeaveKit();returnKitWish=returnKitTool=null;
        if(finding){
            finding=false;
            Input.imeCompositionMode=originalIme;Input.compositionCursorPos=originalImeCursor;
        }
        returnFind=false;pressed=false;findPress=new FindPress();
    }
    string MatchText(Pin p){
        if(p.findText==null)p.findText=((p==troupeReward?"穆什卡 跳蚤旅团 巨扉圣门 末代裁决者 丝线轴碎片 ":MarkId(p)==ShermaSpool?"谢尔玛 愈伤良方 丝线轴碎片 ":"")+p.text+" "+LocalTitle(p)+" "+p.cat+" "+FilterBook.Label(p.cat)+" "+p.area.label+" "+Venue(p)+" "+p.room.s+" "+p.key+" "+p.n+" "+p.title+" "+Local(p.sourceLoc)+" "+(p.kind=="reward"?RewardLabel(p):"")+(p.cat=="花苞"?" 花芯片 花芯仪式":"")+(p.cat=="钟道车站"?" 传送虫 站台 钟道兽":"")+(p.cat=="长椅"?" 椅子 凳子 休息":"")+(p.cat=="蚤群"?" 跳蚤":"")+(p.cat=="气流管站"?" 管道 车站":"")).ToLowerInvariant();
        return p.findText;
    }
    public void Search(bool reset){
        string[] bits=phrase.Trim().ToLowerInvariant().Split(new[]{' ','　'},StringSplitOptions.RemoveEmptyEntries);
        if(TaskPage){
            string previous=!reset && cursorIndex>=0 && cursorIndex<hits.Count?hits[cursorIndex].id:null;
            hits.Clear();matches.Clear();
            // Group tracked and ready tasks first without changing the order inside each group.
            int deliverable=0;
            foreach(var row in wishes){
                SelectWishPoint(row);PreviewRoute(row);
                if(bits.Length>0){
                    string advice=row.id=="Journal"?"猎人日志 努努 中途酒馆":row.advice;
                    string terms=row.kit!=null?"工具指引 "+row.kit.search:KitSearch(row.id);
                    var combined=(row.title+" "+advice+" "+row.description+" "+row.checklist+" "+row.kind+" "+row.role+" "+terms+" "+
                                  (row.ready?"可交付 ":"进行中 ")+(row.textOnly?"仅文字 ":"可定位 ")+(profile.wish==row.id?"追踪中 ":"")+
                                  (row.point!=null?MatchText(row.point):"")).ToLowerInvariant();
                    if(!bits.All(k=>combined.Contains(k)))continue;
                }
                if(row.ready)deliverable++;
                if(row.id==profile.wish){hits.Insert(0,row);matches.Insert(0,row.point);}
                else if(row.ready){
                    int index=deliverable-1;
                    if(hits.Count>0 && hits[0].id==profile.wish && !hits[0].ready)index++;
                    hits.Insert(index,row);matches.Insert(index,row.point);
                }else{hits.Add(row);matches.Add(row.point);}
            }
            taskStats=hits.Count+" 项"+(deliverable>0?"  ·  "+deliverable+" 可交付":"  ·  已接取");
            if(reset)offset=cursorIndex=0;
            int old=previous==null?-1:hits.FindIndex(v=>v.id==previous);
            SelectHit(old<0?cursorIndex:old);
            ReconcileKit();
            return;
        }
        if(lastPhrase!=phrase)ResetTabs();
        Pin previousPin=!reset && cursorIndex>=0 && cursorIndex<matches.Count?matches[cursorIndex]:null;
        matches.Clear();
        var ordered=SearchOrder();
        if(bits.Length==0)matches.AddRange(ordered);
        else foreach(var p in ordered){
            var v=MatchText(p);
            int k=0;while(k<bits.Length && v.IndexOf(bits[k],StringComparison.Ordinal)>=0)k++;
            if(k==bits.Length)matches.Add(p);
        }
        if(reset)offset=cursorIndex=0;
        int keep=previousPin==null?-1:matches.IndexOf(previousPin);
        SelectHit(keep<0?cursorIndex:keep);
    }
    void SelectHit(int n){
        cursorIndex=Mathf.Clamp(n,0,Mathf.Max(matches.Count-1,0));
        offset=Mathf.Clamp(offset,0,Mathf.Max(0,matches.Count-pageRows));
        if(cursorIndex<offset)offset=cursorIndex;
        if(cursorIndex>=offset+pageRows)offset=cursorIndex-pageRows+1;
    }
    void FindTab(int tab){
        if(TaskPage)return;
        findPress=new FindPress();findKeyboard=true;query.ResetRepeat();
        if(cursorIndex>=0 && cursorIndex<matches.Count){
            tabFocus[findTab]=matches[cursorIndex];
            tabRow[findTab]=cursorIndex-offset;
        }
        findTab=(tab+labelsFind.Length)%labelsFind.Length;Search(true);
        Pin saved=tabFocus[findTab];
        int at=saved==null?-1:matches.IndexOf(saved);
        if(at>=0){offset=Mathf.Max(0,at-tabRow[findTab]);SelectHit(at);}
    }
    void PickHit(int i,bool inspect){
        if(i<0 || i>=matches.Count)return;
        if(inspect && PanelAt(i)){SelectKit(i,null);return;}
        var p=matches[i];if(p==null){SelectHit(i);return;}if(!Permitted(p)){Search(false);return;}
        SelectHit(i);
        if(TaskPage && !inspect && hits[i].id==profile.wish && MutedMarks)ToggleMarks();
        EndFind();browseList=false;highlight=p;center=p.xy;
        zoom=wanted=Mathf.Clamp(zoom,1.2f,2.9f);reticle=zone.center;
        if(inspect){Show(p);returnFind=true;}else {viaScore=false;scoreTemporary=false;}
    }
    bool findKeyboard;
    Vector2 findMouse;
    Rect TabBounds(int i){float w=652f/labelsFind.Length;return new Rect(66+i*w,122,w-3,40);}
    static Rect HitRow(int i){return new Rect(21,174+i*50,740,48);}
    int Inspection(){
        if(!padMode && !findKeyboard){
            Vector2 at=mouse-book.position;
            for(int i=0;i<pageRows && i+offset<matches.Count;i++)if(HitRow(i).Contains(at))return offset+i;
        }
        return cursorIndex;
    }
    Pin InspectionPin(){int i=Inspection();return i>=0 && i<matches.Count?matches[i]:null;}
    static readonly Rect swapKey=new Rect(275,633,102,45),guideKey=new Rect(380,633,104,45),avoidKey=new Rect(486,633,85,45);
    enum FindAction{None,Close,Clear,Caret,Tab,Open,Track,Locate,Photo,Previous,Next,Swap,Guide,Avoid,Tool}
    struct FindPress {
        internal FindAction action;
        internal int tab,index;
        internal string quest,tool;
        internal Pin pin;
        internal Vector2 at;
        internal bool Same(FindPress other){
            return action!=FindAction.None && action==other.action && tab==other.tab && index==other.index &&
                quest==other.quest && tool==other.tool && pin==other.pin && Dist(at,other.at)<=25;
        }
    }
    FindPress findPress;
    FindPress FindActionAt(Vector2 pt){
        var win=book;var rel=pt-win.position;
        var result=new FindPress{at=pt,tab=findTab,index=-1};
        if(new Rect(win.xMax+15,win.y,411,win.height).Contains(pt)){
            int at=Inspection();
            if(PanelAt(at)){
                var w=hits[at];result.tool=ToolAt(w.kit,pt-KitOrigin);
                if(result.tool!=null){result.action=FindAction.Tool;result.index=at;result.quest=w.id;}
                return result;
            }
            if(new Rect(win.xMax+34,win.y+329,373,182).Contains(pt) && PreviewHasGallery(InspectionPin())){
                result.action=FindAction.Photo;result.index=Inspection();result.pin=InspectionPin();
                if(TaskPage)result.quest=hits[result.index].id;
            }
            return result;
        }
        if(!win.Contains(pt)||new Rect(719,7,48,50).Contains(rel)){result.action=FindAction.Close;return result;}
        if(phrase.Length>0 && new Rect(692,62,66,48).Contains(rel)){result.action=FindAction.Clear;return result;}
        if(new Rect(21,63,740,47).Contains(rel)){result.action=FindAction.Caret;return result;}
        if(!TaskPage && rel.y>=122 && rel.y<162 && (rel.x>=21 && rel.x<66 || rel.x>=718 && rel.x<761)){
            result.action=FindAction.Tab;result.index=findTab+(rel.x<66?-1:1);return result;
        }
        if(!TaskPage)for(int i=0;i<labelsFind.Length;i++)if(TabBounds(i).Contains(rel)){
            result.action=FindAction.Tab;result.index=i;return result;
        }
        for(int i=0;i<pageRows && i+offset<matches.Count;i++)if(HitRow(i).Contains(rel)){
            int k=i+offset;
            result.index=k;result.pin=matches[k];
            if(TaskPage)result.quest=hits[k].id;
            result.action=TaskPage?(rel.x>=630 && !hits[k].textOnly?FindAction.Track:FindAction.Open):(rel.x>=681?FindAction.Locate:FindAction.Open);
            return result;
        }
        if(TaskPage && cursorIndex>=0 && cursorIndex<hits.Count && rel.y>=633 && rel.x<570){
            int i=cursorIndex;var w=hits[i];result.index=i;result.pin=w.point;result.quest=w.id;
            if(swapKey.Contains(rel) && w.available.Count>1)result.action=FindAction.Swap;
            else if(guideKey.Contains(rel) && w.point!=null)result.action=FindAction.Guide;
            else if(avoidKey.Contains(rel) && CanDetour(w))result.action=FindAction.Avoid;
            if(result.action!=FindAction.None)return result;
        }
        if(offset>0 && new Rect(570,632,90,48).Contains(rel))result.action=FindAction.Previous;
        if(offset+pageRows<matches.Count && new Rect(670,632,90,48).Contains(rel))result.action=FindAction.Next;
        return result;
    }
    void FindPointer(Vector2 m,bool down,bool held,bool up){
        if(down)findPress=FindActionAt(m);
        if(findPress.action==FindAction.None)return;
        if(!up && held && Dist(findPress.at,m)<=25)return;
        var started=findPress;findPress=new FindPress();
        if(!up || !started.Same(FindActionAt(m)))return;
        switch(started.action){
            case FindAction.Close:ExitSearch();break;
            case FindAction.Clear:phrase="";blink=now;Search(true);break;
            case FindAction.Caret:caretClick=m.x-book.x;blink=now;break;
            case FindAction.Tab:FindTab(started.index);break;
            case FindAction.Track:ToggleWatch(started.index);break;
            case FindAction.Swap:CycleWish(started.index);break;
            case FindAction.Guide:GuideWish(started.index);break;
            case FindAction.Avoid:Detour(started.index);break;
            case FindAction.Open:PickHit(started.index,true);break;
            case FindAction.Tool:InspectTool(started.index,started.tool);break;
            case FindAction.Locate:PickHit(started.index,false);break;
            case FindAction.Photo:PickHit(started.index,true);if(detail!=null && HasGallery)largePhoto=true;break;
            case FindAction.Previous:PageFind(-1);break;
            case FindAction.Next:PageFind(1);break;
        }
    }
    void ReadFind(Vector2 m,Vector2 stick,bool down,float wheel){
        if(down || wheel!=0 || Dist(findMouse,m)>9){findKeyboard=false;findMouse=m;}
        if(Press(KeyCode.Escape)||Input.GetMouseButtonDown(1)||Down(Key.Action2)||Down(Key.Start)){
            if(!composingLast && string.IsNullOrEmpty(Input.compositionString)){
                if(kitWish!=null){LeaveKit();findKeyboard=true;findPress=new FindPress();}
                else ExitSearch();
            }
            else composingLast=!string.IsNullOrEmpty(Input.compositionString);
            return;
        }
        bool composing=!string.IsNullOrEmpty(Input.compositionString);
        if(ReadKit(m,stick,down,wheel,composing || composingLast))return;
        string chars=Input.inputString??"";
        bool keyLeft=Press(KeyCode.LeftArrow),keyRight=Press(KeyCode.RightArrow);
        bool backspace=Press(KeyCode.Backspace),delete=Press(KeyCode.Delete);
        if(chars.Length!=0 || composing || keyLeft || keyRight || backspace || delete || Press(KeyCode.Tab) || Press(KeyCode.Insert) || Press(KeyCode.Return) || Press(KeyCode.UpArrow) || Press(KeyCode.DownArrow) || Press(KeyCode.Home))padMode=false;
        string before=phrase;
        bool imeBusy=composing || composingLast;
        composingLast=composing;
        if(!imeBusy && !TaskPage && Down(Key.Action3))phrase="";
        else{
            // Unity supplies committed text in inputString. While composing, all
            // navigation and cancellation keys belong to the IME.
            if(!imeBusy && delete)query.Erase(true);
            if(!imeBusy && backspace && chars.IndexOf('\b')<0)query.Erase(false);
            if(!imeBusy || chars.IndexOf('\b')<0)query.Type(chars);
        }
        if(before!=phrase || imeBusy || delete || backspace){
            findPress=new FindPress();query.ResetRepeat();caretClick=-1;blink=now;
            if(before!=phrase){findKeyboard=true;Search(true);}
            return;
        }
        bool ctrl=Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        if(TaskPage){
            if(tap.Value && Down(Key.LeftBumper)){Close();return;}
            if(Down(Key.DPadRight)||ctrl && keyRight){CycleWish(Inspection());return;}
            if(Down(Key.DPadLeft)||ctrl && keyLeft){Detour(Inspection());return;}
            if(Down(Key.Action3)||Press(KeyCode.Insert)){GuideWish(Inspection());return;}
        }else{
            bool tab=Press(KeyCode.Tab);
            bool backwards=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
            if(Down(Key.LeftBumper) || tab && backwards){FindTab(findTab-1);return;}
            if(Down(Key.RightBumper) || tab){FindTab(findTab+1);return;}
        }
        bool padLeft=!TaskPage && Down(Key.DPadLeft),padRight=!TaskPage && Down(Key.DPadRight);
        int step=keyLeft || padLeft || Input.GetKey(KeyCode.LeftArrow) || !TaskPage && Held(Key.DPadLeft)?-1:
                 keyRight || padRight || Input.GetKey(KeyCode.RightArrow) || !TaskPage && Held(Key.DPadRight)?1:0;
        if(TaskPage && ctrl)step=0;
        if(query.Move(step,keyLeft || keyRight || padLeft || padRight,now)){
            blink=now;findPress=new FindPress();return;
        }
        if(TaskPage && (Down(Key.Action4)||Press(KeyCode.Tab))){ToggleWatch(Inspection());return;}
        if(Down(Key.LeftTrigger)||Press(KeyCode.PageUp)){PageFind(-1);return;}
        if(Down(Key.RightTrigger)||Press(KeyCode.PageDown)){PageFind(1);return;}
        int axis=Held(Key.DPadUp)||stick.y<-.45f||Input.GetKey(KeyCode.UpArrow)?-1:Held(Key.DPadDown)||stick.y>.45f||Input.GetKey(KeyCode.DownArrow)?1:0;
        if(axis!=0)findKeyboard=true;
        if(axis!=0 && (axis!=findAxis || now>=advance)){SelectHit(cursorIndex+axis);advance=now+(axis==findAxis?.075f:.31f);}
        findAxis=axis;
        if(wheel!=0){
            findPress=new FindPress();
            offset=Mathf.Clamp(offset+(wheel>0?-3:3),0,Mathf.Max(0,matches.Count-pageRows));SelectHit(Mathf.Clamp(cursorIndex,offset,offset+pageRows-1));
        }
        if(!padMode && !findKeyboard)SelectHit(Inspection());
        if(Down(Key.Action1)||Press(KeyCode.Return)||Press(KeyCode.KeypadEnter)){PickHit(cursorIndex,true);return;}
        if(Down(TaskPage?Key.RightBumper:Key.Action4)||Press(KeyCode.Home)){PickHit(cursorIndex,false);return;}
        if(wheel==0)FindPointer(m,down,Input.GetMouseButton(0),Input.GetMouseButtonUp(0));
    }
    string Status(Pin p){return CanTeleport(p)?"可传送":StateText(p);}
    string Nearby(Pin p){
        if(p.room.s==here)return "当前房间";
        if(!located || !CanShow(playerArea))return Venue(p);
        var d=p.xy-player;
        if(d.magnitude>1800)return "远处";
        string a=Mathf.Abs(d.y)>.45f*d.magnitude?(d.y>0?"下":"上"):"";
        if(Mathf.Abs(d.x)>.45f*d.magnitude)a=(d.x>0?"右":"左")+a;
        return a+"方";
    }
    void Materials(Wish row,Pin p,float x,float y){
        string current=p==null?"":SoulKey(p);
        for(int i=0;i<soulIds.Length;i++){
            bool done=row.fulfilled.Contains(soulIds[i]),focus=current==soulIds[i]&&!done;
            float lineY=y+i*25;
            if(focus)FocusBand(new Rect(x,lineY,370,24),true,bronze);
            Color c=done?aqua:focus?sun:cream;
            Gem(x+12,lineY+12,focus?12:8,c,done||focus);
            Text(new Rect(x+27,lineY,207,24),soulNames[i],16,c,TextAnchor.MiddleLeft,focus);
            Text(new Rect(x+238,lineY,122,24),done?"已取得":focus?"当前目标":"待取得",15,c,TextAnchor.MiddleRight,focus);
        }
    }
    void Preview(Pin p,Wish row){
        var r=book;float x=r.xMax+15,y=r.y;
        if(HasKit(row)){DrawKit(row,x,y);return;}
        if(p==null){
            if(row==null)return;
            bool list=row.checklist!="" || row.id=="Soul Snare";
            float height=list?532:428;
            Crest(new Rect(x,y,411,height));
            Text(new Rect(x+25,y+20,360,38),ShortText(row.title,16),21,cream,TextAnchor.MiddleLeft,true);
            Text(new Rect(x+25,y+65,360,34),WishLine(row),16,aqua);
            RectFill(new Rect(x+25,y+111,360,1),Ghost(sun,.5f));
            float top=y+130;
            if(row.id=="Soul Snare"){Materials(row,null,x+20,top);top+=151;}
            else if(list){
                Text(new Rect(x+25,top,360,79),ShortText(row.checklist,55),15,aqua,TextAnchor.UpperLeft,false,true);
                top+=87;
            }
            Text(new Rect(x+25,top,360,32),"下一步",17,sun,TextAnchor.MiddleLeft,true);
            Text(new Rect(x+25,top+43,360,y+height-top-114),ShortText(row.advice,96),17,cream,TextAnchor.UpperLeft,false,true);
            Text(new Rect(x+25,y+height-62,360,36),row.kind=="文字指引"?"此阶段不标点，进度自动更新":ShortText(row.kind,22),15,fade);
            return;
        }
        bool waiting=galleryOwner!=p;
        bool show=waiting || PreviewHasGallery(p);
        Crest(new Rect(x,y,411,show?r.height:row!=null?518:478));
        Symbol(p,new Vector2(x+42,y+38),40,p.locked,false);
        Text(new Rect(x+73,y+17,314,38),row==null?p.text:ShortText(row.title,14),21,cream,TextAnchor.MiddleLeft,true);
        Text(new Rect(x+26,y+52,366,33),Venue(p)+"   /   "+(row==null?FilterBook.Label(p.cat):row.kind)+"    ·    "+Nearby(p),16,aqua);
        var frame=new Rect(x+19,y+94,373,222);
        Box(frame,ink,line);
        GUI.BeginGroup(new Rect(frame.x+1,frame.y+1,371,220));
        try{
            var mid=new Vector2(185.5f,110);float scale=.73f;
            var origin=mid-p.xy*scale;
            GUI.DrawTexture(new Rect(origin.x,origin.y,Width*scale,Height*scale),canvas);
            float compassSize=MapControls.BenchDiameter(32,pinScale.Value,scale);
            if(located && CanShow(playerArea))Symbol("hero",mid+(player-p.xy)*scale,compassSize);
            MapGlyph(p,mid,32,compassSize);
            Destination(mid,66);
        }finally{GUI.EndGroup();}
        if(show){
            var photo=new Rect(x+19,y+329,373,182);
            if(waiting){RectFill(photo,ink);Text(photo,"正在读取本机图片…",16,fade,TextAnchor.MiddleCenter);}
            else DrawGallery(p,photo);
            string caption=row!=null?WishLine(row):waiting?"":PhotoCaption+(padMode?"    A 查看详情":"    单击放大");
            Text(new Rect(x+20,y+523,372,32),ShortText(caption,23),16,fade);
        }else Text(new Rect(x+20,y+327,372,32),MissingScene(p),16,fade);
        if(row!=null && !show)Text(new Rect(x+20,y+363,372,32),ShortText(WishLine(row),23),16,aqua);
        if(row!=null && row.id=="Soul Snare"){
            Materials(row,p,x+20,y+(show?558:399));return;
        }
        if(row!=null && !row.ready && row.id=="Extractor Blue" && row.kit!=null){
            float top=y+(show?561:401);
            string art;kitIcons.TryGetValue("Extractor",out art);
            DrawArt(art,new Vector2(x+42,top+25),42,false);
            Text(new Rect(x+73,top,315,81),row.advice,16,cream,TextAnchor.UpperLeft,false,true);return;
        }
        if(row!=null && row.checklist!=""){
            float start=y+(show?557:399);
            string detail=row.checklist;
            Text(new Rect(x+20,start,372,43),detail,15,aqua,TextAnchor.UpperLeft,false,true);
            string info=(row.ready || string.IsNullOrEmpty(row.advice))?row.description:row.advice;
            Text(new Rect(x+20,start+44,372,61),ShortText(info,44),15,cream,TextAnchor.UpperLeft,false,true);return;
        }
        string context=row!=null?Brief(row.ready || string.IsNullOrEmpty(row.advice)?row.description:row.advice):p.Service?Block(p):Brief(What(p));
        string note=row==null?"":QuestPlaces.Note(row.role);
        if(note!=""){
            float top=y+(show?566:401);
            Text(new Rect(x+20,top,372,24),note,15,sun);
            Text(new Rect(x+20,top+27,372,68),context,16,cream,TextAnchor.UpperLeft,false,true);
            return;
        }
        if(p.Service && context=="")context="此处可传送。进入详情后按 Y 或 T 确认。";
        if(!string.IsNullOrEmpty(context))Text(new Rect(x+20,y+(show?566:row!=null?401:369),372,92),context,16,cream,TextAnchor.UpperLeft,false,true);
    }
    bool CanDetour(Wish w){return w!=null && !w.textOnly && w.id==profile.wish && target!=null && (route.Count!=0 || avoid.Count!=0);}
    string WishLine(Wish w){
        string pos=w.available.Count>1?"点位 "+(w.available.IndexOf(w.point)+1)+"/"+w.available.Count:"";
        string status=w.ready?"可交付":w.counts.Length!=0?"进度 "+w.counts:w.id==profile.wish && arrivedPin!=null?"已到达":"进行中";
        if(!w.ready && w.remaining>0 && w.textOnly && w.stepsTotal==1)
            status+="    ·    还差 "+w.remaining+(w.id=="Journal" || w.id=="Bay Linecaster"?" 种":"");
        return pos==""?status:pos+"   ·   "+status;
    }
    void WishRow(int i,float y,bool hot,Vector2 rel){
        var q=hits[i];var p=q.point;
        bool tracked=q.id==profile.wish;
        if(tracked){
            RectFill(new Rect(28,y+3,725,42),Ghost(sun,.09f));
            RectFill(new Rect(29,y+7,3,34),sun);
        }
        if(p!=null)Symbol(p,new Vector2(49,y+24),36,false,false);
        
        Text(new Rect(p==null?40:74,y+1,p==null?289:255,46),ShortText(q.title,14),17,tracked?sun:cream,TextAnchor.MiddleLeft,hot);
        string place=p!=null?Venue(p)+" · "+(q.available.Count>1?q.available.Count+" 处":q.kind):
            HasKit(q)?(Feast(q.id)?"按伤害收集":"查看采集方法"):(q.kind=="文字指引"?"见右侧说明":q.kind);
        Text(new Rect(330,y+1,176,46),ShortText(place,11),15,fade);
        Text(new Rect(509,y+1,112,46),q.ready?"可交付":q.counts==""?"进行中":ShortText(q.counts,12),15,aqua,TextAnchor.MiddleRight);
        var toggle=new Rect(630,y+4,131,40);
        if(q.textOnly){
            if(HasKit(q) && q.kit.FirstLine()>=0){
                if(hot){
                    Box(toggle,new Color(.075f,.065f,.115f,.94f),aqua);
                    KeyBadge(638,y+11,padMode?"A":"回车",aqua);
                    Text(new Rect(677,y,81,48),kitWish==q.id?"选择中":"选工具",16,cream,TextAnchor.MiddleCenter,true);
                }else Text(toggle,"工具指引",15,aqua,TextAnchor.MiddleCenter);
                return;
            }
            Text(toggle,"仅文字",15,hot?sun:fade,TextAnchor.MiddleCenter,hot);
            return;
        }
        string action=tracked?"取消追踪":Watching?"切换追踪":"追踪";
        if(hot){
            Color accent=tracked?sun:aqua;
            Box(toggle,new Color(.075f,.065f,.115f,.94f),accent);
            KeyBadge(638,y+11,padMode?"Y":"Tab",padMode?new Color(1f,.82f,.35f):accent);
            Text(new Rect(677,y,81,48),action,17,cream,TextAnchor.MiddleCenter,true);
        }else Text(toggle,tracked?"追踪中":"追踪",16,tracked?sun:fade,TextAnchor.MiddleCenter,tracked);
    }
    void KeyBadge(float x,float y,string key,Color c){
        var r=new Rect(x,y,key.Length>1?34:27,26);
        RectFill(new Rect(x,y+2,r.width,22),c);
        RectFill(new Rect(x+2,y,r.width-4,26),c);
        Text(r,key,key.Length>1?14:17,new Color(.065f,.05f,.10f),TextAnchor.MiddleCenter,true);
    }
    void DeskKey(Rect bounds,string caption,bool lit,bool enabled){
        bool focus=enabled && !padMode && bounds.Contains(mouse-book.position);
        Color pen=!enabled?slate:lit?sun:focus?cream:fade;
        FocusBand(bounds,lit||focus,pen);
        Text(bounds,caption,15,pen,TextAnchor.MiddleCenter,focus || lit);
    }
    void DrawFind(){
        RectFill(new Rect(0,0,W,H),new Color(.012f,.024f,.044f,.66f));
        var r=book;Crest(r,true);
        int inspect=Inspection();
        if(matches.Count>0)Preview(matches[inspect],TaskPage?hits[inspect]:null);
        else{
            var blank=new Rect(r.xMax+15,r.y,411,r.height);
            Crest(blank);Text(blank,TaskPage?"选中任务后显示进度和目标":"选中地点后显示地图和房间预览",17,fade,TextAnchor.MiddleCenter);
        }
        GUI.BeginGroup(r);
        try{
            Text(new Rect(28,14,302,48),TaskPage?"任务追踪":"查找地点",23,sun,TextAnchor.MiddleLeft,true);
            if(TaskPage){
                Text(new Rect(174,15,221,46),taskStats,16,fade);
                Text(new Rect(396,15,306,46),inspect>=0 && inspect<hits.Count && hits[inspect].textOnly?"":RouteNotice,15,sun,TextAnchor.MiddleRight);
            }else Text(new Rect(225,15,479,46),FindCount()+"    ·    同房间优先，按直线距离排列",16,fade,TextAnchor.MiddleRight);
            Text(new Rect(719,7,48,50),"×",29,cream,TextAnchor.MiddleCenter);
            var area=new Rect(21,63,740,47);Box(area,ink,line);
            string composing=Input.compositionString??"";
            string shown=phrase.Insert(query.Caret,composing);
            bool empty=shown.Length==0;
            var field=new Rect(39,63,644,47);
            Text(field,empty?(TaskPage?"搜索任务、材料、工具或状态，如「长针」「可交付」":"输入名称、地区或类别，例如「苍白油」「长椅」"):shown,17,empty?fade:cream);
            if(!empty){
                var content=new GUIContent(shown);
                if(caretClick>=0 && composing.Length==0)
                    query.Place(label.GetCursorStringIndex(field,content,new Vector2(caretClick,field.center.y)));
                float caret=Mathf.Clamp(label.GetCursorPixelPosition(field,content,query.Caret+composing.Length).x,field.x,field.xMax-2);
                if(kitWish==null && (composing.Length>0 || Mathf.Repeat(now-blink,1)<.6f))RectFill(new Rect(caret,field.y+13,1.6f,21),cream);
                Input.compositionCursorPos=(r.position+new Vector2(caret,field.yMax))*density;
                Text(new Rect(692,62,66,48),"清空",15,sun,TextAnchor.MiddleCenter);
            }else Input.compositionCursorPos=(r.position+new Vector2(field.x,field.yMax))*density;
            caretClick=-1;
            var rel=mouse-r.position;
            if(!TaskPage){
                if(padMode){KeyBadge(24,129,"LB",sun);KeyBadge(724,129,"RB",sun);}
                else{
                    Text(new Rect(21,122,43,40),"‹",25,sun,TextAnchor.MiddleCenter);
                    Text(new Rect(718,122,43,40),"›",25,sun,TextAnchor.MiddleCenter);
                }
            }
            if(!TaskPage)for(int i=0;i<labelsFind.Length;i++){
                var t=TabBounds(i);bool on=findTab==i;
                FocusBand(t,on||!padMode&&t.Contains(rel),on?sun:fade);if(on){Gem(t.x+12,t.center.y,10,sun,true);Gem(t.xMax-12,t.center.y,10,sun,true);}Text(t,i==2&&!TravelOn?"已解锁设施":labelsFind[i],16,on?sun:cream,TextAnchor.MiddleCenter,on);
            }
            if(TaskPage){
                Text(new Rect(74,117,255,47),"任务名称",16,sun,TextAnchor.MiddleLeft,true);
                Text(new Rect(330,117,199,47),"当前目标",16,sun,TextAnchor.MiddleLeft,true);
                Text(new Rect(509,117,112,47),"进度",16,sun,TextAnchor.MiddleRight,true);
                Text(new Rect(630,117,131,47),"操作",16,sun,TextAnchor.MiddleCenter,true);
                Hair(25,162,731,bronze);
            }
            if(matches.Count==0){
                Text(new Rect(50,327,680,52),TaskPage?(wishesKnown?"没有符合条件的进行中任务":"任务信息暂未就绪"):"没有符合条件的点位",22,cream,TextAnchor.MiddleCenter,true);
                Text(new Rect(50,380,680,45),viaScore && findTab==1?"未找到未完成的匹配点，可切至「全部地点」核对商店、任务或手动标记":TaskPage?(phrase.Length==0?"已完成、未接取和隐藏任务不会列出":"清空搜索可查看全部进行中的任务"):ExploreView?"探索模式只查询已持图且到访的地点":"可尝试其他关键字或切换分类",16,fade,TextAnchor.MiddleCenter);
            }
            for(int i=offset;i<offset+pageRows && i<matches.Count;i++){
                var p=matches[i];float y=174+(i-offset)*50;
                var t=HitRow(i-offset);
                bool hot=i==inspect;
                if(hot){FocusBand(t,true,sun);Gem(24,y+24,12,sun,true);}
                else Hair(35,y+47,705,Ghost(silk,.14f));
                if(TaskPage){WishRow(i,y,hot,rel);continue;}
                Symbol(p,new Vector2(49,y+24),36,p.locked,false);
                Text(new Rect(74,y+1,268,46),ListPinTitle(p),17,cream,TextAnchor.MiddleLeft,hot);
                Text(new Rect(344,y+1,203,46),Venue(p)+"  ·  "+(p.Service?Nearby(p):p.kind=="reward"?"委托奖励":FilterBook.Label(p.cat)),15,fade);
                Text(new Rect(550,y+1,110,46),Status(p),15,p.done?aqua:sun,TextAnchor.MiddleRight);
                if(hot && padMode){
                    KeyBadge(685,y+11,"Y",new Color(1f,.82f,.35f));
                    Text(new Rect(715,y+1,42,46),"定位",16,cream,TextAnchor.MiddleCenter,true);
                }else Text(new Rect(683,y+1,67,46),"定位",15,!padMode && rel.x>681 && t.Contains(rel)?sun:aqua,TextAnchor.MiddleCenter);
            }
            RectFill(new Rect(21,628,740,1),line);
            if(TaskPage){
                var pick=inspect>=0 && inspect<hits.Count?hits[inspect]:null;
                if(HasKit(pick) && pick.kit.FirstLine()>=0){
                    string tips=kitWish==pick.id?
                        (padMode?"方向键选工具     A 查看未持有的工具     B 返回任务":"方向键选工具     回车查看未持有的工具     Esc 返回任务"):
                        (padMode?"上下选任务      A 选择工具      B 返回":"点击工具查看来源      回车选择工具      Esc 返回");
                    Text(new Rect(26,632,540,44),tips,16,cream);
                }else if(pick==null || pick.textOnly){
                    Text(new Rect(26,632,540,44),(padMode?"上下选择      B 返回":"上下选择      Esc 返回")+(pick==null?"":"      仅文字指引"),16,cream);
                }else{
                bool cancel=pick!=null && pick.id==profile.wish && target!=null && target==pick.point;
                bool valid=pick!=null && pick.point!=null;
                bool tracked=pick!=null && pick.id==profile.wish;
                string track=tracked?"取消追踪":Watching?"切换追踪":"追踪";
                Text(new Rect(24,632,243,22),pick==null?"请选择任务":(padMode?"Y  ":"Tab  ")+track+(valid?(padMode?"      A  详情":"      回车  详情"):""),15,sun,TextAnchor.MiddleLeft,true);
                Text(new Rect(24,654,243,22),(valid?(padMode?"RB  定位      ":"Home  定位      "):"")+(padMode?"B  返回":"Esc  返回"),14,cream);
                DeskKey(swapKey,padMode?"→ 换目标":"Ctrl+→ 换目标",false,pick!=null && pick.available.Count>1);
                DeskKey(guideKey,(padMode?"X ":"Ins ")+(cancel?"停止引路":"引路"),cancel,valid);
                DeskKey(avoidKey,(padMode?"← ":"Ctrl+← ")+(route.Count==0 && avoid.Count>0?"恢复":"绕行"),false,CanDetour(pick));
                }
            }else{
                string back=viaScore?"返回补漏明细":"返回";
                Text(new Rect(26,631,536,23),padMode?"LB / RB  切换筛选     ← →  移动光标     X  清空":"Tab / Shift+Tab  切换筛选     ← →  移动光标",15,sun);
                Text(new Rect(26,654,536,23),(padMode?"上下选择     A  详情     Y  定位     B  ":"上下选择     回车  详情     Home  定位     Esc  ")+back,15,cream);
            }
            if(!TaskPage || matches.Count>pageRows){
            Text(new Rect(570,632,90,48),padMode?"LT 上页":"上一页",15,offset>0?cream:slate,TextAnchor.MiddleCenter);
            Text(new Rect(670,632,90,48),padMode?"RT 下页":"下一页",15,offset+pageRows<matches.Count?cream:slate,TextAnchor.MiddleCenter);
            }else if(inspect>=0 && inspect<hits.Count && CanDetour(hits[inspect]))Text(new Rect(575,632,183,48),"遇到死路可试绕行",14,sun,TextAnchor.MiddleCenter);
            else if(TaskPage && inspect>=0 && inspect<hits.Count && hits[inspect].available.Count>1)Text(new Rect(575,632,183,48),"可切换其他点位",14,fade,TextAnchor.MiddleCenter);
        }finally{GUI.EndGroup();}
    }
}
}
