using System;
using System.Collections.Generic;
using UnityEngine;
namespace Loom {
public sealed partial class Atlas {
    readonly Dictionary<string,DoorRoom> doorRooms=DoorIndex.Create();
    readonly List<Collider2D> localLocks=new List<Collider2D>();
    readonly List<int> lockIndices=new List<int>();
    DoorRoom liveLocks;
    int localObserved,localSolid;
    void ClearLocks(){
        localLocks.Clear();lockIndices.Clear();liveLocks=null;localObserved=localSolid=0;
    }
    void StartLocks(Floor room){
        ClearLocks();doorRooms.TryGetValue(room.s,out liveLocks);
    }
    void AddLocks(GameObject root){
        if(liveLocks==null)return;
        foreach(var c in root.GetComponentsInChildren<Collider2D>(true)){
            if(!c || c.isTrigger || c.gameObject.layer!=8)continue;
            for(Transform t=c.transform;t!=null;t=t.parent){
                var pos=t.position;
                for(int i=0;i<liveLocks.checks.Length;i++){
                    var probe=liveLocks.checks[i];
                    if(Mathf.Abs(probe.bounds[0]-pos.x)>.4f || Mathf.Abs(probe.bounds[1]-pos.y)>.4f || t.name!=probe.name)continue;
                    localLocks.Add(c);lockIndices.Add(i);break;
                }
            }
        }
    }
    bool CheckLocks(){
        if(liveLocks==null)return false;
        int observed=0,solid=0;
        for(int i=0;i<localLocks.Count;i++){
            int index=lockIndices[i],bit=1<<index;
            var c=localLocks[i];observed|=bit;
            if(!c || !c.enabled || !c.gameObject.activeInHierarchy || c.isTrigger)continue;
            var p=c.bounds.center;
            if(liveLocks.checks[index].Overlap(p.x,p.y))solid|=bit;
        }
        localObserved=observed;localSolid=solid;
        return liveLocks.Refresh(Flag,Saved,observed,solid);
    }
    void ReadDoorStates(){
        foreach(var room in doorRooms.Values){
            bool local=room==liveLocks;
            room.Refresh(Flag,Saved,local?localObserved:0,local?localSolid:0);
        }
    }
    bool PassageSealed(Floor room,Gate g){
        DoorRoom doors;return doorRooms.TryGetValue(room.s,out doors) && doors.Sealed(g.n);
    }
    bool CanCross(Floor room,Vector2 start,Vector2 end){
        DoorRoom doors;return !doorRooms.TryGetValue(room.s,out doors) || doors.Allows(start.x,start.y,end.x,end.y);
    }
}
}
