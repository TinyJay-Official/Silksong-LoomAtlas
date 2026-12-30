using System;
using System.Collections.Generic;

namespace Loom {
// No Unity references. Counters are addressed by their game keys, never their enumeration order.
// These specs describe options, not ingredients that must themselves all be collected.
internal sealed class QuestKit {
    internal sealed class Method {
        internal readonly string key,name,source,how;
        internal Method(string id,string title,string mark,string instruction) {
            key=id;name=title;source=mark;how=instruction;
        }
    }
    internal sealed class Recipe {
        internal readonly string key,name;
        internal readonly Method[] choices;
        internal Recipe(string counter,string title,params Method[] list) {
            key=counter;name=title;choices=list;
        }
    }
    internal static readonly Method Phial=new Method("Extractor","储液针管","478481","接取炼金委托时由奇洛托借出，交付后归还。");
    internal static readonly Method Reel=new Method("Linecaster","投线器","1116872","在有鱼影的水边抛线，等水生虫咬钩再收线。");
    internal static readonly Method Dice=new Method("Magnetite Dice","磁石骰","479309","可选。装备后能提高银光铃铛出现的机会。");
    internal static readonly Recipe[] Organs={
        new Recipe("Enemy Morsel Seared","烤焦的内脏",
            new Method("Flintstone","燧石板","477986","先用燧石板给针附火，再趁火焰生效时刺杀。"),
            new Method("Pimpilo","爆燃囊","478964","把敌人引到爆炸范围内，让爆燃伤害收尾。"),
            new Method("Wisp Lantern","灵火提灯","479156","压低敌人血量，让提灯放出的灵火击杀。"),
            new Method("Lightning Rod","电枢球","479121","让电枢球放出的电击击杀敌人。"),
            new Method("Zap Imbuement","伏特丝","479224","让灵丝技能附带电击，用电击收尾。普通针击不算。")),
        new Recipe("Enemy Morsel Shredded","切碎的内脏",
            new Method("Cogwork Saw","机轮刃","478725","朝地面上的敌人放出机轮刃，让滚动的刀刃击杀。"),
            new Method("Brolly Spike","锯齿环","478726","贴近敌人展开披风，让触发的旋刃击杀。"),
            new Method("Screw Attack","掘洞钻","478577","对准敌人用掘洞钻突进，以钻击收尾。"),
            new Method("Conch Drill","螺切刃","479230","用螺切刃命中剩余血量较低的敌人。")),
        new Recipe("Enemy Morsel Speared","穿透的内脏",
            new Method("Harpoon","长针","478158","用长针刺杀。普通针击和直针不算长针。"),
            new Method("Sting Shard","蜇刺碎片","477917","让蜇刺碎片的穿刺伤害击杀敌人。"),
            Phial)
    };
    static readonly Recipe[] Buds={new Recipe("Plasmium","生质液",Phial)};
    static readonly Recipe[] Blood={new Recipe("Plasmium Blood","生质血",Phial)};
    static readonly Recipe[] Fishing={new Recipe("Reelbugs Target","水生虫种类",Reel)};
    static readonly Recipe[] Bells={new Recipe("Silver Bellclapper","银光铃铛",Dice)};
    internal static Recipe[] For(string id) {
        switch(id){
            case "Huntress Quest":case "Huntress Quest Runt":return Organs;
            case "Extractor Blue":return Buds;
            case "Extractor Blue Worms":return Blood;
            case "Bay Linecaster":return Fishing;
            case "Shiny Bell Goomba":return Bells;
            default:return null;
        }
    }
    internal sealed class Cell {
        internal Method method;
        internal bool owned,retired,known;
        internal string state;
    }
    internal sealed class Line {
        internal Recipe recipe;
        internal Cell[] cells;
        internal int need,current;
        internal bool Done {get{return need>0 && current>=need;}}
        internal string quantity;
    }
    internal readonly Line[] lines;
    internal int ownership;
    internal string search;
    internal QuestKit(Recipe[] recipes) {
        lines=new Line[recipes.Length];
        for(int i=0;i<lines.Length;++i)lines[i]=new Line{recipe=recipes[i],quantity="进度待同步"};
    }
    internal void Count(string key,int current,int required) {
        if(required<=0)return;
        foreach(var line in lines)if(line.recipe.key==key){
            line.need=required;
            line.current=Math.Max(0,Math.Min(required,current));
            line.quantity=line.current+" / "+required+(line.Done?"   已齐":"   缺 "+(required-line.current));
            return;
        }
    }
    internal void Sort(Func<string,bool?> owned,bool phialReturned) {
        // Stable partition preserves the supplied preference among tools of equal availability.
        int bit=0;ownership=0;
        var terms=new System.Text.StringBuilder();
        foreach(var line in lines){
            var options=line.recipe.choices;
            var cells=line.cells=new Cell[options.Length];
            terms.Append(line.recipe.name).Append(' ');
            int available=0;
            for(int i=0;i<options.Length;i++){
                var m=options[i];bool? status=owned(m.key);
                bool have=status==true,retired=m==Phial && !have && phialReturned && status.HasValue;
                var item=new Cell{method=m,owned=have,retired=retired,known=status.HasValue,
                    state=have?"已持有":retired?"已归还":!status.HasValue?"待同步":m==Phial?"借用处":"获取地"};
                if(have){
                    for(int j=i;j>available;j--)cells[j]=cells[j-1];
                    cells[available++]=item;
                }else cells[i]=item;
                ownership|=(have?1:retired?2:!status.HasValue?3:0)<<bit;
                bit+=2;
                terms.Append(m.name).Append(' ');
            }
        }
        search=terms.ToString();
    }
    internal int FirstLine(){
        for(int i=0;i<lines.Length;i++)if(!lines[i].Done)return i;
        return -1;
    }
    internal int MoveLine(int start,int by){
        if(start<0 || start>=lines.Length)return FirstLine();
        for(int i=1;i<=lines.Length;i++){
            int y=(start+i*(by<0?-1:1)+lines.Length)%lines.Length;
            if(!lines[y].Done)return y;
        }
        return -1;
    }
    internal Cell Get(int row,int col){
        if(row<0 || row>=lines.Length || lines[row].Done)return null;
        var cells=lines[row].cells;
        return cells==null || col<0 || col>=cells.Length?null:cells[col];
    }
}
}
