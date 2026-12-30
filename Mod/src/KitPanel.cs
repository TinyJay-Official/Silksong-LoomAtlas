using System;
using UnityEngine;
using Key=InControl.InputControlType;
namespace Loom {
public sealed partial class Atlas {
    // Focus follows the quest and tool IDs. A count change can complete a row or reorder the list
    // between a pointer-down and release. Never reuse an old numeric index for a different tool.
    string kitWish,kitTool,returnKitWish,returnKitTool;
    int kitAxis;
    Vector2 kitCenter,kitReticle;
    float kitZoom;
    static bool HasKit(Wish row){
        return row!=null && row.kit!=null && !row.ready && row.point==null;
    }
    bool PanelAt(int i){return TaskPage && i>=0 && i<hits.Count && HasKit(hits[i]);}
    void LeaveKit(){
        kitWish=kitTool=null;kitAxis=0;findAxis=0;query.ResetRepeat();
    }
    void SelectKit(int i,string key){
        if(!PanelAt(i))return;
        var w=hits[i];var kit=w.kit;
        SelectHit(i);findKeyboard=true;findPress=new FindPress();
        var first=kit.FirstLine();
        if(first<0){LeaveKit();return;}
        kitWish=w.id;
        int y,x;
        kitTool=LocateTool(kit,key,out y,out x)?key:kit.Get(first,0).method.key;
        kitAxis=0;findAxis=0;query.ResetRepeat();
    }
    static bool LocateTool(QuestKit kit,string key,out int y,out int x){
        y=x=-1;
        if(key==null)return false;
        for(int i=0;i<kit.lines.Length;i++){
            var line=kit.lines[i];if(line.Done || line.cells==null)continue;
            for(int col=0;col<line.cells.Length;col++)
                if(line.cells[col].method.key==key){y=i;x=col;return true;}
        }
        return false;
    }
    void ReconcileKit(){
        if(kitWish==null)return;
        if(!PanelAt(cursorIndex) || hits[cursorIndex].id!=kitWish){LeaveKit();findPress=new FindPress();return;}
        int y,x;
        if(!LocateTool(hits[cursorIndex].kit,kitTool,out y,out x))SelectKit(cursorIndex,null);
    }
    void ResumeKit(){
        if(returnKitWish==null)return;
        string id=returnKitWish,key=returnKitTool;returnKitWish=returnKitTool=null;
        if(!TaskPage)return;
        center=kitCenter;reticle=kitReticle;zoom=wanted=kitZoom;
        int at=hits.FindIndex(w=>w.id==id);
        if(at<0)return;
        SelectHit(at);
        if(PanelAt(at))SelectKit(at,key);
    }
    void InspectTool(int index,string key){
        if(!PanelAt(index))return;
        var w=hits[index];int y,x;
        if(!LocateTool(w.kit,key,out y,out x))return;
        var c=w.kit.Get(y,x);if(c==null)return;
        SelectKit(index,key);
        if(c.owned || c.retired || !c.known)return;
        var p=SourceFor(c.method);
        if(p==null)return; // The panel explains restricted exploration or unavailable source.
        kitCenter=center;kitReticle=reticle;kitZoom=zoom;
        EndFind();returnKitWish=w.id;returnKitTool=key;
        browseList=false;center=p.xy;zoom=wanted=Mathf.Clamp(zoom,1.2f,2.9f);
        reticle=zone.center;Show(p);returnFind=true;
    }
    // All hitboxes and drawing use the same logical 411 px column, scaled by the map UI.
    Vector2 KitOrigin {get{var r=book;return new Vector2(r.xMax+15,r.y);}}
    static float LineY(QuestKit k,int row){return k.lines.Length==1?208:121+134*row;}
    static Rect ToolCell(QuestKit kit,int row,int col){
        int n=kit.lines[row].cells.Length;
        float width=371f/n;
        return new Rect(20+width*col+1,LineY(kit,row)+32,width-2,n==1?94:92);
    }
    static string ToolAt(QuestKit k,Vector2 local){
        for(int i=0;i<k.lines.Length;i++){
            var line=k.lines[i];
            if(line.Done || line.cells==null)continue;
            for(int j=0;j<line.cells.Length;j++)if(ToolCell(k,i,j).Contains(local))return line.cells[j].method.key;
        }
        return null;
    }
    void NavigateKit(int axis){
        if(!PanelAt(cursorIndex))return;
        var k=hits[cursorIndex].kit;int y,x;
        if(!LocateTool(k,kitTool,out y,out x)){SelectKit(cursorIndex,null);return;}
        if(axis==1 || axis==-1){
            var n=k.lines[y].cells.Length;x=(x+axis+n)%n;
        }else{
            y=k.MoveLine(y,axis);
            if(y<0){LeaveKit();return;}
            x=Math.Min(x,k.lines[y].cells.Length-1);
        }
        kitTool=k.Get(y,x).method.key;
    }
    bool ReadKit(Vector2 m,Vector2 stick,bool down,float wheel,bool composing){
        if(kitWish==null)return false;
        ReconcileKit();if(kitWish==null)return false;
        if(tap.Value && Down(Key.LeftBumper)){Close();return true;}
        bool enter=Press(KeyCode.Return)||Press(KeyCode.KeypadEnter);
        if(composing || wheel!=0 || down || Press(KeyCode.Backspace) || Press(KeyCode.Delete)
            || (!enter && !string.IsNullOrEmpty(Input.inputString)) || (!padMode && !findKeyboard && book.Contains(m))){
            LeaveKit();return false;
        }
        if(enter || Down(Key.Action1)){InspectTool(cursorIndex,kitTool);return true;}
        bool l=Press(KeyCode.LeftArrow),r=Press(KeyCode.RightArrow),u=Press(KeyCode.UpArrow),d=Press(KeyCode.DownArrow);
        if(l||r||u||d)padMode=false;
        int axis=u||Held(Key.DPadUp)||Input.GetKey(KeyCode.UpArrow)||stick.y<-.55f?-2:
            d||Held(Key.DPadDown)||Input.GetKey(KeyCode.DownArrow)||stick.y>.55f?2:
            l||Held(Key.DPadLeft)||Input.GetKey(KeyCode.LeftArrow)||stick.x<-.55f?-1:
            r||Held(Key.DPadRight)||Input.GetKey(KeyCode.RightArrow)||stick.x>.55f?1:0;
        if(axis!=0 && (kitAxis!=axis || now>=advance)){
            NavigateKit(axis);advance=now+(kitAxis==axis?.13f:.34f);findKeyboard=true;
        }
        kitAxis=axis;return true;
    }
    void DrawKit(Wish w,float x,float y){
        var k=w.kit;bool single=k.lines.Length==1;
        bool focus=kitWish==w.id;
        var rect=new Rect(x,y,411,single?533:684);
        Crest(rect,focus);
        Text(new Rect(x+23,y+14,259,37),ShortText(w.title,12),21,cream,TextAnchor.MiddleLeft,true);
        Text(new Rect(x+275,y+17,112,32),single?"采集方法":w.stepsMet+" / "+k.lines.Length+" 类已齐",15,aqua,TextAnchor.MiddleRight,true);
        Hair(x+21,y+58,369,bronze);
        Text(new Rect(x+23,y+68,365,single?124:48),w.advice,16,cream,TextAnchor.UpperLeft,false,true);
        string hovered=!padMode && !findKeyboard?ToolAt(k,mouse-new Vector2(x,y)):null;
        string selected=hovered??(focus?kitTool:null);
        int first=k.FirstLine();
        var item=first<0?null:k.Get(first,0);
        for(int i=0;i<k.lines.Length;i++){
            var row=k.lines[i];float top=y+LineY(k,i);
            Color heading=row.Done?fade:sun;
            RectFill(new Rect(x+20,top,371,29),Ghost(row.Done?line:bronze,row.Done?.15f:.26f));
            Gem(x+31,top+14,8,heading,!row.Done);
            Text(new Rect(x+44,top,181,29),row.recipe.name,16,heading,TextAnchor.MiddleLeft,!row.Done);
            Text(new Rect(x+220,top,161,29),row.quantity,15,row.Done?fade:aqua,TextAnchor.MiddleRight,!row.Done);
            for(int c=0;c<row.cells.Length;c++){
                var cell=row.cells[c];var m=cell.method;
                bool hot=!row.Done && selected==m.key;
                if(hot)item=cell;
                var box=ToolCell(k,i,c);box.position+=new Vector2(x,y);
                bool dim=row.Done || cell.retired;
                if(hot)Box(box,new Color(.16f,.145f,.205f,.99f),sun);
                else if(!dim)RectFill(box,Ghost(cell.owned?aqua:line,cell.owned?.09f:.065f));
                float mid=box.center.x;
                var artAt=new Vector2(single?box.x+51:mid,box.y+(single?47:25));
                string art;kitIcons.TryGetValue(m.key,out art);
                if(!DrawArt(art,artAt,single?60:40,dim))Gem(artAt.x,artAt.y,12,dim?slate:bronze,false);
                var nameBox=single?new Rect(box.x+102,box.y+11,240,33):new Rect(box.x,box.y+46,box.width,22);
                var label=single?new Rect(box.x+102,box.y+45,240,32):new Rect(box.x,box.y+67,box.width,22);
                TextAnchor align=single?TextAnchor.MiddleLeft:TextAnchor.MiddleCenter;
                Text(nameBox,m.name,single?18:14,dim?fade:hot?sun:cream,align,!dim && (hot||cell.owned));
                string state=row.Done?"已齐":cell.state;
                if(!dim && !cell.owned && cell.known && SourceFor(m)==null)state=ExploreView?"待探索":"暂无点位";
                if(single && m==QuestKit.Dice)state+="  ·  可选加成";
                Text(label,state,single?16:13,dim?slate:cell.owned?aqua:sun,align,hot);
            }
        }
        float fy=y+(single?348:529);
        Hair(x+21,fy,369,bronze);
        string tag,how;
        if(item==null){tag="材料已齐";how="等待游戏确认交付条件，查看任务日志中的下一步。";}
        else{
            var m=item.method;
            tag=(selected==null && !single?"建议  ·  ":"")+m.name;
            how=m==QuestKit.Phial && Feast(w.id) && item.owned?"用储液针管蓄满力，刺杀敌人。采样后敌人仍存活时，不会获得穿透的内脏。":m.how;
            if(item.retired){tag+="  ·  已归还";how="两项炼金委托均已完成，针管已归还。请改用长针或蜇刺碎片。";}
            else if(!item.known){tag+="  ·  等待背包同步";}
            else if(!item.owned){
                var src=SourceFor(m);
                if(src!=null)tag+="  ·  "+ShortText(Venue(src),10);
                else tag+=ExploreView?"  ·  获取地点尚未探索":"  ·  暂无可靠点位";
            }else tag+="  ·  已持有";
        }
        Text(new Rect(x+23,fy+7,365,26),tag,16,sun,TextAnchor.MiddleLeft,true);
        Text(new Rect(x+23,fy+38,365,65),how,15,cream,TextAnchor.UpperLeft,false,true);
        float footer=rect.yMax-48;
        bool canOpen=item!=null && !item.owned && !item.retired && item.known && SourceFor(item.method)!=null;
        string controls=first<0?"以游戏任务日志为准":focus?
            (padMode?"方向键选择    "+(canOpen?"A 查看来源    ":"")+"B 返回":"方向键选择   "+(canOpen?"回车查看来源   ":"")+"Esc 返回"):
            (padMode?(single?"A 选择工具":"A 选择工具    已持有的工具排在前面"):
                single && !canOpen?"进度随游戏更新":"点击未持有的工具，查看获取地点");
        Text(new Rect(x+15,footer,381,30),controls,15,focus?sun:aqua,TextAnchor.MiddleCenter,true);
    }
}
}
