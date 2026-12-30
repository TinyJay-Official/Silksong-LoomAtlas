using System;
using System.Collections.Generic;
using UnityEngine;
namespace Loom {
public sealed partial class Atlas {
    // Read only existing map samples. Index them by map piece, not by camera or world-map region.
    readonly Dictionary<string,Dictionary<long,List<PathNode>>> trailCells=new Dictionary<string,Dictionary<long,List<PathNode>>>();
    int sampled=-1;
    PathNode firstSample;
    static long Cell(int x,int y){return ((long)x<<32)|(uint)y;}
    void ResetAffinity(){trailCells.Clear();sampled=-1;firstSample=null;}
    bool Familiar(Form area,Vector2 point){
        if(area==null || area.name==null || profile==null || profile.path==null || profile.path.Count==0)return false;
        var list=profile.path;
        if(sampled<0 || sampled>list.Count || firstSample!=list[0]){
            trailCells.Clear();sampled=0;firstSample=list[0];
        }
        for(;sampled<list.Count;sampled++){
            var n=list[sampled];if(!TrailRecorder.Valid(n))continue;
            Dictionary<long,List<PathNode>> map;
            if(!trailCells.TryGetValue(n.area,out map))trailCells.Add(n.area,map=new Dictionary<long,List<PathNode>>());
            long cell=Cell((int)(n.x/32),(int)(n.y/32));
            List<PathNode> nodes;
            if(!map.TryGetValue(cell,out nodes))map.Add(cell,nodes=new List<PathNode>());
            nodes.Add(n);
        }
        Dictionary<long,List<PathNode>> local;
        if(!trailCells.TryGetValue(area.name,out local))return false;
        int x=(int)(point.x/32),y=(int)(point.y/32);
        for(int i=x-1;i<=x+1;i++)for(int j=y-1;j<=y+1;j++){
            List<PathNode> nodes;
            if(local.TryGetValue(Cell(i,j),out nodes))
                foreach(var n in nodes)if(Dist(n.At,point)<=24*24)return true;
        }
        return false;
    }
    static float Cross(float x,float y,float u,float v){return x*v-y*u;}
    // A drawn line through solid terrain is only a distance estimate. Penalize obstacles,
    // with a cap for destructible walls and room-mesh seams.
    static int Barriers(Floor room,Vector2 a,Vector2 b){
        if(room.lines==null)return 0;
        float dx=b.x-a.x,dy=b.y-a.y;
        if(dx*dx+dy*dy<16)return 0;
        int cuts=0;
        foreach(var edge in room.lines){
            if(edge==null)continue;
            for(int i=2;i+1<edge.Length;i+=2){
                float u=edge[i-2],v=edge[i-1],sx=edge[i]-u,sy=edge[i+1]-v;
                float den=Cross(dx,dy,sx,sy);
                if(Math.Abs(den)<.0001f)continue;
                float at=Cross(u-a.x,v-a.y,sx,sy)/den;
                if(at<=.035f || at>=.965f)continue;
                float hit=Cross(u-a.x,v-a.y,dx,dy)/den;
                if(hit>=0 && hit<1 && ++cuts>=4)return cuts;
            }
        }
        return cuts;
    }
    static float Leg(Floor room,Vector2 a,Vector2 b,bool checkWalls){
        float climb=Math.Max(0f,b.y-a.y-6);
        return Vector2.Distance(a,b)+climb*1.25f+(checkWalls?Barriers(room,a,b)*19f:0);
    }
    float AccessCost(Pin p,Vector2 from){
        var pos=new Vector2(p.x,p.y);
        float cost=Leg(p.room,from,pos,true);
        if(!Familiar(p.area,p.xy))cost+=17;
        if(p.room.s!=here && !Reached(p.room.s))cost+=24;
        if(p.room.s=="Room_CrowCourt" || p.room.s.StartsWith("Dust_Maze_",StringComparison.Ordinal))cost+=130;
        return cost;
    }
    bool GateUsable(Floor r,Gate g){
        if(avoid.Contains(g)||closedDoors.Contains(g))return false;
        return GateVisible(r,g);
    }
    float PassageCost(Floor r,Gate g,Floor next,Vector2 from,bool transitLink){
        float cost=Leg(r,from,Pos(g),r.s==here);
        if(transitLink)return cost+(g.n=="via_sub"?320:165);
        if(walked.Contains(g))return cost+20;
        if(!Reached(next.s))cost+=20;
        if(r.s==here){
            var f=Owner(r,g.x,g.y);
            if(!Familiar(f,Project(r,f,g.x,g.y)))cost+=21;
        }
        return cost+39;
    }
    // Do not assume opposite gates connect simply because two rooms are adjacent.
    static Gate ReturnGate(Floor from,Gate exit,Floor next){
        Gate named=null;
        foreach(var enter in next.exits){
            if(string.IsNullOrEmpty(exit.dest) || enter.n!=exit.dest)continue;
            if(string.Equals(enter.to,from.s,StringComparison.OrdinalIgnoreCase))return enter;
            named=enter;
        }
        return named;
    }
}
}
