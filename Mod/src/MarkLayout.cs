using System;
using System.Collections.Generic;
namespace Loom {
    // Group representatives remain anchored to original projected locations.
    // Both rendering and hit detection read this same table, including count badges.
    internal sealed class MarkLayout {
        internal struct Entry {internal int id,head,prev;internal float x,y;}
        internal struct Group {
            internal int head,tail,count,previous,cleared,hand;
            internal float x,y;
            // A mixed stack must never hide an unfinished member behind a tick.
            internal int Indicator {get{return count==0 || cleared+hand<count?0:hand==0?1:2;}}
        }
        // A stationary pointer must not override keyboard/gamepad focus. For long
        // menus the wheel scrolls the rows under the pointer, without wrapping.
        internal static void ScrollPicker(ref int top,ref int selected,int total,int hover,int step){
            if(total<=0 || step==0)return;
            if(hover>=0 && hover<total && total>8){
                int next=Math.Max(0,Math.Min(total-8,top+step));
                selected=hover+next-top;top=next;return;
            }
            selected=(selected+step+total)%total;
            if(selected<top)top=selected;
            if(selected>=top+8)top=selected-7;
        }
        internal readonly List<Entry> points=new List<Entry>();
        internal readonly List<Group> groups=new List<Group>();
        readonly Dictionary<long,int> grid=new Dictionary<long,int>();
        float stride;
        bool prepared,lastSmall;
        float left,top,width,height,scale;
        int length;
        List<int> cached;
        float lastX,lastY;
        int lastHit;
        internal void Invalidate(){prepared=false;cached=null;}
        internal bool Begin(bool small,float x,float y,float w,float h,float magnification,int n){
            if(prepared && lastSmall==small && x==left && y==top && width==w && height==h &&
               scale==magnification && length==n)return false;
            Reset(small);
            lastSmall=small;left=x;top=y;width=w;height=h;scale=magnification;length=n;prepared=true;
            return true;
        }
        internal int Resolve(float x,float y,List<int> results){
            if(cached==results && x==lastX && y==lastY)return lastHit;
            lastHit=Hit(x,y);
            Candidates(lastHit,x,y,results);
            lastX=x;lastY=y;cached=results;
            return lastHit;
        }
        static long Grid(int x,int y){return ((long)x<<32)|(uint)y;}
        internal void Reset(bool small){
            Invalidate();points.Clear();groups.Clear();grid.Clear();stride=small?15:25;
        }
        static float Squared(float x,float y){return x*x+y*y;}
        internal void Add(int index,float x,float y,bool done=false,bool manual=false){
            cached=null;
            int X=(int)Math.Floor(x/stride),Y=(int)Math.Floor(y/stride);
            int pick=-1;float best=stride*stride;
            for(int j=Y-1;j<=Y+1;j++)for(int i=X-1;i<=X+1;i++){
                int k;if(!grid.TryGetValue(Grid(i,j),out k))continue;
                while(k>=0){
                    Group g=groups[k];float d=Squared(g.x-x,g.y-y);
                    if(d<best){pick=k;best=d;}
                    k=g.previous;
                }
            }
            int current=points.Count;
            if(pick<0){
                long hash=Grid(X,Y);int prev;
                if(!grid.TryGetValue(hash,out prev))prev=-1;
                pick=groups.Count;
                groups.Add(new Group{head=current,x=x,y=y,tail=-1,count=0,previous=prev});
                grid[hash]=pick;
            }
            var group=groups[pick];
            points.Add(new Entry{id=index,x=x,y=y,head=pick,prev=group.tail});
            group.tail=current;group.count++;
            if(done)group.cleared++;
            else if(manual)group.hand++;
            groups[pick]=group;
        }
        internal int Hit(float x,float y){
            int pick=-1;float best=21*21+.001f;
            for(int i=0;i<groups.Count;i++){
                var g=groups[i];float dx=x-g.x,dy=y-g.y;
                float dist=Squared(dx,dy);
                if(g.count>1 && Squared(dx+12,dy+11)<=11.5f*11.5f)dist=Math.Min(dist,8*8);
                if(dist<=best){pick=i;best=dist;}
            }
            // An icon may be grouped up to 25 px from its original position.
            // Prefer the visible representative. Fall back to a member near the cursor.
            if(pick<0){
                best=144.001f;
                for(int i=0;i<groups.Count;i++){
                    var g=groups[i];if(g.count<2 || Squared(g.x-x,g.y-y)>1369)continue;
                    for(int k=g.tail;k>=0;k=points[k].prev){
                        var p=points[k];float d=Squared(p.x-x,p.y-y);
                        if(d<=best){pick=i;best=d;}
                    }
                }
            }
            return pick;
        }
        bool MemberHit(Group g,float x,float y){
            if(g.count<2 || Squared(g.x-x,g.y-y)>1369)return false;
            for(int k=g.tail;k>=0;k=points[k].prev){
                var p=points[k];if(Squared(p.x-x,p.y-y)<=144)return true;
            }
            return false;
        }
        internal void Candidates(int id,float x,float y,List<int> output){
            output.Clear();
            if(id<0||id>=groups.Count)return;
            var anchor=groups[id];Append(anchor,output);
            for(int i=0;i<groups.Count;i++){
                if(i==id)continue;var g=groups[i];
                if(Squared(g.x-x,g.y-y)<=441 || Squared(g.x-anchor.x,g.y-anchor.y)<841 || MemberHit(g,x,y))Append(g,output);
            }
        }
        void Append(Group g,List<int> output){
            int start=output.Count;
            for(int k=g.tail;k>=0;k=points[k].prev)output.Add(points[k].id);
            output.Reverse(start,g.count);
        }
    }
}
