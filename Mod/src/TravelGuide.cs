using System;
namespace Loom {
// Guidance only reads the movement state. Permission to open menus and warp stays separate.
internal sealed class TravelGuide {
    string id;
    float since;
    internal void Reset(){id=null;}
    internal static bool Moving(bool blocked,bool canInput,bool running){
        return !blocked && (canInput || running);
    }
    internal bool Reached(string pin,bool valid,float dx,float dy,float time){
        float d=dx*dx+dy*dy;
        if(!valid || string.IsNullOrEmpty(pin) || !(d<=6.25f)){Reset();return false;}
        if(pin!=id || time<since){id=pin;since=time;}
        if(d>1.96f && time-since<.065f)return false;
        Reset();return true;
    }
}
}
