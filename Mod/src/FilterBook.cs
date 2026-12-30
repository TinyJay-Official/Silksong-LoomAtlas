using System;
using System.Collections.Generic;
using System.Linq;
namespace Loom {
    internal sealed class FilterBook {
        internal const int LineHeight=37,Header=31;
        internal sealed class Section {
            internal string title;
            internal int start,top,n;
        }
        static readonly string[] tree={
            "常用地点 长椅 钟道车站 气流管站 地图商人 地区地图 商铺 码头",
            "关键收集 面具碎片 丝线轴 丝之心 苍白油 记忆锁坠 工艺金属 蚤群",
            "任务与角色 主线任务 任务 任务道具 角色 任务板 花苞 苔莓 机关零件",
            "能力与装备 能力 纹章 丝灵技能 工具 装备升级 商品",
            "探索与通行 隐藏通路 易碎墙壁 快速通道 钥匙 门锁 机关 机关门 单向通路 升降机 丝弦门",
            "战斗与图鉴 首领 强敌 猎人日志 战斗场地 试炼 敌群 黑线核心",
            "遗物与记忆 纪念物 遗物 约章钥印 诗篇圆筒 织者记录 骨卷 记忆 记忆球 乐曲 题字",
            "资源与补给 钱袋 念珠宝箱 念珠矿脉 贝壳碎片 材料 补给品 生命茧 丝茧 丝线植物 丝噬虫",
            "垂钓 钓鱼点 垂钓物品 诱饵",
            "其他探索 圣所 朝圣钟 休息处 特殊地点 成就 彩蛋 其他地点",
        };
        internal readonly List<int> y=new List<int>();
        internal readonly List<Section> sections=new List<Section>();
        internal int height;
        // Persist the original key so old filters and all user presets keep their meaning.
        internal static string socketName="忆境纪念盒";
        internal static string Label(string key){return key=="记忆锁坠"?socketName:key;}
        internal static bool Listed(string category){return category!="出入口";}
        internal void Arrange(List<string> groups){
            var ordered=groups.Where(Listed).ToArray();var left=new HashSet<string>(ordered);
            sections.Clear();groups.Clear();y.Clear();height=0;
            foreach(var line in tree){
                var keys=line.Split(' ');
                Add(keys[0],keys.Skip(1).Where(k=>left.Remove(k)),groups);
            }
            Add("其他分类",ordered.Where(k=>left.Remove(k)),groups);
        }
        void Add(string title,IEnumerable<string> names,List<string> groups){
            var section=new Section{title=title,top=height,start=groups.Count};
            foreach(var k in names){
                if(section.n==0){height+=Header;sections.Add(section);}
                section.n++;y.Add(height);height+=LineHeight;groups.Add(k);
            }
        }
        // Use the sidebar sections after Arrange, including the original keys for renamed items.
        internal void FillMissingChecks(List<string> groups,Dictionary<string,bool> values,bool firstUse){
            foreach(var s in sections){
                bool check=firstUse && (s.title=="常用地点" || s.title=="关键收集");
                for(int i=s.start;i<s.start+s.n;i++){
                    string key=groups[i];
                    if(!values.ContainsKey(key))values[key]=check;
                }
            }
        }
        internal Section HeaderAt(float pos){
            foreach(var s in sections)if(pos>=s.top && pos<s.top+Header)return s;
            return null;
        }
        internal Section SectionOf(int row){
            foreach(var s in sections)if(row>=s.start && row<s.start+s.n)return s;
            return null;
        }
        internal int RowAt(float pos){
            if(pos<0||pos>=height)return -1;
            for(int i=sections.Count-1;i>=0;i--){
                var section=sections[i];
                if(pos<section.top)continue;
                if(pos<section.top+Header)return -1;
                return section.start+(int)((pos-section.top-Header)/LineHeight);
            }return -1;
        }
        internal int VisibleRow(int row,float scroll,float viewport){
            if(y.Count==0)return 0;
            float end=scroll+viewport;
            if(row>=0 && row<y.Count && y[row]>=scroll && y[row]+LineHeight<=end)return row;
            for(int i=0;i<y.Count;i++)if(y[i]>=scroll && y[i]+LineHeight<=end)return i;
            return Math.Max(0,Math.Min(row,y.Count-1));
        }
        internal int Jump(int row,int step){
            for(int i=sections.Count-1;i>=0;i--)if(row>=sections[i].start)
                return sections[(i+step+sections.Count)%sections.Count].start;
            return 0;
        }
        internal float Reveal(int row,float scroll,float viewport,bool align){
            int top=y[row];bool first=row==0||y[row-1]+LineHeight!=top;
            if(first)top-=Header;
            if(align||top<scroll)scroll=top;
            else if(y[row]+LineHeight>scroll+viewport)scroll=y[row]+LineHeight-viewport;
            return Math.Max(0,Math.Min(height-viewport,scroll));
        }
        internal static bool Full(List<string> groups,Dictionary<string,bool> values){
            for(int i=0;i<groups.Count;i++)if(!values[groups[i]])return false;
            return groups.Count>0;
        }
        internal static void Set(List<string> groups,Dictionary<string,bool> values,bool state){
            foreach(string k in groups)values[k]=state;
        }
    }
    internal static class MapControls {
        internal static float Axis(float axis,float seconds,float zoom,bool forward){
            return (forward?1:-1)*axis*seconds*780/zoom;
        }
        // Same footprint for the compass and benches, keeping the original 1x bench
        // diameter and the full map's 21-unit selection radius at maximum zoom.
        internal static float BenchDiameter(float basis,float ratio,float zoom){
            float value=Size(basis,ratio,true);
            float t=(zoom-1)/(zoom+1);
            float growth=Math.Min(value*.38f,(basis*7f/6f-value)*1.5f);
            return value+t*(t<0?value*.48f:growth);
        }
        internal static float Size(float normal,float ratio,bool service){
            return normal*(service?Math.Min(1.10f,ratio+.10f):ratio);
        }
    }
}
