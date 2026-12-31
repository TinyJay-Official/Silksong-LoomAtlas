using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Bootstrap;
using TeamCherry.Localization;
using Newtonsoft.Json;
using Key=InControl.InputControlType;

namespace Loom {
public sealed class Gate {public string n,to,dest;public float x,y;}
public sealed class Region {public string n;public float x,y,w,h;public float[] outline;}
public sealed class Floor {
    public string s;
    public float w,h;
    public Region[] reg;
    public Gate[] exits;
    public Gate arrival;
    public Pin[] pins;
    public float[][] lines;
    [JsonIgnore]public Form main;
    [JsonIgnore]internal Vector2? compassAnchor;
}
public sealed class Pin {
    public string id,n,title,cat,key,flag,loc,desc,kind,q,pid,source,sourceLoc,reward,storage;
    public int price;
    public bool related;
    [JsonIgnore]internal int campOnly;
    [JsonIgnore]internal Pin stockOwner;
    public float x,y;
    [JsonIgnore]public Floor room;
    [JsonIgnore]public Form area;
    [JsonIgnore]public Vector2 xy;
    [JsonIgnore]public Atlas.Placement mark;
    [JsonIgnore]public string art;
    public bool Approx {get{return mark!=null && mark.links==null;}}
    [JsonIgnore]public bool done,locked,waiting,stageBackup;
    [JsonIgnore]public string stage,altStage;
    [JsonIgnore]public string hunt;
    [JsonIgnore]public bool routeOnly;
    [JsonIgnore]public string text,detail,findText;
    public bool Service {get{return kind=="bench"||kind=="tube"||kind=="bell";}}
}
public sealed class Form {
    public string name,parent,label,flag;
    public Vector2 mid,size;
    public GameMapScene scene;
    public SpriteRenderer draw,source;
    internal PlayerDataTest hide;
    public Sprite intact,rough;
    public bool seen,hint,owned;
    public Color color;
}
public sealed partial class PathNode {
    [JsonIgnore]public Vector2 At {get{return new Vector2(x,y);}}
}
public enum Corner {左上,右上,左下,右下}
public enum Chord {跳跃,攻击,冲刺,投掷}
[BepInPlugin("local.loomatlas","织途 · 互动地图","0.9.15.2")]
[BepInDependency("com.bepis.bepinex.configurationmanager",BepInDependency.DependencyFlags.SoftDependency)]
public sealed partial class Atlas:BaseUnityPlugin {
    internal static Atlas inst;
    static readonly string folder=Path.Combine(Paths.ConfigPath,"LoomAtlas");
    static string user=folder;
    Harmony patches;
    ConfigEntry<bool> explore,mini,hide,tap,follow,quests,debug,fastTravel;
    ConfigEntry<KeyCode> openKey,miniKey,hideKey,pathKey,allKey;
    ConfigEntry<Corner> corner;
    ConfigEntry<Chord> chord;
    ConfigEntry<float> miniSize,miniZoom,alpha;
    Func<bool> configUp;
    bool settings {get{
        if(configUp==null)return false;
        try{return configUp();}
        catch(Exception){configUp=null;Logger.LogWarning("F1 配置管理器未能返回窗口状态，织途将继续独立运行。");return false;}
    }}
    public bool opened;
    public int slot;
    public History profile;
    string profilePath;
    bool dirty,readOnly;
    float scanAt,saveAt,trackAt;
    bool rebuild,eventDirty,filterDirty;
    string previousScene="";
    ConfigEntry<bool> photoMarks;
    ConfigEntry<bool> holdQuick,keepServices,showCounts,showPickups,tips,trace;
    readonly FilterBook indexBook=new FilterBook();
    ConfigEntry<bool> viewPan;
    ConfigEntry<float> pinScale;
    ConfigEntry<KeyCode> captureKey;
    ConfigEntry<float> holdTime;
    string say;
    float until;
    Font font;
    float now {get{return Time.unscaledTime;}}
    GameManager gm {get{return GameManager._instance;}}
    PlayerData scanPlayer;
    PlayerData pd {get{return scanPlayer??(gm?gm.playerData:null);}}
    HeroController hero {get{return HeroController.instance;}}
    string here {get{return gm?gm.sceneName:"";}}
    bool Playing {get{return gm && gm.profileID>0 && gm.IsGameplayScene() && !gm.IsInSceneTransition && gm.gameMap && hero && pd!=null && pd.scenesVisited!=null;}}
    static readonly string[] order="长椅 钟道车站 气流管站 码头 地图商人 商铺 商品 任务板 主线任务 任务 任务道具 机关零件 花苞 苔莓 蚤群 面具碎片 丝线轴 丝之心 记忆锁坠 工艺金属 苍白油 纹章 能力 丝灵技能 工具 装备升级 纪念物 遗物 骨卷 诗篇圆筒 织者记录 约章钥印 钥匙 地区地图 钱袋 念珠矿脉 念珠宝箱 贝壳碎片 补给品 材料 钓鱼点 垂钓物品 诱饵 角色 首领 强敌 敌群 黑线核心 战斗场地 隐藏通路 易碎墙壁 单向通路 机关 门锁 升降机 丝茧 生命茧 丝线植物 圣所 朝圣钟 试炼 乐曲 记忆 记忆球 题字 休息处 机关门 快速通道 传送门".Split(' ');
    public readonly Dictionary<string,Floor> levels=new Dictionary<string,Floor>(StringComparer.OrdinalIgnoreCase);
    public readonly List<Pin> all=new List<Pin>(),visible=new List<Pin>();
    public readonly List<string> groups=new List<string>();
    public readonly Dictionary<string,bool> filters=new Dictionary<string,bool>();
    readonly Dictionary<string,int> total=new Dictionary<string,int>(),cleared=new Dictionary<string,int>();
    public Pin target;
    public Vector2 player;
    public string playerArea;
    public bool located;
    public string focusScene;
    void Awake(){
        inst=this;patches=new Harmony("local.loomatlas");
        try{
            Config.SaveOnConfigSet=false;
            PluginInfo cm;
            if(Chainloader.PluginInfos.TryGetValue("com.bepis.bepinex.configurationmanager",out cm) && cm.Instance){
                try{
                    var getter=AccessTools.PropertyGetter(cm.Instance.GetType(),"DisplayingWindow");
                    if(getter!=null && getter.ReturnType==typeof(bool) && !getter.IsStatic && getter.GetParameters().Length==0)
                        configUp=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),cm.Instance,getter);
                    else Logger.LogWarning("此版本的 F1 管理器不提供窗口状态，织途将继续独立运行。");
                }catch(Exception){Logger.LogWarning("无法连接 F1 配置管理器，织途将继续独立运行。");}
            }
            explore=Config.Bind("地图","探索模式",false,new ConfigDescription("探索模式只显示已持地图、到访的房间与原生虚线。全图模式显示完整地图，保留筛选。",null,
                new ConfigurationManagerAttributes{DispName="地图范围",Order=200,CustomDrawer=DrawMapMode}));
            explore.SettingChanged+=delegate{rebuild=true;};
            openKey=Config.Bind("控制","地图按键",KeyCode.M,"开关互动地图");
            miniKey=Config.Bind("控制","小地图按键",KeyCode.F10,"开关小地图");
            hideKey=Config.Bind("控制","隐藏完成按键",KeyCode.H,"显示或隐藏已完成项，保留传送设施");
            pathKey=Config.Bind("控制","历史轨迹按键",KeyCode.P,"显示或隐藏轨迹");
            allKey=Config.Bind("控制","全选按键",KeyCode.X,"在全选与全不选之间切换。按 R 还原之前的勾选。");
            captureKey=Config.Bind("控制","保存定位截图",KeyCode.F9,"导航到目标所在房间后，按此键把当前游戏画面存为该点的个人攻略图。");
            ConfigurePointer();
            viewPan=Config.Bind("控制","右摇杆移动视野",true,"向右推查看地图右侧，向上推查看上方。关闭时改为拖动画布。");
            ConfigureGraphics();
            pinScale=Config.Bind("显示","地图图标大小",.84f,new ConfigDescription("调整点位大小。玩家指南针与长椅同尺寸，随地图平滑缩放，点击范围保持不变。",new AcceptableValueRange<float>(.65f,1.10f)));
            photoMarks=Config.Bind("显示","实景图定位圈",true,"在本机取景图上标注拍摄时的目标位置。区域参考图只标示大致方位，个人截图不加标记。");
            showCounts=Config.Bind("显示","显示分类进度",true,"显示每个分类的完成数和总数");
            showPickups=Config.Bind("显示","显示拾取提示",true,"出现新的完成记录时在屏幕底部提示");
            tips=Config.Bind("显示","显示操作提示",true,"在地图底栏随输入设备更新");
            trace=Config.Bind("显示","显示历史轨迹",true,"显示行走轨迹和更早的死亡记录。上次死亡位置始终标记。");
            holdQuick=Config.Bind("控制","长按快速地图键打开",true,"使用自定义的游戏快速地图键时也适用");
            holdTime=Config.Bind("控制","长按时间",.5f,new ConfigDescription("秒",new AcceptableValueRange<float>(.25f,1.5f)));
            keepServices=Config.Bind("地图","保留已解锁传送设施",true,"隐藏已完成后仍显示选中的传送设施");
            keepServices.SettingChanged+=delegate{filterDirty=true;};
            tap=Config.Bind("控制","轻按左肩键打开",true,"关闭后改用快速地图键和动作键组合");
            chord=Config.Bind("控制","组合键动作",Chord.跳跃,"与快速地图键一起按");
            hide=Config.Bind("地图","隐藏已完成",true,"在地图中按 H 或 L3 切换");
            quests=Config.Bind("地图","仅显示接取的任务道具",false,new ConfigDescription("默认关闭。开启后，地图和地点搜索会隐藏未接任务及其关联道具和奖励，分类总数也会减少。任务追踪始终只列已接且未完成的任务。",null,new ConfigurationManagerAttributes{DispName="仅显示已接任务和道具",Order=80}));
            mini=Config.Bind("小地图","显示",false,"显示实时位置与剩余路线");
            corner=Config.Bind("小地图","位置",Corner.右上,"小地图停靠位置");
            miniSize=Slider("大小",1,.5f,2);miniZoom=Slider("缩放",1.2f,.35f,4);alpha=Slider("不透明度",.95f,.15f,1);
            follow=Config.Bind("地图","世界引路线",true,new ConfigDescription("在游戏中显示到下一个出口的方向",null,new ConfigurationManagerAttributes{Order=100}));
            fastTravel=Config.Bind("地图","快速传送",false,new ConfigDescription("允许从互动地图传送到本存档已解锁的固定长椅、钟道车站和气流管站。不影响游戏原有出行和引路。",null,new ConfigurationManagerAttributes{Order=90}));
            fastTravel.SettingChanged+=delegate{filterDirty=true;};
            debug=Config.Bind("诊断","详细日志",false,"只在本机记录场景定位和筛选信息。分享日志前请检查个人信息。");
            hide.SettingChanged+=delegate{filterDirty=true;};quests.SettingChanged+=delegate{eventDirty=true;};
            Config.SaveOnConfigSet=true;Config.Save();
            font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Microsoft YaHei UI","SimHei","SimSun","Arial"},22);
            DontDestroyOnLoad(font);
            var path=Path.Combine(folder,"world.json");
            var index=JsonConvert.DeserializeObject<Floor[]>(File.ReadAllText(path));
            foreach(var r in index){levels[r.s]=r;foreach(var p in r.pins){p.room=r;all.Add(p);}}
            InitGuideFiles();ReadPlacements();IndexCaravan();IndexSharedStock();
            // Routing and guide cards use Floor.exits independently of selectable map pins.
            all.RemoveAll(p=>!FilterBook.Listed(p.cat));
            foreach(var name in order.Concat(all.Select(m=>m.cat)).Distinct())if(all.Any(m=>m.cat==name))groups.Add(name);
            LoadPhotoIndex();ReadQuestSites();IndexWishes();IndexConnections();
            indexBook.Arrange(groups);
            Directory.CreateDirectory(user);LoadFilters();
            foreach(var suffix in new[]{"ListenForQuickMap","ListenForQuickMapV2"}){
                var t=typeof(GameManager).Assembly.GetType("HutongGames.PlayMaker.Actions."+suffix);
                if(t!=null)Patch(AccessTools.DeclaredMethod(t,"OnUpdate"),"VanillaMap",false);
            }
            foreach(var action in new[]{"ListenForInventoryShortcut","ListenForInventory"}){
                var type=typeof(GameManager).Assembly.GetType("HutongGames.PlayMaker.Actions."+action);
                Patch(type==null?null:AccessTools.DeclaredMethod(type,"OnUpdate"),"AllowInventoryInput",false);
            }
            Patch(AccessTools.Method(typeof(InputHandler),"SetCursorVisible",new[]{typeof(bool)}),"CursorGate",false);
            Patch(AccessTools.DeclaredMethod(typeof(GameManager),"StartNewGame"),"NewSave",true);
            Patch(AccessTools.DeclaredMethod(typeof(HeroController),"Die"),"Died",false);
            TravelHooks();Watch();
            Logger.LogInfo("织途独立加载，房间 "+levels.Count+"，记录 "+all.Count+"，分类 "+groups.Count);
        }catch(Exception ex){Logger.LogError(ex.GetType().Name);patches.UnpatchSelf();enabled=false;}
    }
    ConfigEntry<float> Slider(string key,float v,float a,float b){return Config.Bind("小地图",key,v,new ConfigDescription(key,new AcceptableValueRange<float>(a,b)));}
    void Patch(MethodInfo method,string hook,bool after){
        if(method==null){Logger.LogWarning("缺少接口 "+hook);return;}
        var patch=new HarmonyMethod(typeof(Atlas),hook);patches.Patch(method,after?null:patch,after?patch:null);
    }
    static bool VanillaMap(){return inst==null || (!inst.opened && (!inst.tap.Value || !inst.Ready()));}
    static bool CursorGate(){return !inst || !inst.opened || inst.settings;}
    static void Died(HeroController __instance){
        if(!inst || inst.profile==null || !inst.gm || inst.gm.profileID!=inst.slot || inst.hero!=__instance)return;
        try{inst.RememberDeath(__instance.transform.position);}
        catch(Exception err){inst.Logger.LogWarning("无法记录本次死亡点 "+err.GetType().Name);}
    }
    static void NewSave(GameManager __instance){
        if(!inst || __instance.profileID<1)return;
        inst.FlushProfile();inst.ReleaseTrails();inst.recorder.Break();
        var dst=Path.Combine(user,"slot"+__instance.profileID+".json");
        if(File.Exists(dst))File.Move(dst,dst+"."+DateTime.UtcNow.Ticks+".bak");
        inst.slot=0;inst.profile=null;inst.dirty=false;
    }
    static void Write(string path,object obj){
        string tmp=path+".tmp";File.WriteAllText(tmp,JsonConvert.SerializeObject(obj));
        if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
    }
    public void LoadFilters(){
        filters.Clear();string path=Path.Combine(user,"filters.json");
        bool firstUse=!File.Exists(path);
        if(!firstUse)try{
            var saved=JsonConvert.DeserializeObject<Dictionary<string,bool>>(File.ReadAllText(path));
            if(saved==null)throw new InvalidDataException("筛选记录为空");
            foreach(var t in saved)filters[t.Key]=t.Value;
        }catch(Exception e){Logger.LogWarning(e.GetType().Name);firstUse=true;}
        indexBook.FillMissingChecks(groups,filters,firstUse);
        ReadSets();
    }
    void Changed(){RememberChecks();}
    void Load(){
        audit=false;
        FlushProfile();ReleaseTrails();recorder.Break();dirty=false;readOnly=false;slot=gm.profileID;profilePath=Path.Combine(user,"slot"+slot+".json");
        try{
            profile=File.Exists(profilePath)?JsonConvert.DeserializeObject<History>(File.ReadAllText(profilePath)):new History();
            if(profile==null || profile.path==null || profile.found==null || profile.manual==null || profile.deaths==null)
                throw new InvalidDataException("地图记录不完整，暂时只读");
        }
        catch(Exception ex){profile=new History();readOnly=true;Logger.LogWarning(ex.GetType().Name);}
        RestorePinIds(profile);
        campStamp=-1;ResetWatch();ResetPassages();if(Watching)profile.goal=null;target=all.Find(p=>p.id==profile.goal);previousScene="";rebuild=true;
    }
    const string RouteNotice="路线仅供参考，可能不准确";
    void SayRoute(Pin p){
        if(StoryTrip(p)){Say("已标记目标 · "+StoryNotice(p));return;}
        if(p==null || steps.Count==0){Say("暂无可确认的路线 · 仅标记目标");return;}
        Say("引路 · "+ShortText(p.text,10)+"  ·  "+RouteNotice);
    }
    public void Objective(Pin p){
        StopWatch();target=p;profile.goal=p==null?null:p.id;dirty=true;Save();RefreshPins(true);if(p==null)Say("已取消导航");else SayRoute(p);
    }
    public void Manual(Pin p){
        if(p.done&&!profile.manual.Contains(p.id)){Say("游戏已经记录了此项");return;}
        if(!profile.manual.Remove(p.id))profile.manual.Add(p.id);
        dirty=true;Save();Refilter();
    }
    void Say(string s){say=s;until=now+2.1f;}
    // Local, single-shot milestones help distinguish setup from a usable map.
    // Never log the slot, scene, key pressed, user or machine identifiers.
    bool gameReadySeen, openRequestedSeen, blockedSeen, mapOpenedSeen;
    void Milestone(ref bool seen,string code){
        if(seen)return;
        seen=true;
        try{ Logger.LogInfo("织途自检 "+code); }catch{}
    }
    void Update(){
        try{
            PollSave();
            if(!opened && gm && !gm.IsInSceneTransition && !gm.IsGameplayScene() && now>1f){
                if(!WarmPointer())StepPattern();
            }
            if(!Playing){
                arrival.Reset();if(gm && gm.IsInSceneTransition)recorder.Break();
                if(opened)Close();
                if(gm && !gm.IsGameplayScene() && !gm.IsInSceneTransition && slot!=0){FlushProfile();ReleaseTrails();recorder.Break();slot=0;profile=null;located=false;previousScene="";target=null;}
                return;
            }
            if(slot!=gm.profileID || profile==null)Load();
            bool moved=previousScene!=here;
            if(moved){recorder.Break();ObservePassage(previousScene);NewRoom();}
            if(moved || rebuild || gm.gameMap!=native){
                previousScene=here;rebuild=false;
                if(!BuildMap()){rebuild=true;return;}
                Locate();ScanFull();
                if(debug.Value)Logger.LogInfo(here+" "+player+" "+visible.Count);
            }else if(!opened){
                bool known=located;string area=playerArea;Locate();
                if(target!=null && (known!=located || area!=playerArea))RefreshPins(true);
            }
            Observe();ObserveTargets();
            if(now>=scanAt || eventDirty || ((opened || Watching) && scannedQuestVersion!=QuestManager.Version)){
                Progress(true);scanAt=now+NextScan();eventDirty=false;
            }
            if(filterDirty)Refilter();
            if(!opened && target!=null)CheckArrival();
            if(!opened)Track();
            if(dirty && now>=saveAt && !historyWriter.Busy)Save();
            if(!settings && Application.isFocused){
                if(!gameReadySeen && !opened && native!=null && !gm.IsInSceneTransition && Time.timeScale>0 && !gm.isPaused)
                    Milestone(ref gameReadySeen,"gameplay_ready");
                Controls();
            }
            PollPhoto();
            if(pieces.Count>20 && !moved && !gm.IsInSceneTransition && (opened || Time.timeScale>0))WarmDisplay();
        }catch(Exception e){if(opened)Close();Logger.LogError(e.GetType().Name);enabled=false;patches.UnpatchSelf();}
    }
    void OnApplicationQuit(){FlushProfile();}
    void OnDestroy(){if(opened)Close();FlushProfile();ReleaseTrails();if(patches!=null)patches.UnpatchSelf();ReleaseMap();DropArt();FreePortraits();ReleasePointer();ReleasePattern();if(ringDashes)Destroy(ringDashes);foreach(var glyph in glyphs.Values)if(glyph)Destroy(glyph);glyphs.Clear();ReleaseGallery();ReleaseTerrain();inst=null;}
}
}
