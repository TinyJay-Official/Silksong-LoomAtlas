using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Loom {
public sealed partial class Atlas {
    sealed class Hop {
        public Floor r;
        public Gate entry,via;
        public Hop before;
        public float cost;
        public Vector2 pos;
        public int serial;
    }
    sealed class ByCost:IComparer<Hop>{
        public int Compare(Hop a,Hop b){
            int cmp=a.cost.CompareTo(b.cost);
            return cmp!=0?cmp:a.serial.CompareTo(b.serial);
        }
    }
    static Vector2 Pos(Gate e){return new Vector2(e.x,e.y);}
    bool GateVisible(Floor room,Gate g){
        var f=Owner(room,g.x,g.y);
        if(f==null || !f.seen)return false;
        if(!ExploreView)return true;
        return Reached(room.s) || (f.name!=room.s && Reached(f.name) && f.name.StartsWith(room.s+"_",StringComparison.OrdinalIgnoreCase));
    }
    readonly Dictionary<Floor,List<Gate>> connections=new Dictionary<Floor,List<Gate>>();
    readonly Dictionary<Gate,Gate> transfers=new Dictionary<Gate,Gate>();
    bool submarine;
    void Join(Floor src,Gate a,Floor dst,Gate b,string kind){
        if(src==dst)return;
        var hop=new Gate{n=kind,to=dst.s,dest=b.n,x=a.x,y=a.y};
        List<Gate> list;
        if(!connections.TryGetValue(src,out list))connections[src]=list=new List<Gate>();
        list.Add(hop);transfers[hop]=b;
    }
    Pin memoryDoor;
    readonly List<Pin> tubePins=new List<Pin>();
    readonly Dictionary<Floor,Gate> docks=new Dictionary<Floor,Gate>();
    void IndexConnections(){
        memoryDoor=null;tubePins.Clear();docks.Clear();
        foreach(var p in all){
            if(p.kind=="doorMemory" && memoryDoor==null)memoryDoor=p;
            if(p.kind=="tube")tubePins.Add(p);
        }
        foreach(var room in levels.Values){
            if(!room.s.StartsWith("Bay_") || room.s=="Bay_Raft")continue;
            foreach(var gate in room.exits)if(gate.n=="bot_sub" && gate.to=="Bay_Submersible"){docks[room]=gate;break;}
        }
    }
    void Connections(){
        ReadDoorStates();
        connections.Clear();transfers.Clear();submarine=pd.UnlockedBaySubmersible;
        var memory=memoryDoor;
        var inside=Find("Clover_01b");
        if(memory!=null && inside!=null && allowed.Contains(memory) && inside.main.seen &&
            (pd.fullyEnteredVerdania || (pd.hasNeedolinMemoryPowerup && pd.GreenPrinceLocation==GlobalEnums.GreenPrinceLocations.Clover))){
            var origin=new Gate{n=memory.n,x=memory.x,y=memory.y};var arrival=inside.arrival;
            if(arrival!=null && GateVisible(inside,arrival))Join(memory.room,origin,inside,arrival,"via_memory");
        }
        if(submarine){
            var ports=new Dictionary<Floor,Gate>();
            foreach(var pair in docks){
                var r=pair.Key;var dock=pair.Value;
                if(Reached(r.s) && GateVisible(r,dock))ports[r]=dock;
            }
            foreach(var x in ports)foreach(var y in ports)Join(x.Key,x.Value,y.Key,y.Value,"via_sub");
        }
        var tubes=tubePins.Where(p=>allowed.Contains(p) && !p.locked && p.room.main.seen).ToList();
        var hub=tubes.Find(p=>p.room.s=="Tube_Hub");
        if(hub!=null && !pd.blackThreadWorld)foreach(var p in tubes)if(p!=hub){
            var a=new Gate{n=p.n,x=p.x,y=p.y};var b=new Gate{n=hub.n,x=hub.x,y=hub.y};
            Join(p.room,a,hub.room,b,"via_tube");Join(hub.room,b,p.room,a,"via_tube");
        }
    }
    IEnumerable<Gate> Links(Floor floor){
        foreach(var e in floor.exits)yield return e;
        List<Gate> list;
        if(connections.TryGetValue(floor,out list))foreach(var g in list)yield return g;
    }
    public string transferHint="";
    string TransferHint(Gate g){
        var d=Find(g.to);
        if(d==null)return "";
        if(g.n=="via_tube")return g.to=="Tube_Hub"?"在管站换乘至枢纽":"在枢纽换乘至"+d.main.label;
        if(g.n=="via_memory")return "在绿王子处检查记忆入口";
        if(g.n=="via_sub")return "到码头后乘潜艇前往"+d.main.label;
        return "";
    }
    readonly HashSet<int> jumps=new HashSet<int>();
    public string nextGate="";
    public int testedGates;
    static string Side(Floor f,Gate g){
        if(g.x<4 || g.n.StartsWith("left"))return "左侧";
        if(f.w-g.x<4 || g.n.StartsWith("right"))return "右侧";
        if(g.y<4 || g.n.StartsWith("bot"))return "下方";
        if(f.h-g.y<4 || g.n.StartsWith("top"))return "上方";
        return g.x<f.w/2?"左边的门":"右边的门";
    }
    // Reuse a single frontier for all unfinished sources of the selected quest.
    readonly Dictionary<Floor,List<Pin>> routeGoals=new Dictionary<Floor,List<Pin>>();
    readonly List<List<Pin>> goalBuckets=new List<List<Pin>>();
    void BuildGoals(List<Pin> choices,bool pickup){
        routeGoals.Clear();
        if(choices==null)return;
        foreach(var p in choices){
            if(!Selectable(p,pickup))continue;
            List<Pin> group;
            if(!routeGoals.TryGetValue(p.room,out group)){
                int n=routeGoals.Count;
                if(n==goalBuckets.Count)goalBuckets.Add(new List<Pin>());
                group=goalBuckets[n];group.Clear();routeGoals[p.room]=group;
            }
            group.Add(p);
        }
    }
    // Preview shares the route planner, without modifying the live destination or trail.
    // A paused map has a stationary origin. Only rebuild on an eligibility change.
    int previewEpoch,previewGraph=-1;
    void PreviewRoute(Wish row){
        if(row.point==null || row.choices==null || !located || !CanShow(playerArea))return;
        if(Pinned(row)!=null){
            if(row.id==profile.wish && target==row.point && steps.Count==0)row.kind="仅标记 · 路线未确认";
            return;
        }
        if(row.id==profile.wish && (target==row.point || arrivedPin==row.point))return;
        if(row.choices.Count==1)return;
        if(row.plannedAt!=previewEpoch){
            var start=Find(here);if(start==null)return;
            if(previewGraph!=previewEpoch){Connections();previewGraph=previewEpoch;}
            int examined=0;Pin chosen;
            Plan(start,row.point,row,false,out chosen,ref examined);
            row.plannedAt=previewEpoch;row.planned=chosen;
        }
        if(row.planned!=null && row.available.Contains(row.planned))row.point=row.planned;
        else row.kind="仅标记 · 路线未确认";
    }
    // Each arrival gate is a separate state. Two exits to one room need not lead to the same place.
    Hop Plan(Floor start,Pin goal,Wish row,bool stabilize,out Pin result,ref int examined){
        var queue=new SortedSet<Hop>(new ByCost());var cheapest=new Dictionary<Gate,float>();
        BuildGoals(row==null || stabilize?null:row.choices,row!=null && row.pickup);
        bool multiple=routeGoals.Count>0;

        result=null;
        var finish=new Vector2(goal.x,goal.y);
        queue.Add(new Hop{r=start,pos=hero.transform.position});
        Hop best=null;float bestCost=float.MaxValue;int id=0;
        while(queue.Count>0){
            var a=queue.Min;queue.Remove(a);
            if(a.cost>=bestCost)break;
            if(a.via!=null && cheapest[a.via]<a.cost)continue;
            if(multiple){
                List<Pin> nextPins;
                if(routeGoals.TryGetValue(a.r,out nextPins))foreach(var p in nextPins){
                    if(!CanCross(a.r,a.pos,new Vector2(p.x,p.y)))continue;
                    float cost=a.cost+AccessCost(p,a.pos)+(a.r==start?0:45);
                    
                    if(cost<bestCost){
                        best=a;bestCost=cost;result=p;
                    }
                }
            }else if(a.r==goal.room && CanCross(a.r,a.pos,finish)){
                float cost=a.cost+Leg(a.r,a.pos,finish,true);
                if(cost<bestCost){best=a;bestCost=cost;}
                continue;
            }
            foreach(var g in Links(a.r)){
                var d=Find(g.to);examined++;
                // A destination behind a partition may require leaving and entering
                // the same room via a different gate. Positive costs and the per-gate
                // minimum still bound the search, including failed detours.
                if(d==null || d==a.r || d.main==null || !GateUsable(a.r,g))continue;
                if(!CanCross(a.r,a.pos,Pos(g)))continue;
                Gate entry;bool transitLink=transfers.TryGetValue(g,out entry);
                if(!transitLink)entry=ReturnGate(a.r,g,d);
                if(entry==null || !GateVisible(d,entry))continue;
                if(!transitLink && (PassageSealed(a.r,g) || PassageSealed(d,entry) || closedDoors.Contains(entry)))continue;
                bool risky=!transitLink && !string.Equals(entry.to,a.r.s,StringComparison.OrdinalIgnoreCase) && !walked.Contains(g);
                if(risky)continue;
                var look=Pos(entry);
                float next=a.cost+PassageCost(a.r,g,d,a.pos,transitLink);
                float seen;
                if(next>=bestCost || (cheapest.TryGetValue(g,out seen)&&seen<=next))continue;
                cheapest[g]=next;
                queue.Add(new Hop{r=d,entry=entry,via=g,before=a,cost=next,pos=look,serial=++id});
            }
        }
        return best;
    }
    public void Route(){
        route.Clear();steps.Clear();jumps.Clear();nextGate="";transferHint="";testedGates=0;
        if(target==null || !Permitted(target) || !located || !CanShow(playerArea))return;
        var start=Find(here);if(start==null)return;
        if(StoryTrip(target))return;
        Connections();
        var row=Watching && watch!=null && watch.point==target?watch:null;
        Pin result;
        var best=Plan(start,target,row,row!=null && (row.keepRoute || Pinned(row)!=null),out result,ref testedGates);
        if(best==null)return;
        if(result!=null && result!=target){
            target=result;row.point=result;arrival.Reset();
        }
        var chain=new Stack<Hop>();
        for(var b=best;b.before!=null;b=b.before)chain.Push(b);
        while(chain.Count>0){
            var b=chain.Pop();var g=b.via;var r=b.before.r;
            route.Add(g);
            var exit=Project(r,Owner(r,g.x,g.y),g.x,g.y);steps.Add(exit);
            if(b.entry==null){jumps.Add(steps.Count);continue;}
            var end=Project(b.r,Owner(b.r,b.pos.x,b.pos.y),b.pos.x,b.pos.y);
            if(transfers.ContainsKey(g)){
                if(transferHint=="")transferHint=TransferHint(g);
                jumps.Add(steps.Count);
            }else if(Dist(exit,end)>64*64)jumps.Add(steps.Count);
            steps.Add(end);
        }
        steps.Add(target.xy);
        if(route.Count>0)nextGate=transfers.ContainsKey(route[0])?TransferHint(route[0]):"先走"+Side(start,route[0])+"  ·  "+route.Count+" 段";
        else nextGate="同一房间";
        if(route.Count>0 && start.s=="Bellway_03" && route[0].to=="Bone_East_09b")
            nextGate="钟道兽右侧平台下方有暗道";
        else if(route.Any(e=>e.to=="Bellway_03") && route.Any(e=>e.to=="Bone_East_09b") && target.room.s=="Bone_East_10_Church")
            transferHint="远野钟道站右侧平台下方有暗道";
    }
}
}
