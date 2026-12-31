using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;

namespace LoomOffline {
    sealed partial class Setup {
        // Bounded, local parsing. Never serialize a line or match from disk.
        sealed class RunLog {
            internal bool load,ready,photos,world,error,previous,chain,appended,started,partial;
            internal bool pluginSkipped;
            internal string status="missing";
            internal readonly DiagnosticReport data;
            internal RunLog(DiagnosticReport data){this.data=data;}
            static readonly Regex VersionLine=new Regex(@"\bLoading \[织途 · 互动地图 ([0-9]{1,10}(?:\.[0-9]{1,10}){1,3})\]",RegexOptions.CultureInvariant);
            static readonly Regex Header=new Regex(@"^\[Message\s*:\s*BepInEx\]\s+BepInEx\s+\d+\.\d+\.",RegexOptions.CultureInvariant);
            void Line(string line){
                if(line.Length==0 || line.Length>8192)return;
                if(Header.IsMatch(line)){
                    load=ready=photos=world=error=previous=chain=pluginSkipped=false;
                    data.events.Clear();
                    started=true;
                    data.Step("loader_started");return;
                }
                if(line.IndexOf("Chainloader started",StringComparison.OrdinalIgnoreCase)>=0)data.Step("chain_started");
                if(line.IndexOf("Chainloader startup complete",StringComparison.OrdinalIgnoreCase)>=0){chain=true;data.Step("chain_complete");}
                if(line.Contains("Loading [Configuration Manager "))data.Step("manager_loaded");
                if(line.Contains("Skipping [Configuration Manager "))data.Step("manager_skipped");
                var m=VersionLine.Match(line);
                if(m.Success){
                    string version=m.Groups[1].Value;
                    var actual=data.plugin;
                    previous=version!=Bundle.Version;
                    if(actual!="unknown" && actual!="missing" && actual!="multiple" && actual!="invalid")
                        previous=version!=actual;
                    load=true;data.Step("map_loading");
                }
                bool ours=line.Contains("织途")||line.Contains("Loom.Atlas")||line.Contains("LoomAtlas")||line.Contains("local.loomatlas");
                if(!ours)return;
                if(line.Contains("Skipping [织途") || line.Contains("Could not load [织途") || line.Contains("Could not load file or assembly 'LoomAtlas")){
                    pluginSkipped=true;data.Step("map_skipped");
                    if(line.Contains("newer version")||line.Contains("incompatible"))data.Step("version_conflict");
                    if(line.IndexOf("dependenc",StringComparison.OrdinalIgnoreCase)>=0)data.Step("dependency_error");
                }
                if(line.Contains("织途独立加载，房间 ")&&line.Contains("记录 ")){ready=true;data.Step("map_ready");}
                if(line.Contains("实景图索引 "+Bundle.Pins+" 个点位") && line.Contains("实景关联 "+Bundle.Links+" 条")){photos=true;data.Step("photos_indexed");}
                if(line.Contains("定位点")&&line.Contains("房间"))world=true;
                int stage=line.IndexOf("织途自检 ",StringComparison.Ordinal);
                if(stage>=0){
                    string s=line.Substring(stage+"织途自检 ".Length).Trim();
                    if(DiagnosticReport.Choice(s,"gameplay_ready open_requested open_blocked map_opened bench_blocked"))data.Step(s);
                }
                if(line.Contains("[Error")||line.Contains("[Fatal")||line.Contains("Exception")||line.Contains("无法打开")){
                    error=true;
                    if(line.Contains("FileNotFound")||line.Contains("DirectoryNotFound")||line.Contains("找不到文件"))data.Step("file_missing");
                    else if(line.Contains("TypeLoad")||line.Contains("MissingMethod")||line.Contains("MissingField"))data.Step("type_error");
                    else if(line.Contains("Unauthorized")||line.Contains("拒绝访问"))data.Step("access_error");
                    else if(line.Contains("IOException"))data.Step("io_error");
                    else if(line.Contains("Config")||line.Contains(".cfg"))data.Step("config_error");
                    else if(line.IndexOf("dependenc",StringComparison.OrdinalIgnoreCase)>=0)data.Step("dependency_error");
                    data.Step("map_error");
                }
            }
            static void ReadRange(FileStream stream,long start,int size,Action<string> use,bool ignoreLeading){
                byte[] bytes=new byte[size];stream.Position=start;
                int used=0;
                while(used<size){int n=stream.Read(bytes,used,size-used);if(n<=0)break;used+=n;}
                using(var sr=new StringReader(Encoding.UTF8.GetString(bytes,0,used).TrimStart('\uFEFF'))){
                    if(ignoreLeading)sr.ReadLine();
                    string line;
                    while((line=sr.ReadLine())!=null)use(line);
                }
            }
            internal void Inspect(string path,DateTime newest,bool present){
                NoLinks(path);
                if(!File.Exists(path)){data.log="missing";return;}
                var stamp=File.GetLastWriteTimeUtc(path);
                using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    const int chunk=1024*1024;
                    var length=file.Length;
                    if(length<=3*chunk)ReadRange(file,0,(int)length,Line,false);
                    else {
                        partial=true;
                        ReadRange(file,0,chunk,Line,false);
                        if(appended)started=false;
                        ReadRange(file,length-2*chunk,2*chunk,Line,true);
                    }
                }
                if(!present || stamp<newest || previous || stamp>DateTime.UtcNow.AddMinutes(10) || (appended && partial && !started)){
                    status="stale";data.events.Clear();
                }else if(error && (!pluginSkipped || !ready || data.events.Contains("type_error")))status="error";
                else if(ready && load)status="ready";
                else if(load||ready)status="loading";
                else if(started||chain||pluginSkipped||data.events.Contains("chain_started"))status="no_plugin";
                else status="unknown";
                data.log=status;
            }
        }
        DateTime NewestFile(){
            DateTime newest=DateTime.MinValue;
            foreach(var rel in new[]{Mod,Config+"world.json",Config+"placements.json",Guide,Loader,"doorstop_config.ini","winhttp.dll"}){
                var p=FileAt(rel);NoLinks(p);
                if(File.Exists(p)){
                    var d=File.GetLastWriteTimeUtc(p);if(d>newest)newest=d;
                }
            }
            return newest;
        }
        static string Setting(string path,string section,string name){
            NoLinks(path);
            if(!File.Exists(path)||new FileInfo(path).Length>256*1024)return null;
            var inside=false;
            foreach(string raw in File.ReadLines(path,Encoding.UTF8)){
                var s=raw.Trim();
                if(s.StartsWith("[")){inside=Eq(s,"["+section+"]");continue;}
                if(!inside||s.Length==0||s.StartsWith("#")||s.StartsWith(";"))continue;
                int at=s.IndexOf('=');
                if(at>0&&Eq(s.Substring(0,at).Trim(),name))return s.Substring(at+1).Trim();
            }
            return null;
        }
        RunLog InspectLog(DiagnosticReport d){
            var r=new RunLog(d);
            try{
                r.appended=Eq(Setting(FileAt("BepInEx/config/BepInEx.cfg"),"Logging.Disk","AppendLog"),"true");
                r.Inspect(FileAt("BepInEx/LogOutput.log"),NewestFile(),File.Exists(FileAt(Mod)));
            }catch(Exception){d.events.Clear();d.log=r.status="unreadable";}
            return r;
        }
        void LogCheck(){
            var d=new DiagnosticReport{plugin=Bundle.Version};
            var r=InspectLog(d);
            if(r.status=="missing"){Done("NO_LOG","没有启动日志。请从 Steam 进入存档后退出，再运行检查。");return;}
            if(r.status=="unreadable")throw new Issue("LOG_REVIEW","当前无法读取日志。关闭游戏后再检查。");
            bool matches=r.status=="ready" && DiskHash(FileAt(Mod))==contents[Mod].hash;
            info["logMatches"]=matches;info["photoLog"]=matches&&r.photos;info["mapLog"]=matches&&r.world;
            info["logWarning"]=r.status=="error";info["logStatus"]=r.status;info["events"]=d.events.ToArray();
            if(r.status=="error")throw new Issue("LOG_REVIEW","发现本次启动中与织途相关的异常。请在安装器查看诊断报告。");
            if(!matches){Done("NO_CURRENT_LOG",r.status=="loading"?"只读到开始加载，尚未确认初始化完成。":"未找到本次安装后的完整加载记录。请先进入存档再检查。");return;}
            Done("LOADED","本次启动日志确认织途 "+Bundle.Version+" 已初始化。"+(r.photos?"已载入图库索引。":"未确认图库索引。")+(d.events.Contains("map_opened")?"已成功打开过地图。":""));
        }
    }
}
