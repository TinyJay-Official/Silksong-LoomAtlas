using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;

namespace LoomOffline {
    sealed partial class Setup {
        internal DiagnosticReport report;
        internal string headline="",actionHint="",localFiles="",localRuntime="",checkCode="";
        internal bool canInstall,canRollback;
        internal bool onlySettings;
        void Diagnose(){
            Notice(1,"只读检查游戏目录、加载器和织途文件");
            var check=new Setup{requested=requested,operation="verify",managed=managed};
            check.progress=(i,t)=>{if(i<100)Notice(Math.Min(78,i*3),t);};
            check.Run();
            checkCode=check.Status;
            requested=check.requested;
            home=check.home;
            info["fileCheck"]=checkCode;
            Notice(82,"核对游戏最近一次加载的阶段");
            var d=report=new DiagnosticReport();
            var tips=new List<string>();
            var status=checkCode;
            int gameCount=check.info.ContainsKey("gameCount")?(int)check.info["gameCount"]:0;
            if(status=="SELECT_GAME")status=gameCount>1?"MULTIPLE_GAMES":"NOT_FOUND";
            else if(status=="NO_ACCESS" || status=="IO_ERROR" || status=="LINK" || status=="READ_ONLY" || status=="BAD_PATH" || status=="LONG_PATH")status="ACCESS";
            else if(status=="UNKNOWN_MOD")status="DUPLICATE_MOD";
            d.setup=DiagnosticReport.Choice(status,DiagnosticReport.States)?status:"ERROR";
            bool valid=check.info.ContainsKey("gameRevision") && check.info.ContainsKey("buildMatched") && (bool)check.info["buildMatched"];
            d.game=valid?"33502":status=="VERSION_MISMATCH"?"mismatch":status=="NOT_FOUND"?"missing":"unknown";
            bool running=check.info.ContainsKey("gameRunning") && (bool)check.info["gameRunning"];
            if(running){d.Flag("game_running");tips.Add("游戏还在运行。读取到的日志可能不完整，修复前请正常退出游戏。");}
            bool stats=check.checkedPlan!=null;
            bool clean=status=="NEEDS_REPAIR" && stats && check.contents.ContainsKey(Mod) &&
                check.checkedPlan.Count(f=>f.item!=null && f.item.Primary && f.before==Separator)==check.contents.Values.Count(e=>e.Primary);
            info["firstInstall"]=clean;
            bool onlyF1=stats && check.checkedPlan.Count>0 && check.checkedPlan.All(x=>x.item!=null && x.item.group=="manager");
            onlySettings=onlyF1;
            if(onlyF1)d.setup="VERIFIED";
            if(stats){
                foreach(var f in check.checkedPlan){
                    if(f.item==null)continue;
                    var absent=f.before==Separator;
                    if(f.path==Mod){if(absent)d.Flag("plugin_missing");continue;}
                    if(clean)continue;
                    if(f.item.group=="scenes"){d.Flag("photos_incomplete");continue;}
                    if(f.path==Config+"world.json")d.Flag(absent?"world_missing":"world_invalid");
                    else if(f.item.group=="loom")d.Flag(absent?"resources_missing":"resources_invalid");
                }
                var photos=check.checkedPlan.Count(f=>f.item!=null && f.item.group=="scenes");
                if(!clean && photos!=0)tips.Add("有 "+photos+" 张实景图缺失或校验不一致，可以从解压后的安装包补齐。");
            }
            bool loggingOff=false,nonDefault=false;
            string mapKey="M";
            if(valid){
                try{
                    string file=FileAt(Loader);NoLinks(file);
                    if(!File.Exists(file)){d.loader="missing";d.Flag("loader_missing");}
                    else {
                        var asm=Identity(file);
                        d.loader=asm!=null && Eq(asm.Name,"BepInEx") ? asm.Version.ToString():"invalid";
                        if(d.loader=="invalid" || check.info.ContainsKey("repairLoader"))d.Flag("loader_invalid");
                    }
                    var config=FileAt("doorstop_config.ini");NoLinks(config);
                    if(File.Exists(config) && new FileInfo(config).Length<262144){
                        string enabled;
                        if(Ini(config).TryGetValue("enabled",out enabled) && !Eq(enabled,"true"))d.Flag("loader_disabled");
                    }
                }catch(Exception){d.Flag("access_denied");}
                try{
                    var file=FileAt(Mod);NoLinks(file);
                    if(!File.Exists(file)){d.plugin="missing";d.Flag("plugin_missing");}
                    else {
                        var asm=Identity(file);
                        if(asm==null||!Eq(asm.Name,"LoomAtlas")){d.plugin="invalid";d.Flag("plugin_invalid");}
                        else {
                            string v=check.info.ContainsKey("installed")?(string)check.info["installed"]:ShortVersion(file);
                            Version parsed;
                            if(Version.TryParse(v,out parsed)){
                                d.plugin=parsed.ToString();
                                if(parsed<new Version(Bundle.Version))d.Flag("plugin_outdated");
                                else if(parsed==new Version(Bundle.Version) && stats && check.checkedPlan.Any(f=>f.path==Mod))d.Flag("plugin_invalid");
                            }else {d.plugin="invalid";d.Flag("plugin_invalid");}
                        }
                    }
                    if(checkCode=="DUPLICATE_MOD" && d.plugin!="invalid"){
                        d.plugin="multiple";d.Flag("plugin_duplicate");
                    }
                    if(check.info.ContainsKey("settings")||stats){
                        bool multi=check.managerFiles.Count>1,unknown=check.unknownManagers.Count>0;
                        d.f1=unknown?(check.managerFiles.Count>0?"mixed":"unrecognized"):multi?"duplicate":check.managerFiles.Count==1?"single":"missing";
                        if(multi)d.Flag("f1_duplicate");
                        if(unknown)d.Flag("f1_unrecognized");
                        if(d.f1=="missing")d.Flag("f1_missing");
                    }
                    if(check.oldMaps.Count>0)d.Flag("old_map");
                    if(check.otherMaps.Count>0)d.Flag("other_map");
                }catch(Exception){d.Flag("access_denied");}
                try{
                    var cfg=FileAt("BepInEx/config/local.loomatlas.cfg");
                    var key=Setting(cfg,"控制","地图按键");
                    if(!String.IsNullOrEmpty(key) && !Eq(key,"M")){
                        d.Flag("key_changed");nonDefault=true;
                        mapKey=Regex.IsMatch(key,@"\A(?:[A-Z0-9]|F[1-9]|F1[0-9]|Tab|Space|Return|Escape|Delete|Home|End|None|Alpha\d|Keypad\d|Backspace|Insert|PageUp|PageDown|LeftShift|RightShift|[A-Z][a-z]+Arrow)\z")?key:"自定义键";
                    }
                    if(Eq(Setting(cfg,"控制","轻按左肩键打开"),"false")){
                        d.Flag("key_changed");tips.Add("已关闭轻按 LB 开图，请用键盘或检查手柄组合键。");
                    }
                    loggingOff=Eq(Setting(FileAt("BepInEx/config/BepInEx.cfg"),"Logging.Disk","Enabled"),"false");
                }catch(Exception){d.Flag("access_denied");}
                InspectLog(d);
                if(loggingOff){d.events.Clear();d.log="unknown";tips.Add("BepInEx 已关闭磁盘日志，无法凭现有日志判断最近一次启动情况。");}
                switch(d.log){
                    case "missing": d.Flag("log_missing");break;
                    case "stale": d.Flag("log_stale");break;
                    case "unreadable": d.Flag("log_unreadable");break;
                    case "no_plugin": d.Flag("plugin_not_loaded");break;
                    case "loading": d.Flag("init_incomplete");break;
                    case "error": d.Flag("plugin_error");break;
                }
            }
            if(nonDefault)tips.Add(mapKey=="None"?"键盘开图已设为 None。可在 F1 的「控制」中恢复 M。":"地图键已改为 "+mapKey+"，按 M 不会按默认方式开图。");
            if(d.events.Contains("manager_skipped")&&!d.events.Contains("manager_loaded"))
                tips.Add("日志显示配置管理器被跳过。F1 是可选设置工具，不决定地图能否使用。");
            if(check.info.ContainsKey("managerWarning"))tips.Add(Convert.ToString(check.info["managerWarning"]));
            else if(!clean && d.f1=="missing")tips.Add("未装 F1 配置管理器，仍可用地图。需要 F1 时可安装可选组件。");
            localFiles=status=="VERIFIED"||onlyF1?"织途文件完整":status=="NEEDS_REPAIR"?"文件待安装或修复":"安装检查未通过";
            bool opened=d.events.Contains("map_opened");
            bool input=d.events.Contains("open_requested");
            bool blocked=d.events.Contains("open_blocked");
            bool gameplay=d.events.Contains("gameplay_ready");
            localRuntime=d.log=="ready"?(opened?"曾成功开图":"插件已加载"):d.log=="no_plugin"?"未发现插件加载":d.log=="error"?"织途出现异常":d.log=="loading"?"未完成初始化":d.log=="missing"?"没有启动日志":d.log=="stale"?"日志已过期":d.log=="unreadable"?"无法读取日志":"启动情况待确认";
            if(d.setup=="VERIFIED" && running)d.setup="GAME_RUNNING";
            canInstall=!running && (status=="NEEDS_REPAIR"||status=="OLD_MAP"||status=="OTHER_MAP");
            canRollback=!running && checkCode=="RECOVERY_REQUIRED";
            if(status=="VERIFIED" || onlyF1){
                headline=localFiles+"  ·  "+localRuntime;
                if(d.log=="ready"){
                    if(opened)actionHint="最近一次启动中曾成功打开地图。"+(d.events.Contains("bench_blocked")?"坐在长椅上时开图受限，起身后即可重试。":"如仍有异常，可查看本机诊断结果。");
                    else if(d.events.Contains("bench_blocked"))actionHint="织途已加载。曾在长椅上尝试开图，请先起身，等角色能移动后再按"+(mapKey=="None"?"配置的手柄键":" "+mapKey)+"。无需重装。";
                    else if(blocked)actionHint="已收到开图请求。如果坐在长椅上，请先起身。对话、过场或背包结束后再试。";
                    else if(input)actionHint="收到了开图请求，但没有看到开图完成记录。请在能自由行动时再试一次。";
                    else if(!gameplay)actionHint="进入存档后请先从长椅起身，等角色能移动后再开图。主菜单不能打开地图。";
                    else actionHint="已进入存档，日志中还没有开图记录。请先从长椅起身，关闭 F1 和背包，再按 "+(mapKey=="None"?"已配置的手柄键":mapKey)+"。";
                }else if(d.log=="no_plugin")actionHint="BepInEx 已运行，未确认加载织途。请核对启动的游戏目录和模组管理器启用的配置。";
                else if(d.log=="error")actionHint="本次启动出现了与织途相关的错误。先核对加载器和游戏版本，保留其他模组，可查看本机诊断结果。";
                else if(d.log=="loading")actionHint="只看到加载的部分记录。请进入存档，等角色能移动后退出，再点重新检测。";
                else if(d.log=="unreadable")actionHint="请正常退出游戏，确认当前账户有读取 BepInEx 日志的权限。";
                else if(loggingOff)actionHint="文件已通过校验。磁盘日志关闭，无法确认游戏是否加载。";
                else actionHint="从 Steam 启动这份游戏，进入存档，从长椅起身后尝试开图，退出游戏再点重新检测。";
                if(d.log=="missing")tips.Add("若启动后仍无日志，请确认 Steam 启动的是同一份游戏，并检查前置是否启用。无需关闭安全软件。");
                if(d.log=="stale")tips.Add("已有记录来自旧版本或早于相关文件的变更，旧错误不作为本次结论。");
            }else if(clean){
                headline="首次安装织途";
                actionHint=(running?"请先退出游戏。":"确认游戏版本后，点击「一键安装」。")+
                    "本包已备好地图、任务说明和 "+Bundle.Scenes+" 张实景图。";
                tips.Add((check.wantLoader?"将安装所需的 BepInEx 前置。":"沿用已有的 BepInEx 前置。")+
                    (check.wantManager?"将一并安装 F1 配置管理器。":"保留已有的配置管理器。"));
                tips.Add("保留存档和其他模组。安装后进入存档，先起身，再按 M 或轻按手柄 LB 开图。");
                if(check.info.ContainsKey("repairLoader"))tips.Add("已确认本包同版本的前置不完整，只会补齐缺少的组件。");
            }else if(status=="NEEDS_REPAIR"){
                headline=d.plugin=="missing"?"尚未安装织途":d.issues.Contains("plugin_outdated")?"可以更新织途":"有文件需要修复";
                if(d.plugin==Bundle.Version && d.issues.Contains("plugin_invalid")){
                    headline="当前插件与此安装包不同";
                    tips.Add("同版本的不同发行包也可能出现差异。如果地图正常，无需切换版本。");
                }
                actionHint="可从当前离线包补齐或更新 "+check.checkedPlan.Count+" 个文件，保留存档、筛选和其他插件。";
                if(d.issues.Contains("world_missing")||d.issues.Contains("resources_missing"))tips.Add("只有 DLL 无法显示完整地图，还需要地图数据和索引。");
                if(check.info.ContainsKey("repairLoader"))tips.Add("确认了同版前置的缺失项，只补缺失文件。");
            }else{
                actionHint=check.Message;
                switch(status){
                    case "NOT_FOUND":headline="请选择游戏目录";d.Flag("game_missing");break;
                    case "MULTIPLE_GAMES":headline="找到了多份游戏";d.Flag("game_multiple");break;
                    case "VERSION_MISMATCH":headline="请核对游戏版本";d.Flag("game_mismatch");break;
                    case "CHECK_LOADER":headline=d.issues.Contains("loader_disabled")?"前置已被停用":"请检查 BepInEx 前置";
                        if(!d.issues.Contains("loader_disabled")&&!d.issues.Contains("loader_missing"))d.Flag("loader_invalid");break;
                    case "DUPLICATE_MOD":headline="请核对织途 DLL";break;
                    case "OLD_MAP":headline="发现旧互动地图";d.Flag("old_map");break;
                    case "OTHER_MAP":headline="可能存在地图热键冲突";d.Flag("other_map");break;
                    case "MANAGED_PROFILE":headline="请核对模组管理器配置";d.Flag("managed_profile");break;
                    case "NEWER_VERSION":headline="已安装更新版本";break;
                    case "ACCESS":headline="未能访问所需目录";d.Flag("access_denied");break;
                    case "INCOMPLETE_PACKAGE":headline="请完整解压安装包";d.Flag("resources_missing");break;
                    case "RECOVERY_REQUIRED":headline="上次安装没有完成";d.Flag("unknown");break;
                    default:headline="本次检查暂未完成";d.Flag("unknown");break;
                }
            }
            var lines=new List<string>{actionHint};
            if(valid && !clean)lines.Add("前置 "+ReportForm.Explain(d.loader)+"    ·    织途 "+ReportForm.Explain(d.plugin)+"    ·    "+localRuntime);
            lines.AddRange(tips);
            info["diagnostic"]=d.LocalStatus();
            info["heading"]=headline;info["canInstall"]=canInstall;info["changed"]=0;
            Done("DIAGNOSED",String.Join("\n\n",lines.ToArray()));
        }
    }
}
