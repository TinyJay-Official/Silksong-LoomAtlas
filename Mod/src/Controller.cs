using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Key=InControl.InputControlType;
namespace Loom {
public sealed partial class Atlas {
    float density {get{return Mathf.Min(Screen.height/900f,Screen.width/1420f);}}
    float W {get{return Screen.width/density;}}
    float H {get{return Screen.height/density;}}
    Rect zone {get{return new Rect(366,84,W-384,H-158);}}
    Rect sidebar {get{return new Rect(23,214,324,H-321);}}
    Rect panel {get{return new Rect(W-492,101,454,cardHeight);}}
    Rect miniButton {get{return new Rect(W-540,15,150,52);}}
    void ToggleMini(){
        mini.Value=!mini.Value;
        if(opened)Say(mini.Value?"小地图已开启 · 关闭大地图后显示":"小地图已关闭");
    }
    bool MiniPad(){return Down(Key.View)||Down(Key.Back)||Down(Key.Select);}
    Rect choiceBox {get{return new Rect(zone.center.x-237,zone.center.y-227,474,454);}}
    Vector2 mouse {get{return new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y)/density;}}
    public Vector2 center,reticle;
    Vector2 previousMouse,mouseDown,panFrom,pivot;
    public float zoom=1;
    float wanted=1,velocity,openedAt,quietUntil,repeat,oldTime,pressList,scrollY;
    bool wasVisible,enabledInput,pressed,dragging,rail,touchScroll;
    CursorLockMode oldLock;
    public bool padMode,browseList;
    public bool showPath{get{return trace.Value;}set{trace.Value=value;}}
    bool largePhoto;
    float closedAt=-1;
    public int row;
    int heldDir,menuIndex,menuTop;
    Vector2 pickerPointer;
    public Pin detail;
    public readonly List<Pin> options=new List<Pin>();
    bool modal {get{return editing || finding || detail!=null || options.Count>0;}}
    InControl.InputDevice device {get{return InControl.InputManager.IsSetup?InControl.InputManager.ActiveDevice:null;}}
    bool Down(Key key){
        var d=device;if(d==null)return false;var b=d.GetControl(key);return b!=null && b.WasPressed;
    }
    bool Held(Key key){
        var d=device;if(d==null)return false;var b=d.GetControl(key);return b!=null && b.IsPressed;
    }
    static bool Press(KeyCode k){return k!=KeyCode.None && Input.GetKeyDown(k);}
    int mapInputFrame=-1;
    // PlayMaker may run before or after Update. Disabling the action set doesn't
    // clear a press already sampled by InControl. Only arbitrate input here:
    // never change inventory flags, pause state or the game's bindings.
    static bool AllowInventoryInput(){
        var a=inst;
        if(!a || !a.isActiveAndEnabled)return true;
        if(a.opened || a.mapInputFrame==Time.frameCount)return false;
        return !a.ClaimMapPress();
    }
    bool ClaimMapPress(){
        if(!Press(openKey.Value) && !(tap.Value && Down(Key.LeftBumper)))return false;
        if(!Application.isFocused || native==null || settings || !Ready())return false;
        mapInputFrame=Time.frameCount;
        return true;
    }
    bool Ready(){return !transit && Playing && !gm.isPaused && Time.timeScale>0 && !pd.isInventoryOpen && pd.health>0 && hero.CanInput() && !ToolItemManager.IsInCutscene;}
    void LateUpdate(){
        if(!opened||!Application.isFocused)return;
        if(Cursor.lockState!=CursorLockMode.None)Cursor.lockState=CursorLockMode.None;
        if(settings){Cursor.visible=true;return;}
        PreparePointer();
        bool showSystem=!padMode&&!MouseArt();
        if(Cursor.visible!=showSystem)Cursor.visible=showSystem;
    }
    public void Open(bool controller){
        if(opened || !Ready() || native==null || settings)return;
        if(audit)ReadScore();
        oldTime=Time.timeScale;wasVisible=Cursor.visible;oldLock=Cursor.lockState;
        var inputs=InputHandler.Instance.inputActions;
        enabledInput=inputs.Enabled;
        inputs.Enabled=false;Time.timeScale=0;opened=true;openedAt=now;
        padMode=controller;browseList=false;previousMouse=mouse;mouseSettle=now+.28f;
        reticle=zone.center;pivot=reticle;lastFocus=null;PreparePointer();
        wanted=zoom=1;velocity=0;pressed=dragging=rail=touchScroll=false;options.Clear();detail=null;
        quietUntil=now+.15f;heldDir=0;arrival.Reset();BuildMap();Locate();
        center=located?player:new Vector2(2600,2180);
        ScanFull();Paint();
        if(ExploreView && !CanShow(playerArea))Say("当前房间未显示 · F1 顶部可选全图");
        Milestone(ref mapOpenedSeen,"map_opened");
    }
    public void Close(){
        if(!opened)return;
        mapInputFrame=Time.frameCount;
        if(viaScore)RestoreScoreView();
        EndNaming();scorePanel=scoreQuick=viaScore=false;editing=false;EndFind();highlight=null;ReleaseGallery();
        opened=false;closedAt=now;largePhoto=false;detail=null;options.Clear();pressed=false;browseList=false;
        Time.timeScale=oldTime;scanAt=Mathf.Min(scanAt,now+.28f);
        if(InputHandler.Instance && InputHandler.Instance.inputActions!=null)InputHandler.Instance.inputActions.Enabled=enabledInput;
        Cursor.lockState=oldLock;Cursor.visible=wasVisible;
        quietUntil=now+.18f;startedQuick=-1;Save();
    }
    void Back(){
        if(largePhoto)largePhoto=false;
        else if(options.Count>0)options.Clear();
        else if(finding)ExitSearch();
        else if(detail!=null){detail=null;if(returnFind)BeginFind(false);}
        else if(highlight!=null)highlight=null;
        else if(browseList)browseList=false;
        else Close();
    }
    const int RowH=FilterBook.LineHeight;
    float grabY,mouseSettle;
    float MaxY {get{return Mathf.Max(0,indexBook.height-sidebar.height);}}
    void SelectRow(int index){
        row=Mathf.Clamp(index,0,groups.Count-1);
        if(groups.Count==0)return;
        scrollY=indexBook.Reveal(row,scrollY,sidebar.height,false);
    }
    void JumpSection(int dir){
        if(groups.Count==0)return;
        row=indexBook.Jump(row,dir);
        scrollY=indexBook.Reveal(row,scrollY,sidebar.height,true);
    }
    void Toggle(int i){
        if(audit){FixedHint();return;}
        if(i<0 || i>=groups.Count)return;string k=groups[i];filters[k]=!filters[k];Changed();
    }
    void AllSwitch(){
        PreviewChecks(!FilterBook.Full(groups,filters));
    }
    Vector2 Within(Vector2 pt){
        var z=zone;return new Vector2(Mathf.Clamp(pt.x,z.x+3,z.xMax-3),Mathf.Clamp(pt.y,z.y+3,z.yMax-3));
    }
    Vector2 ToScreen(Vector2 pt){return (pt-center)*zoom+zone.center;}
    Vector2 OnChart(Vector2 pt){return center+(pt-zone.center)/zoom;}
    void ScaleAt(Vector2 xy,float logStep){
        if((wanted-zoom)*logStep<0){wanted=zoom;velocity=0;}
        pivot=xy;wanted=Mathf.Clamp(wanted*Mathf.Exp(logStep),.17f,4.6f);
    }
    public void Animate(float dt){
        if(Mathf.Abs(wanted-zoom)<.00001f){velocity=0;zoom=wanted;return;}
        var lockPoint=OnChart(pivot);
        float diff=Mathf.Log(zoom/wanted),k=velocity+30*diff;
        float tail=Mathf.Exp(-30*dt),next=(diff+k*dt)*tail;
        velocity=(velocity-30*k*dt)*tail;
        zoom=Mathf.Abs(next)<.00016f || diff*next<=0?wanted:wanted*Mathf.Exp(next);
        center=lockPoint-(pivot-zone.center)/zoom;
    }
    public void Choose(Vector2 xy){PickDisplayed(xy);}
    void Show(Pin p){returnFind=false;wideGuide=false;options.Clear();detail=p;wanted=zoom;velocity=0;
        matterReport=MarkId(p)=="479119"?ReadExhibits():null;
        OpenGallery(p);}
    void MarkTarget(){
        var fromTask=returnFind && taskDesk && cursorIndex>=0 && cursorIndex<hits.Count?hits[cursorIndex]:null;
        returnFind=false;highlight=null;
        if(fromTask!=null && fromTask.point==detail){
            if(profile.wish!=fromTask.id){StopWatch();profile.wish=fromTask.id;profile.goal=null;target=null;}
            ChooseQuestRoute(detail);
        }else if(Watching && markedQuest.Contains(detail))ChooseQuestRoute(detail);
        else Objective(target==detail?null:detail);
        detail=null;
    }
    Pin pressedPin,pressedMapPin;
    int pressedRow;
    FilterBook.Section pressedHeader;
    void ToggleSection(FilterBook.Section section){
        if(section==null)return;
        if(audit){FixedHint();return;}
        bool select=false;
        for(int i=section.start;i<section.start+section.n;i++)if(!filters[groups[i]]){select=true;break;}
        for(int i=section.start;i<section.start+section.n;i++)filters[groups[i]]=select;
        Changed();
        Say(section.title+(select?" · 已全选":" · 已取消整组"));
    }
    bool cancelledClick;
    bool SameButton(Rect box,Vector2 pt){return box.Contains(mouseDown) && box.Contains(pt);}
    CardAction pressedAction;
    bool fromList;
    CardAction DetailAt(Vector2 at){
        return new CardLayout(panel).Hit(at,detail.Service,HasGallery,textZone,pageCount>1);
    }
    public void Pointer(Vector2 m,bool down,bool holding,bool up,float wheel){
        var side=sidebar;
        int optionUnderMouse=-1;
        if(options.Count>0 && !padMode && (down || wheel!=0 || Dist(m,pickerPointer)>1f)){
            optionUnderMouse=CardLayout.Row(choiceBox,m,menuTop,options.Count);
            if(optionUnderMouse>=0 && (down || wheel==0 || options.Count>8))menuIndex=optionUnderMouse;
            pickerPointer=m;
        }
        if(wheel!=0){
            if(pressed)cancelledClick=true;
            if(options.Count>0)MarkLayout.ScrollPicker(ref menuTop,ref menuIndex,options.Count,optionUnderMouse,wheel>0?-1:1);
            else if(detail==null && side.Contains(m))scrollY=Mathf.Clamp(scrollY-wheel*95,0,MaxY);
            else if(!modal && zone.Contains(m))ScaleAt(m,Mathf.Clamp(wheel,-5,5)*.113f);
        }
        if(down){
            cancelledClick=wheel!=0;
            pressedRow=!modal && side.Contains(m)?indexBook.RowAt(m.y-side.y+scrollY):-1;
            pressedHeader=!modal && side.Contains(m)?indexBook.HeaderAt(m.y-side.y+scrollY):null;
            pressedMapPin=!modal && zone.Contains(m)?MapPointAt(m):null;
            fromList=options.Count>0;
            if(fromList){
                int choice=CardLayout.Row(choiceBox,m,menuTop,options.Count);
                pressedPin=choice<0?null:options[choice];
            }else{
                pressedPin=detail;
                pressedAction=detail==null?CardAction.None:DetailAt(m);
            }
            pressed=true;mouseDown=m;panFrom=center;pressList=scrollY;dragging=false;
            rail=!modal && side.Contains(m) && m.x>side.xMax-18;
            if(rail){
                float h=side.height*side.height/(side.height+MaxY);
                float offset=m.y-side.y-(side.height-h)*(scrollY/Mathf.Max(1,MaxY));
                grabY=offset>=0 && offset<h?offset:h*.5f;
            }
            touchScroll=!modal && side.Contains(m);
            if(!modal && zone.Contains(m)){velocity=0;wanted=zoom;}
        }
        if(!pressed)return;
        if(Dist(mouseDown,m)>25)dragging=true;
        if(rail)scrollY=Mathf.Clamp((m.y-side.y-grabY)*(side.height+MaxY)/side.height,0,MaxY);
        else if(dragging && !modal){
            if(touchScroll)scrollY=Mathf.Clamp(pressList+mouseDown.y-m.y,0,MaxY);
            else if(zone.Contains(mouseDown))center=panFrom+(mouseDown-m)/zoom;
        }
        if(up || !holding){
            bool click=up&&!dragging&&!rail&&!cancelledClick;pressed=rail=touchScroll=dragging=false;
            var started=pressedPin;pressedPin=null;
            if(!click || fromList!=(options.Count>0))return;
            if(fromList){
                var win=choiceBox;
                if(!win.Contains(m)){if(!win.Contains(mouseDown))Back();return;}
                int index=CardLayout.Row(win,m,menuTop,options.Count);
                if(index>=0 && options[index]==started)Show(started);
                return;
            }
            if(detail!=started)return;
            if(detail!=null){
                var action=DetailAt(m);
                if(action!=pressedAction)return;
                switch(action){
                    case CardAction.Close: Back();break;
                    case CardAction.Teleport: Go(detail);break;
                    case CardAction.Mark: Manual(detail);break;
                    case CardAction.Route: MarkTarget();break;
                    case CardAction.Zoom: ZoomCard();break;
                    case CardAction.Prev: TextPage(-1);break;
                    case CardAction.Next: TextPage(1);break;
                }
                return;
            }
            if(Watching && SameButton(marksButton,m)){ToggleMarks();return;}
            if(SameButton(miniButton,m)){ToggleMini();return;}
            if(SameButton(new Rect(W-96,15,78,52),m)){Close();return;}
            if(side.Contains(m)){
                if(pressedHeader!=null && pressList==scrollY && indexBook.HeaderAt(m.y-side.y+scrollY)==pressedHeader){
                    ToggleSection(pressedHeader);return;
                }
                int picked=indexBook.RowAt(m.y-side.y+scrollY);
                if(picked>=0 && picked==pressedRow && pressList==scrollY){row=picked;Toggle(picked);}
            }
            else if((audit || peeking) && SameButton(restoreButton,m))RestoreChecks();
            else if(audit && SameButton(new Rect(24,142,322,45),m))ScoreMenu();
            else if(SameButton(new Rect(24,142,124,45),m))AllSwitch();
            else if(SameButton(new Rect(151,142,195,45),m))ToggleHidden();
            else if(SameButton(new Rect(194,H-95,154,58),m))showPath=!showPath;
            else if(SameButton(new Rect(W-256,15,146,52),m) && located){center=player;reticle=zone.center;}
            else if(SameButton(zone,m) && MapPointAt(m)==pressedMapPin)Choose(m);
        }
    }
    void ZoomCard(){
        if(HasGallery)largePhoto=!largePhoto;
    }
    void MoveIndex(int dir){
        if(options.Count>0){
            MarkLayout.ScrollPicker(ref menuTop,ref menuIndex,options.Count,-1,dir);
            pickerPointer=mouse;
        }else SelectRow(row+dir);
    }
    Vector2 Stick(bool right){
        var d=device;if(d==null)return Vector2.zero;
        var a=right?d.RightStick:d.LeftStick;
        Vector2 v=new Vector2(a.X,-a.Y);return v.magnitude<=.23f?Vector2.zero:v;
    }
    float startedQuick=-1f;
    bool benchNoticeSeen;
    void RequestMap(bool controller){
        Milestone(ref openRequestedSeen,"open_requested");
        Open(controller);
        if(opened)return;
        Milestone(ref blockedSeen,"open_blocked");
        // Leave the game's rest state and inventory input intact. Only explain a rejected request.
        if(!Playing || settings || transit || pd.isInventoryOpen || gm.isPaused || pd.health<=0)return;
        if(pd.atBench){
            Milestone(ref benchNoticeSeen,"bench_blocked");
            Say("正在长椅上休息，请起身后再打开地图");
        }else if(!hero.CanInput() || ToolItemManager.IsInCutscene){
            Say("请等角色可以自由行动后再打开地图");
        }
    }
    void Controls(){
        if(opened)scrollY=Mathf.Clamp(scrollY,0,MaxY);
        if(now<quietUntil){
            // A repeat during debounce belongs to the map even though it won't reopen it.
            if(!opened)ClaimMapPress();
            return;
        }
        if(!opened){
            if(Press(captureKey.Value) && target!=null && hero.CanInput()){
                if(target.room.s!=here)Say("到目标所在房间后可以保存定位图");
                else StartCoroutine(Capture(target));
            }
            if(Press(miniKey.Value))mini.Value=!mini.Value;
            bool key=Press(openKey.Value);
            bool lb=Down(Key.LeftBumper);
            var a=InputHandler.Instance.inputActions;
            bool combo=a.QuickMap.IsPressed && (chord.Value==Chord.跳跃?a.Jump.WasPressed:chord.Value==Chord.攻击?a.Attack.WasPressed:chord.Value==Chord.冲刺?a.Dash.WasPressed:a.QuickCast.WasPressed);
            if(!a.QuickMap.IsPressed)startedQuick=-1;
            if(a.QuickMap.WasPressed)startedQuick=now;
            bool longPress=holdQuick.Value && a.QuickMap.IsPressed && startedQuick>=0 && now-startedQuick>=holdTime.Value;
            if(key || (tap.Value && lb) || combo || longPress){
                startedQuick=-1;
                RequestMap(!key);
            }
            return;
        }
        float dt=Mathf.Min(.05f,Time.unscaledDeltaTime);
        var m=mouse;var left=Stick(false);var right=Stick(true);
        bool down=Input.GetMouseButtonDown(0),held=Input.GetMouseButton(0),up=Input.GetMouseButtonUp(0);
        float wheel=Input.mouseScrollDelta.y;
        bool hand=MiniPad() || left!=Vector2.zero || right!=Vector2.zero || Down(Key.Action1)||Down(Key.Action2)||Down(Key.Action3)||Down(Key.Action4)||Down(Key.LeftBumper)||Down(Key.RightBumper)||Down(Key.LeftStickButton)||Down(Key.RightStickButton)||Down(Key.DPadUp)||Down(Key.DPadDown)||Down(Key.DPadRight)||Down(Key.DPadLeft)||Held(Key.LeftTrigger)||Held(Key.RightTrigger);
        bool mouseAction=down || held || up || wheel!=0 || Input.GetMouseButtonDown(1);
        // Ignore cursor warps while Unity releases mouse capture. Actual clicks and wheel are immediate.
        if(mouseAction){
            padMode=false;previousMouse=m;mouseSettle=0;
            if(!modal && (down || wheel!=0))browseList=false;
        }else if(hand){
            mouseSettle=now+.13f;
            if(!padMode){
                var focus=highlight!=null && Permitted(highlight)?ToScreen(highlight.xy):new Vector2(-1,-1);
                reticle=zone.Contains(focus)?focus:zone.Contains(m)?m:zone.center;
            }
            padMode=true;previousMouse=m;
        }else if(now<mouseSettle){previousMouse=m;}
        else if(Dist(m,previousMouse)>(padMode?25:5)){
            previousMouse=m;
            // A moving cursor must not cancel RB/Tab navigation between two button presses.
            padMode=false;
        }
        if(editing){ReadSetsInput(m,down,wheel);return;}
        if(!modal && (Press(KeyCode.V)||(!browseList&&Down(Key.DPadDown))||down&&schemeKey.Contains(m))){SetMenu();return;}
        if(finding){ReadFind(m,left,down,wheel);return;}
        if(!modal && (Press(KeyCode.Q) || (!browseList && Down(Key.DPadRight)) || (down && taskButton.Contains(m)))){BeginTasks();return;}
        if(!modal && (Press(KeyCode.F) || (!browseList && Down(Key.DPadUp)) || (down && findButton.Contains(m)))){BeginFind(true);return;}
        if(Press(openKey.Value) || (tap.Value && Down(Key.LeftBumper))){Close();return;}
        if(Press(KeyCode.Escape)||Input.GetMouseButtonDown(1)||Down(Key.Action2)||Down(Key.Start)){Back();return;}
        if(Press(miniKey.Value) || (!modal && MiniPad())){ToggleMini();return;}
        bool ok=Down(Key.Action1)||Press(KeyCode.Return);
        if(largePhoto){ReadLargePhoto(m,down,ok,wheel);return;}
        if(detail!=null){
            if(!ReadGuideWheel(m,wheel))PageTurn(wheel);
            if(Down(Key.RightBumper)||Press(KeyCode.C))Manual(detail);
            if(Down(Key.Action3)||Press(KeyCode.N)){MarkTarget();return;}
            if(Down(Key.Action4)||Press(KeyCode.T)){Go(detail);return;}
            if(ok)ZoomCard();
        }else{
            if(options.Count==0){
                if(Watching && (Press(KeyCode.J) || (!browseList && Down(Key.DPadLeft)))){ToggleMarks();return;}
                if((target!=null || Watching) && (Press(KeyCode.N)||Down(Key.DPadLeft)&&!browseList)){
                    if(Watching && target!=null)ChooseQuestRoute(target);
                    else Objective(null);
                    return;
                }
                if(Press(KeyCode.Tab)||Down(Key.RightBumper)){
                    browseList=!browseList;
                    if(browseList)SelectRow(indexBook.VisibleRow(row,scrollY,sidebar.height));
                }
                if(Press(hideKey.Value)||Down(Key.LeftStickButton))ToggleHidden();
                if(Press(pathKey.Value)||Down(Key.Action4))showPath=!showPath;
                if(Press(allKey.Value)||Down(Key.Action3)){if(audit){ScoreMenu();return;}AllSwitch();}
                else if((audit || peeking) && Press(KeyCode.R))RestoreChecks();
                if(Down(Key.RightStickButton)||Press(KeyCode.Space)){highlight=null;center=player;reticle=zone.center;}
            }
            if(options.Count==0 && browseList){
                if(Down(Key.RightTrigger) || (Press(KeyCode.Return) && (Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)))){
                    ToggleSection(indexBook.SectionOf(row));return;
                }
                if(Press(KeyCode.RightArrow)||Down(Key.DPadRight))JumpSection(1);
                else if(Press(KeyCode.LeftArrow)||Down(Key.DPadLeft))JumpSection(-1);
                else if(Press(KeyCode.PageDown))SelectRow(row+Mathf.FloorToInt(sidebar.height/RowH));
                else if(Press(KeyCode.PageUp))SelectRow(row-Mathf.FloorToInt(sidebar.height/RowH));
            }
            if(options.Count>0 || browseList){
                int sign=Held(Key.DPadUp)||left.y<-.45f||Input.GetKey(KeyCode.UpArrow)?-1:Held(Key.DPadDown)||left.y>.45f||Input.GetKey(KeyCode.DownArrow)?1:0;
                if(sign!=0 && (sign!=heldDir||now>=repeat)){MoveIndex(sign);repeat=now+(sign!=heldDir?.27f:.079f);}
                heldDir=sign;
                if(ok){if(options.Count>0)Show(options[menuIndex]);else Toggle(row);return;}
            }else if(padMode){
                // Retain full pan speed and make small deflections less abrupt.
                float amount=Mathf.Clamp01((left.magnitude-.23f)/.77f);
                var move=left.normalized*(dt*610f*(amount*(.41f+.59f*amount)));
                var raw=reticle+move;reticle=Within(raw);
                center+=(raw-reticle)/zoom+new Vector2(MapControls.Axis(right.x,dt,zoom,viewPan.Value),MapControls.Axis(right.y,dt,zoom,viewPan.Value));
                int dir=(Held(Key.RightTrigger)?1:0)-(Held(Key.LeftTrigger)?1:0);
                if(dir!=0)ScaleAt(reticle,dt*dir*1.63f);
                if(ok){Choose(reticle);return;}
            }
        }
        Pointer(m,down,held,up,wheel);
        if(!modal && !pressed)Animate(dt);
        center.x=Mathf.Clamp(center.x,0,Width);center.y=Mathf.Clamp(center.y,0,Height);
    }
}
}
