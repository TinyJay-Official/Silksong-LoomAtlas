using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Threading;
using System.Diagnostics;
using System.Reflection;

[assembly: AssemblyTitle("织途地图 · 本地安装工具")]
[assembly: AssemblyCompany("LoomAtlas")]
[assembly: AssemblyProduct("织途 · 互动地图")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("0.9.15.2")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]

namespace LoomOffline {
    sealed partial class Setup {
        internal readonly Dictionary<string,object> info=new Dictionary<string,object>();
        internal string operation;
        internal bool allowOther,disableOld,managed;
        internal Action<int,string> progress;
        internal int exit=1;
        internal string Status {get{return Convert.ToString(info["status"]);}}
        internal string Message {get{return Convert.ToString(info["message"]);}}
        internal Setup(){
            info["version"]=Bundle.Version;info["ok"]=false;info["changed"]=0;info["gameLaunched"]=false;
        }
        void Notice(int p,string msg){if(progress!=null)progress(p,msg);}
        void Done(string code,string message){
            if(managerNotice.Length!=0)message+="\n\n"+managerNotice;
            info["status"]=code;info["message"]=SafeMessage(message);info["ok"]=true;exit=0;
            Notice(100,Message);
        }
        void Fail(string code,string message){
            info["status"]=code;info["message"]=SafeMessage(message);info["ok"]=false;
            exit=code=="ARGUMENTS"?2:code=="RECOVERY_REQUIRED"?4:code=="FAILED_REVERTED"?5:3;
        }
        // Paths remain local to the transaction. Do not include account or drive names in screenshots or JSON.
        internal static string SafeLocation(string folder) {
            return @"%LOCALAPPDATA%\LoomAtlas\Backups\…\"+Path.GetFileName(folder);
        }
        static string SafeMessage(string text) {
            return System.Text.RegularExpressions.Regex.Replace(text??"", @"(?im)(?:[a-z]:[\\/]|\\\\)[^\r\n]*", "[本机路径]");
        }
        internal string Output(){
            var copy=new Dictionary<string,object>(info);
            if(copy.ContainsKey("backup"))copy["backup"]=SafeLocation(Convert.ToString(copy["backup"]));
            return new JavaScriptSerializer().Serialize(copy);
        }
        List<ActionFile> checkedPlan;
        void CheckOrInstall(){
            bool writing=operation=="install";
            bool running=Running();info["gameRunning"]=running;
            if(operation!="verify")MustBeClosed();
            CheckManagerMode();InspectLoader();InspectMods();EnsureReady();
            var plan=Compare(false);
            checkedPlan=plan;
            if(plan.Count==0){
                using(var s=File.OpenRead(FileAt(Guide)))CheckLinks(s);
                Done("VERIFIED","织途 "+Bundle.Version+" 文件完整，已校验 "+Bundle.Scenes+" 张实景图。无需重复安装。");
                return;
            }
            info["planned"]=plan.Count;
            if(operation=="verify")throw new Issue("NEEDS_REPAIR","文件缺失、版本不符或前置未就绪。请在游戏关闭后执行安装或修复。");
            CheckSpace(plan);
            if(!writing){
                Done(wantLoader?"ADD_LOADER":(string)info["installed"]=="absent"?"ADD_MOD":(string)info["installed"]==Bundle.Version?"REPAIR":"UPGRADE",
                    info.ContainsKey("repairLoader")?"将补齐与本包相同的前置缺失文件，保留现有文件。":wantLoader?"已确认游戏版本，将添加离线前置、F1 设置和织途。":"可以安装或更新织途，已有兼容前置将保留。");
                return;
            }
            using(var src=new Media(this)){
                Notice(28,"校验离线组件和地图索引");
                src.Attach("Components.zip",true);
                using(var stream=src.Open(contents[Guide]))CheckLinks(stream);
                if(plan.Any(k=>k.item!=null&&k.item.group=="scenes")){
                    Notice(31,"校验新版实景图库");
                    src.Attach("Scenery.zip",true);
                }
                Apply(plan,src,"install");
            }
            Done("INSTALLED","织途 "+Bundle.Version+" 文件已写入并校验。还需启动游戏确认加载。进入存档，请先从长椅起身，再按 M 或轻按 LB，再退出游戏重新打开安装器自检。");
        }
        internal void Run(){
            info["operation"]=operation;
            try{
                if(operation=="help"){
                    info["commands"]=new[]{"--check","--install","--verify","--audit","--log","--diagnose","--uninstall","--rollback"};
                    Done("HELP","命令后可加 --json 和 --game \"游戏目录\"。--check 为只读检查。其他选项及返回值见 AI-INSTALL.md。");
                    return;
                }
                if(operation=="diagnose"){Diagnose();return;}
                Notice(1,"正在读取本地安装清单");
                ReadCatalog();
                if(operation=="audit"){Audit();return;}
                SelectGame();
                using(var one=new SourceLock(KeyOf(home))){
                    Notice(3,"核对游戏和地图版本");
                    InspectGame(operation!="rollback"&&operation!="uninstall"&&operation!="log");
                    if(operation=="log"){LogCheck();return;}
                    if(operation=="rollback"){Rollback();return;}
                    if(operation=="uninstall"){Uninstall();return;}
                    CheckOrInstall();
                }
            }catch(Issue e){Fail(e.Code,e.Message);}
            catch(UnauthorizedAccessException e){Fail("NO_ACCESS","当前用户无法读写所需目录，未尝试提权。请检查文件夹权限。\n"+e.GetType().Name);}
            catch(InvalidDataException e){Fail("INCOMPLETE_PACKAGE","压缩包校验失败。\n"+e.GetType().Name);}
            catch(IOException e){Fail("IO_ERROR","请确认路径、磁盘空间和文件占用情况。\n"+e.GetType().Name);}
            catch(Exception e){Fail("ERROR","安装未完成，请检查游戏目录和安装包。"+e.GetType().Name);}
        }
        internal static Setup Parse(string[] args,bool gui){
            var s=new Setup();
            for(int i=0;i<args.Length;i++){
                switch(args[i]){
                case "--json":break;
                case "--game":case "--root":
                    Require(i+1<args.Length && s.requested==null && !String.IsNullOrWhiteSpace(args[i+1]) && !args[i+1].StartsWith("--"),"ARGUMENTS","请指定一个游戏目录。");
                    s.requested=args[++i];break;
                case "--managed":s.managed=true;break;
                case "--disable-old-map":s.disableOld=true;break;
                case "--keep-other":s.allowOther=true;break;
                case "--check":case "--install":case "--verify":case "--audit":case "--log":case "--diagnose":case "--rollback":case "--uninstall":case "--help":
                    Require(s.operation==null,"ARGUMENTS","一次仅指定一种操作。");s.operation=args[i].Substring(2);break;
                default:throw new Issue("ARGUMENTS","无法识别的参数，请阅读 AI-INSTALL.md。");
                }
            }
#if REMOVE
            if(s.operation==null)s.operation=gui?"uninstall":"help";
            Require(s.operation!="install","ARGUMENTS","安装请使用安装织途.exe。");
#else
            if(s.operation==null)s.operation=gui?"diagnose":"check";
#endif
            return s;
        }
        [STAThread]
        static int Main(string[] args){
            bool gui=args.Length==0;Setup s;
            try{s=Parse(args,gui);}
            catch(Issue e){s=new Setup();s.Fail(e.Code,e.Message);gui=false;}
            try{using(var p=Process.GetCurrentProcess())if(p.PriorityClass==ProcessPriorityClass.Normal)p.PriorityClass=ProcessPriorityClass.BelowNormal;}catch{}
            if(gui){
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                using(var w=new InstallerForm(s)) {Application.Run(w);return w.result;}
            }
            if(s.operation!=null)s.Run();
            // ASCII for a clean JSON handoff even when Windows PowerShell uses an OEM codepage.
            string json=s.Output();
            var line=new StringBuilder();
            foreach(char ch in json)if(ch>126)line.Append("\\u").Append(((int)ch).ToString("x4"));else line.Append(ch);
            using(var writer=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false))){writer.WriteLine(line);}
            return s.exit;
        }
    }
}
