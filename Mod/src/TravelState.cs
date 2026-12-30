namespace Loom {
    internal static class TravelState {
        internal const string Disabled="快速传送已关闭 · 可在 F1 开启";
        internal static string Destination(bool enabled,string kind,bool seen,bool fixedPoint,bool unlocked){
            if(!enabled)return Disabled;
            if(!seen || (kind!="bench" && kind!="bell" && kind!="tube"))return "没有可用的落点";
            if(!fixedPoint)return "该地点仅支持定位";
            if(!unlocked)return kind=="bench"?"尚未确认这张长椅已解锁":"车站尚未解锁";
            return "";
        }
        internal static string Reason(bool ready,bool changing,int hp,bool seated,bool bag,bool paused,bool cinematic,bool blocked){
            if(changing)return "正在切换房间，请稍候";
            if(!ready)return "请等当前房间加载完成";
            if(hp<=0)return "请等角色复活后再传送";
            if(seated)return "请先离开长椅";
            if(bag)return "请先关闭背包";
            if(paused)return "请先解除游戏暂停";
            if(cinematic)return "请等剧情或演出结束";
            if(blocked)return "游戏暂时禁止离场，请关图并结束互动后重试";
            return "";
        }
        internal static string AfterClose(string reason,bool input,float speed){
            if(reason!="")return reason;
            if(speed<=0)return "游戏时间尚未恢复";
            if(!input)return "角色尚未恢复操作，请稍后再试";
            return "";
        }
    }
}
