using System;
namespace Loom {
internal static class DeathLayout {
    static float Clamp(float v,float lo,float hi){return Math.Max(lo,Math.Min(v,hi));}
    // Keep the mark as close as possible to its true position, including near the frame edges.
    internal static bool ClearPlayer(ref float x,ref float y,float w,float h,float margin,float px,float py,float gap){
        float dx=x-px,dy=y-py;
        if(dx*dx+dy*dy>=gap*gap)return false;
        float cost=float.MaxValue,bx=x,by=y;
        for(int i=0;i<4;i++){
            float a=x,b=y;
            if(i<2)b=py+(i==0?-gap:gap);
            else a=px+(i==2?-gap:gap);
            if(a<margin || a>w-margin || b<margin || b>h-margin)continue;
            float diff=(x-a)*(x-a)+(y-b)*(y-b);
            if(diff<cost){cost=diff;bx=a;by=b;}
        }
        x=bx;y=by;
        return cost<float.MaxValue;
    }
    internal static bool Caption(float x,float y,float w,float h,float width,float px,float py,float radius,out float left,out float top){
        for(int i=0;i<4;i++){
            if(i<2){
                left=Clamp(x-width*.5f,4,w-width-4);
                top=i==0?y-47:y+21;
            }else{
                top=Clamp(y-13,4,h-30);
                left=i==2?x+21:x-21-width;
            }
            if(left<4 || left+width>w-4 || top<4 || top+26>h-4)continue;
            if(radius<=0 || left>px+radius || left+width<px-radius || top>py+radius || top+26<py-radius)return true;
        }
        // In a corner the player and the cross can block both adjacent sides.
        left=Clamp(x-width*.5f,4,w-width-4);
        float above=Math.Min(y-47,py-radius-30),below=Math.Max(y+21,py+radius+4);
        if(above>=4 || below<=h-30){
            top=above>=4 && (below>h-30 || y-above-26<below-y)?above:below;
            return true;
        }
        top=0;return false;
    }
}
}
