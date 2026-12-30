using UnityEngine;

namespace Loom {
    internal enum CardAction {None,Close,Mark,Route,Teleport,Zoom,Prev,Next}
    // Drawing and hit-testing intentionally use exactly the same rectangles.
    internal struct CardLayout {
        internal readonly Rect box,close,mark,route,teleport,picture;
        internal CardLayout(Rect panel){
            box=panel;
            float x=panel.x+20,w=panel.width-40,b=panel.yMax;
            close=new Rect(panel.xMax-55,panel.y+10,42,46);
            picture=new Rect(x,panel.y+96,w,201);
            mark=new Rect(x,b-119,198,46);
            route=new Rect(x+211,b-119,203,46);
            teleport=new Rect(x,b-64,w,46);
        }
        internal CardAction Hit(Vector2 at,bool service,bool gallery,Rect prose,bool pages){
            if(!box.Contains(at)||close.Contains(at))return CardAction.Close;
            if(service&&teleport.Contains(at))return CardAction.Teleport;
            if(mark.Contains(at))return CardAction.Mark;
            if(route.Contains(at))return CardAction.Route;
            if(gallery&&picture.Contains(at))return CardAction.Zoom;
            if(pages&&prose.Contains(at))return at.x<box.center.x?CardAction.Prev:CardAction.Next;
            return CardAction.None;
        }
        internal static Rect Option(Rect menu,int row){
            return new Rect(menu.x+12,menu.y+63+45*row,menu.width-24,43);
        }
        internal static int Row(Rect menu,Vector2 at,int top,int count){
            if(!menu.Contains(at))return -1;
            int row=Mathf.FloorToInt((at.y-menu.y-63)/45);
            return row>=0&&row<8&&top+row<count&&Option(menu,row).Contains(at)?top+row:-1;
        }
    }
}
