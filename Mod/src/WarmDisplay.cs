using System;
using UnityEngine;
namespace Loom {
public sealed partial class Atlas {
    public enum MapQuality { 自动, 节省显存, 标准, 高清 }
    int iconPixels=96,mapPixels=6144;
    void ConfigureGraphics(){
        MapQuality mode=Config.Bind("显示","地图画质",MapQuality.自动,
            "重启后生效。节省显存适合核显、掌机或 8 GB 内存。只影响底图与图标，实景图和文字保持原样。").Value;
        if(mode==MapQuality.自动){
            int v=SystemInfo.graphicsMemorySize,m=SystemInfo.systemMemorySize;
            mode=(v<=3072 || m<=8192)?MapQuality.节省显存:(v<=6144 || m<=12288)?MapQuality.标准:MapQuality.高清;
        }
        if(mode==MapQuality.节省显存){mapPixels=3072;iconPixels=64;}
        if(mode==MapQuality.标准){mapPixels=4096;iconPixels=80;}
    }
    // Work stays on the Unity thread. One API call can still exceed the time budget.
    void WarmIndex(){
        if(warmRooms>=pieces.Count && warmWords>=all.Count)return;
        long deadline=System.Diagnostics.Stopwatch.GetTimestamp()+System.Diagnostics.Stopwatch.Frequency/2600;
        // On low-memory devices defer the large texture, but do not build every sprite in the first input frame.
        int roomLimit=Mathf.Min(pieces.Count,warmRooms+(mapPixels<=3072?12:32));
        while(warmRooms<roomLimit){
            PrimeRooms(Mathf.Min(4,roomLimit-warmRooms));
            if(System.Diagnostics.Stopwatch.GetTimestamp()>=deadline)return;
        }
        int wordLimit=Mathf.Min(all.Count,warmWords+144);
        while(warmWords<wordLimit){
            Pin pin=all[warmWords++];
            if(!pin.routeOnly && !pin.related && pin.area!=null && pin.room!=null && pin.findText==null)MatchText(pin);
            if((warmWords&7)==0 && System.Diagnostics.Stopwatch.GetTimestamp()>=deadline)break;
        }
    }
    void WarmDisplay(){
        WarmIndex();
        if(artWork!=null){
            var start=System.Diagnostics.Stopwatch.GetTimestamp();
            do{if(!StepArt())break;}
            while((System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000<System.Diagnostics.Stopwatch.Frequency*(opened?2:1));
            return;
        }
        if(WarmPointer() || StepPattern())return;

        if(bookArt && bookArt.IsCreated())WarmPortraits();
    }
}
}
