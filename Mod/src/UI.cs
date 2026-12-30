using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Loom {
public sealed partial class Atlas {
    bool wideGuide;
    Texture2D guideImage;
    void OnGUI(){
        if(Event.current.type!=EventType.Repaint || !Playing || profile==null || forms.Count<20)return;
        bool big=opened || (!transit && !settings && now-closedAt<.12f);
        if(!big && (settings || gm.isPaused || pd.isInventoryOpen))return;
        if(!big && !mini.Value && target==null && now>=until)return;
        var old=GUI.matrix;var col=GUI.color;int depth=GUI.depth;
        try{
            Pattern();GUI.depth=5;GUI.matrix=Matrix4x4.Scale(new Vector3(density,density,1));
            if(big){
                GUI.color=new Color(1,1,1,opened?Mathf.SmoothStep(0f,1f,(now-openedAt)/.15f):Mathf.SmoothStep(1f,0f,(now-closedAt)/.12f));
                RectFill(new Rect(0,0,W,H),ink);
                Tint(veil,new Rect(0,0,W,H),new Color(.55f,.54f,.69f,.9f));
                View(zone,center,zoom,false);Bar();Filters();
                if(editing)DrawSets();
                if(finding)DrawFind();
                if(options.Count>0)Picker();
                if(detail!=null)Card(detail);
                if(largePhoto)FullGallery();
                if(settings)RectFill(new Rect(0,0,W,H),new Color(0,0,0,.68f));
            }else{
                if(mini.Value && located){
                    float w=326*miniSize.Value,h=w*.65f;
                    bool right=corner.Value==Corner.右上||corner.Value==Corner.右下;
                    bool bottom=corner.Value==Corner.左下||corner.Value==Corner.右下;
                    var tile=new Rect(right?W-w-28:28,bottom?H-h-26:26,w,h);
                    GUI.color=new Color(1,1,1,alpha.Value);View(tile,player,miniZoom.Value*miniSize.Value,true);GUI.color=col;
                }
                if(target!=null && follow.Value && GuideMovement())WorldLine();
            }
            if(now<until && !settings && say!=null && !largePhoto && !finding && !editing){
                var toast=new Rect(W*.5f-258,H-129,516,42);Box(toast,ink,line);Text(toast,say,17,sun,TextAnchor.MiddleCenter);
            }
        }finally{GUI.matrix=old;GUI.color=col;GUI.depth=depth;}
    }
    Texture2D mist;
    Texture2D Mist(){
        if(mist)return mist;
        mist=new Texture2D(48,48,TextureFormat.RGBA32,false);
        for(int x=0;x<48;x++)for(int y=0;y<48;y++){
            float v=Mathf.Clamp01(1-Mathf.Sqrt((x-23.5f)*(x-23.5f)+(y-23.5f)*(y-23.5f))/24);
            mist.SetPixel(x,y,new Color(1,1,1,v*v));
        }mist.Apply(false,true);return mist;
    }
    void WorldLine(){
        if(!located || steps.Count==0 || !CanShow(playerArea))return;
        var cam=Camera.main;if(!cam)return;
        var dest=route.Count==0?new Vector2(target.x,target.y):new Vector2(route[0].x,route[0].y);
        var a=cam.WorldToScreenPoint(hero.transform.position);
        var b=cam.WorldToScreenPoint(new Vector3(dest.x,dest.y,hero.transform.position.z));
        var first=new Vector2(a.x,Screen.height-a.y)/density;
        var last=new Vector2(b.x,Screen.height-b.y)/density;
        var d=last-first;var length=Mathf.Min(d.magnitude,280);if(length<26)return;
        var dir=d.normalized;
        var normal=new Vector2(-dir.y,dir.x);
        var saved=GUI.color;
        for(float t=16+Mathf.Repeat(now*46,8);t<length;t+=8){
            var at=first+dir*t+normal*(Mathf.Sin((t-now*62)*.058f)*4);
            float power=Mathf.SmoothStep(0,1,Mathf.Min((t-15)/48,(length-t)/36));
            var r=10+5*Mathf.Sin(t*.077f+now);
            GUI.color=new Color(.34f,1,.83f,power*.52f);GUI.DrawTexture(new Rect(at.x-r,at.y-r,2*r,2*r),Mist());
            GUI.color=new Color(.78f,1,.96f,power);GUI.DrawTexture(new Rect(at.x-4,at.y-4,8,8),Mist());
        }
        GUI.color=saved;
        var tip=first+dir*length;var side=new Vector2(-dir.y,dir.x);
        Line(tip,tip-dir*12+side*8,3,aqua);Line(tip,tip-dir*12-side*8,3,aqua);
    }
    void View(Rect frame,Vector2 at,float z,bool small){
        if(pendingPaint || !canvas || !canvas.IsCreated())Paint();
        else EnsureArt();
        Box(frame,ink,line);
        var clip=ClipMap(frame);
        GUI.BeginGroup(clip);
        try{
            var origin=clip.size*.5f-at*z;var bounds=new Rect(0,0,clip.width,clip.height);
            GUI.DrawTexture(new Rect(origin.x,origin.y,Width*z,Height*z),canvas);
            foreach(var f in extra){
                if(!f.seen)continue;
                var size=f.size*z;var box=new Rect(origin+f.mid*z-size*.5f,size);
                if(!bounds.Overlaps(box))continue;
                Box(box,pane,line);
                if(Event.current.type==EventType.Repaint && (f.name==SummitRoom || f.name==CentipedeRoom))DrawSupplement(f.name,box);
                if(!small && z>.35f)Text(new Rect(box.x-6,box.y-28,box.width+12,24),f.label,15,sun,TextAnchor.MiddleCenter);
            }
            if(!small){
                foreach(var entry in labels){
                    if(!annotated.Contains(entry.Key))continue;
                    var p=origin+entry.Value*z;if(p.y<-20||p.x<-100||p.y>clip.height+20||p.x>clip.width+100)continue;
                    float tw=entry.Key.Length*17+26;
                    var pl=new Rect(p.x-tw*.5f,p.y-15,tw,30);
                    RectFill(pl,new Color(.03f,.06f,.1f,.82f));Text(pl,entry.Key,16,sun,TextAnchor.MiddleCenter,true);
                }
            }
            PathNode latest=TrailRecorder.LastDeath(profile.deaths);
            if(showPath){
                TrailMap(small,bounds,origin,z);
                foreach(var death in profile.deaths){
                    if(death==latest || !TrailRecorder.Valid(death)||!CanShow(death.area))continue;var p=origin+death.At*z;
                    if(!bounds.Contains(p))continue;Line(p-Vector2.one*6,p+Vector2.one*6,3,berry);Line(p+new Vector2(6,-6),p+new Vector2(-6,6),3,berry);
                }
            }
            if(located && target!=null && steps.Count>0 && CanShow(playerArea)){
                Vector2 prev=origin+player*z;
                int part=0;
                foreach(var node in steps){
                    var p=origin+node*z;var dir=(p-prev).normalized;float len=(p-prev).magnitude;
                    if(jumps.Contains(part++)){if(bounds.Contains(prev))Symbol("出入口",prev,small?14:23);prev=p;continue;}
                    if(Mathf.Max(prev.x,p.x)>=0 && Mathf.Max(prev.y,p.y)>=0 && Mathf.Min(prev.x,p.x)<=clip.width && Mathf.Min(prev.y,p.y)<=clip.height){
                        Line(prev,p,small?1:1.6f,new Color(.24f,.73f,.69f,.62f));
                        for(float t=Mathf.Repeat(now*35,24);t<len;t+=24){
                            var u=prev+dir*t;if(bounds.Contains(u))Line(u,prev+dir*Mathf.Min(len,t+11),small?2:3,aqua);
                        }
                    }
                    prev=p;
                }
            }
            var pointer=(padMode?reticle:mouse)-clip.position;
            LayoutPins(bounds,origin,z,small);
            int hit=-1,overlapping=0;
            Pin hover=!small&&!modal&&!browseList&&!dragging&&bounds.Contains(pointer)?PointAt(pointer,origin,z,out hit,out overlapping):null;
            if(!small && lastFocus!=hover){lastFocus=hover;selectedAt=now;}
            float basis=small?20:36;
            float compassSize=MapControls.BenchDiameter(basis,pinScale.Value,z);
            foreach(var group in layout.groups){
                var item=visible[layout.points[group.head].id];var pos=new Vector2(group.x,group.y);
                MapGlyph(item,pos,basis,compassSize);
                if(markedQuest.Contains(item)){
                    float radius=small?11:19;
                    bool selected=item==target || (watch!=null && watch.point==item);
                    Color tone=selected?sun:aqua;
                    Tint(Edge(),At(pos,radius*2),tone);
                    if(selected){
                        float outer=radius+(small?3:6);
                        Tint(Edge(),At(pos,outer*2),sun);
                        Gem(pos.x,pos.y+outer,small?6:10,sun,true);
                        Gem(pos.x-outer,pos.y,small?4:7,sun,true);
                        Gem(pos.x+outer,pos.y,small?4:7,sun,true);
                        radius=outer;
                    }
                    Gem(pos.x,pos.y-radius,selected?(small?8:13):(small?5:8),tone,true);
                }
                if(!small && group.count>1){
                    var countAt=pos+new Vector2(-12,-11);
                    Tint(Seal(),At(countAt,23),ink);Tint(Edge(),At(countAt,22),bronze);
                    Text(At(countAt,24),group.count>99?"99+":group.count.ToString(),group.count>9?11:14,sun,TextAnchor.MiddleCenter,true);
                }
                if(group.Indicator!=0)
                {
                    float factor=item.kind=="bench"||item.cat=="长椅"?compassSize/MapControls.Size(basis,pinScale.Value,true):1f;
                    Symbol(group.Indicator==1?"auto":"hand",pos+new Vector2(1,-1)*((small?6:10)*factor),(small?11:18)*factor);
                }
            }
            if(!small && highlight!=null && Permitted(highlight)){
                var h=origin+highlight.xy*z;
                if(bounds.Contains(h)){MapGlyph(highlight,h,basis,compassSize);if(highlight!=hover)Destination(h,68);}
            }
            if(target!=null && target!=highlight && target!=hover && allowed.Contains(target))Destination(origin+target.xy*z,small?37:68);
            if(located && CanShow(playerArea)){
                var p=origin+player*z;
                Symbol("hero",p,compassSize);
            }
            // The newest death has its own layer, even in unmapped rooms and with zero filters.
            if(latest!=null)DrawDeath(latest,origin+latest.At*z,bounds,small,origin+player*z,compassSize);
            if(!small && !modal && !browseList){
                bool heroAt=located&&CanShow(playerArea)&&Dist(pointer,origin+player*z)<=20;
                bool hot=hover!=null;
                Vector2 focus=hot?origin+hover.xy*z:pointer;
                DrawAim(pointer,hot,focus,heroAt,compassSize);
                if(hot && !heroAt && !settings && !dragging){
                    string text=(markedQuest.Contains(hover)?"任务 · ":"")+(overlapping>1?"重叠 "+overlapping+" 处  ·  ":"")+hover.text+(hover.locked?"  ·  未解锁":"");
                    float width=Mathf.Clamp(42+text.Length*17,152,Mathf.Min(420,bounds.width-14));
                    float tx=Mathf.Clamp(focus.x-width*.5f,6,bounds.width-width-6);
                    float ty=focus.y>115?focus.y-109:focus.y+62;
                    var r=new Rect(tx,ty,width,42);
                    RectFill(r,Ghost(ink,.95f));Hair(tx,ty,width,bronze);Hair(tx,ty+42,width,bronze);
                    Text(r,text,17,cream,TextAnchor.MiddleCenter);
                }
            }
        }finally{GUI.EndGroup();}
        FrameMap(frame,small);
    }
    void MiniSwitch(){
        Rect r=miniButton;bool on=mini.Value;
        string labelText="小地图 "+(on?"开":"关");
        if(!padMode){Tag(r,labelText+"  "+miniKey.Value.ToString(),on);return;}
        // Draw the two overlapping windows even if the font lacks the View glyph.
        Tag(r,"",on);
        Color tint=on?sun:cream;
        Text(new Rect(r.x+18,r.y,87,r.height),labelText,17,tint,TextAnchor.MiddleCenter,on);
        float x=r.x+106,y=r.center.y-8;
        RectFill(new Rect(x,y,14,2),tint);RectFill(new Rect(x,y,2,11),tint);
        RectFill(new Rect(x+12,y,2,4),tint);RectFill(new Rect(x,y+10,4,2),tint);
        x+=5;y+=5;
        RectFill(new Rect(x,y,14,2),tint);RectFill(new Rect(x,y+10,14,2),tint);
        RectFill(new Rect(x,y,2,12),tint);RectFill(new Rect(x+12,y,2,12),tint);
    }
    void Bar(){
        Tint(petal,new Rect(17,7,83,15),silk);
        Text(new Rect(15,17,86,48),"织 途",24,cream,TextAnchor.MiddleCenter,true);
        Hair(20,65,74,bronze);
        Tag(findButton,padMode?"查找地点  ↑":"查找地点  F",finding && !TaskPage);
        Tag(taskButton,padMode?"任务追踪  →":"任务追踪  Q",TaskPage || Watching);
        Form hereForm;string region=playerArea!=null&&forms.TryGetValue(playerArea,out hereForm)&&hereForm.seen?hereForm.label:"尚未测绘";
        Text(new Rect(403,6,167,32),ShortText(region,8),18,cream,TextAnchor.MiddleLeft,true);
        Text(new Rect(403,37,167,27),ExploreView?"探索模式":"全图模式",15,fade);
        if(Watching)WatchBar();
        else if(target!=null){
            int n=(int)((W-1130)/16);
            Text(new Rect(581,6,W-1130,30),ShortText(allowed.Contains(target)?target.text:"目标已隐藏",n),16,aqua);
            Text(new Rect(581,36,W-1130,29),ShortText(steps.Count>0?nextGate:"暂无可见路线",n),15,fade);
        }
        MiniSwitch();
        Text(new Rect(W-380,15,99,52),zoom.ToString("0.00")+" ×",18,fade,TextAnchor.MiddleRight);
        Tag(new Rect(W-256,15,146,52),"定位角色   "+(padMode?"R3":"空格"));
        Tag(new Rect(W-96,15,78,52),"关闭");
        string note=modal?(padMode?"上下 选择    A 查看    B 返回":"上下 选择    回车 查看    Esc 返回"):
            (padMode?(browseList?"上下 选择    左右 切组    A 勾选    RT 整组    X 全选 / 全不选    RB 返回":"左摇杆 准星    右摇杆 移动    RT / LT 缩放    A 查看    RB 筛选    ↓ 方案    X 全选 / 全不选    LB 关闭"):
            browseList?"上下 选择    左右 切组    回车 勾选    Shift+回车 整组    "+allKey.Value+" 全选 / 全不选    Tab 返回地图":
            "滚轮 缩放或滚动筛选    拖动 平移    单击 查看    Tab 筛选    "+hideKey.Value+" 隐藏完成    "+pathKey.Value+" 轨迹    Esc 返回");
        if(modal && !editing && !finding && options.Count==0 && detail!=null){
            string zoomHint=HasGallery?(padMode?"A 放大   ↑ ↓ 切图    ":"单击放大   滚轮切图    "):"";
            string turn=pageCount>1?"← → 翻页    ":"";
            note=zoomHint+turn+(padMode?"RB 标记    X 引路":"C 标记    N 引路")+(CanTeleport(detail)?(padMode?"    Y 传送":"    T 传送"):"")+(padMode?"    B 返回":"    Esc 返回");
        }
        if(audit && !modal)note="固定方案  ·  全勾不保证 100%     "+(padMode?(browseList?"RB 返回地图":"X 缺项    ↓ 后按 RB 退出补漏    LB 关闭"):allKey.Value+" 缺项     R 退出补漏");
        if(artWork!=null && !modal)note="正在准备游戏图标，临时以菱形显示点位    ·    "+note;
        if(tips.Value && !finding && !editing)Text(new Rect(373,H-63,W-397,55),note,17,cream,TextAnchor.MiddleCenter);
    }
    Rect restoreButton {get{return new Rect(192,99,149,42);}}
    void Filters(){
        var left=new Rect(17,84,335,H-102);
        Crest(left,browseList);
        Text(new Rect(39,100,157,42),audit?"全收集补漏":"地图筛选",21,cream,TextAnchor.MiddleLeft,true);
        if(audit)Tag(restoreButton,padMode?"退出  ↓ RB":"退出补漏 R");else if(peeking)Tag(restoreButton,padMode?(browseList?"还原勾选":"还原  ↓ RB"):"还原勾选   R");
        else Text(new Rect(190,99,141,42),"已显示 "+visible.Count+" 处",16,fade,TextAnchor.MiddleRight);
        if(showCounts.Value){
            Text(new Rect(71,188,92,24),"分类",14,bronze);
            Text(new Rect(167,188,44,24),"图上",14,bronze,TextAnchor.MiddleRight);
            Text(new Rect(222,188,72,24),"完成 / 总计",13,bronze,TextAnchor.MiddleRight);
        }
        bool full=FilterBook.Full(groups,filters);
        if(audit)Tag(new Rect(24,142,322,45),ScoreText+"   ·   "+(padMode?"X":allKey.Value.ToString())+" 查看缺项",true);else{
        Tag(new Rect(24,142,124,45),(full?"全不选   ":"全选   ")+(padMode?"X":allKey.Value.ToString()),full);
        Tag(new Rect(151,142,195,45),"隐藏已完成   "+(padMode?"L3":hideKey.Value.ToString()),hide.Value);}
        var body=sidebar;GUI.BeginGroup(body);
        try{
            foreach(var g in indexBook.sections){
                float top=g.top-scrollY;
                if(top+FilterBook.Header<=0 || top>=body.height)continue;
                int active=0;
                for(int j=g.start;j<g.start+g.n;j++)if(CheckedGroup(groups[j]))active++;
                bool hotHeader=!audit&&!padMode&&body.Contains(mouse)&&mouse.x<body.xMax-18&&indexBook.HeaderAt(mouse.y-body.y+scrollY)==g;
                bool hotSection=!audit&&browseList&&indexBook.SectionOf(row)==g;
                if(hotHeader || hotSection)Tint(haze,new Rect(0,top,303,30),Ghost(sun,.2f));
                Gem(15,top+15,10,bronze,true);
                Text(new Rect(30,top,112,30),g.title,16,sun,TextAnchor.MiddleLeft,true);
                if(hotHeader || hotSection){
                    string action=active==g.n?"清空本组":"全选本组";
                    Text(new Rect(133,top,163,30),(hotHeader?"":padMode?"RT   ":"Shift+回车  ")+action,14,sun,TextAnchor.MiddleRight,true);
                }else{
                    Hair(133,top+15,audit?78:49,bronze);
                    Text(new Rect(177,top,119,30),(audit?"固定 ":active==g.n?"已全选 ":"整组选择 ")+active+"/"+g.n,14,active>0?sun:fade,TextAnchor.MiddleRight);
                }
            }
            int hovered=!padMode && sidebar.Contains(mouse)?indexBook.RowAt(mouse.y-sidebar.y+scrollY):-1;
            for(int i=0;i<groups.Count;i++){
                float y=indexBook.y[i]-scrollY;if(y+RowH<=0)continue;if(y>=body.height)break;
                string k=groups[i];bool on=CheckedGroup(k);
                bool hot=browseList && (padMode || hovered<0)?row==i:hovered==i;
                if(hot)FocusBand(new Rect(3,y,301,RowH),true,sun);
                else if(on)Tint(haze,new Rect(1,y,303,RowH),Ghost(silk,.092f));
                Symbol(k,new Vector2(26,y+RowH*.5f),28,!on);
                Text(new Rect(48,y,106,RowH),FilterBook.Label(k),17,on?cream:fade);
                if(showCounts.Value){
                    Text(new Rect(155,y,33,RowH),displayed[k].ToString(),14,on?aqua:fade,TextAnchor.MiddleRight);
                    Text(new Rect(189,y,77,RowH),cleared[k]+" / "+total[k],14,on?sun:fade,TextAnchor.MiddleRight);
                }
                Gem(284,y+RowH*.5f,22,on?sun:slate,false);
                if(on)Gem(284,y+RowH*.5f,12,cream,true);
            }
        }finally{GUI.EndGroup();}
        var thumb=body.height*body.height/(body.height+MaxY);
        RectFill(new Rect(body.xMax-8,body.y,1,body.height),slate);
        RectFill(new Rect(body.xMax-9,body.y+scrollY/Mathf.Max(1,MaxY)*(body.height-thumb),3,thumb),sun);
        Tag(schemeKey,"筛选方案   "+(padMode?"↓":"V"));
        Tag(new Rect(194,H-95,154,58),(showPath?"轨迹开   ":"轨迹关   ")+(padMode?"Y":pathKey.Value.ToString()),showPath);
    }
    static string ListPinTitle(Pin p){
        if(p.kind=="reward" && p.room.s=="Belltown" && p.key=="Heart Piece"){
            switch(p.source){
                case "Beastfly Hunt":return "面具碎片 · 残暴的兽蝇";
                case "Ant Trapper":return "面具碎片 · 隐秘猎手";
                case "Destroy Thread Cores":return "面具碎片 · 暗蚀之心";
            }
        }
        return p.text;
    }
    void Picker(){
        RectFill(zone,new Color(.02f,.03f,.05f,.6f));var r=choiceBox;
        Crest(r,true);
        int selected=menuIndex;
        Text(new Rect(r.x+20,r.y+6,121,50),"选择地点",20,sun,TextAnchor.MiddleLeft,true);
        Text(new Rect(r.x+135,r.y+6,r.width-250,50),padMode?"上下选择    A 详情    B 返回":"滚轮或 ↑↓ 选择   回车查看",15,cream,TextAnchor.MiddleCenter);
        Text(new Rect(r.xMax-105,r.y+6,84,50),(selected+1)+" / "+options.Count,17,sun,TextAnchor.MiddleRight,true);
        if(options.Count>8){
            RectFill(new Rect(r.xMax-9,r.y+63,1,358),slate);
            RectFill(new Rect(r.xMax-10,r.y+63+menuTop*358f/options.Count,3,8*358f/options.Count),sun);
        }
        for(int i=0;i<8 && i+menuTop<options.Count;i++){
            int j=i+menuTop;var p=options[j];var b=CardLayout.Option(r,i);
            bool focus=j==selected;
            if(focus)FocusBand(b,true,sun);Symbol(p,new Vector2(b.x+22,b.center.y),28,p.locked,false);
            bool task=p.cat=="任务" || p.cat=="主线任务";
            string title=ListPinTitle(p)+"  ·  "+Venue(p);
            if(!task)title+="  ("+Mathf.RoundToInt(p.x)+","+Mathf.RoundToInt(p.y)+")";
            Text(new Rect(b.x+46,b.y,b.width-137,43),title,15,cream,TextAnchor.MiddleLeft,focus);
            string status=task?StateText(p):p.Service?(p.locked?"未解锁":"已解锁"):p.done?"已收集":p.locked?"未解锁":profile.manual.Contains(p.id)?"手动完成":"";
            Text(new Rect(b.xMax-87,b.y,77,43),status,15,p.done?aqua:sun,TextAnchor.MiddleRight);
        }
    }
}
}
