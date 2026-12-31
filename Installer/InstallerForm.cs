using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace LoomOffline {
    sealed class InstallerForm:Form {
        readonly Button primary,browse,close,diagnostics,refresh;
        readonly Label title,subtitle,pathHint;
        readonly TextBox details;
        readonly Panel track=new Panel(),bar=new Panel();
        readonly bool remove;
        Setup opts;
        bool busy;
        string next;
        internal int result=1;
        internal InstallerForm(Setup initial){
            opts=initial;remove=opts.operation=="uninstall";
            SuspendLayout();
            Theme.Init(this,690,476,"织途地图  ·  "+(remove?"卸载":"安装与检测"));
            DoubleBuffered=true;
            Theme.Label(this,27,15,432,32,"织 途 地 图    /    "+(remove?"安全卸载":"安装与检测"),11.1f,Theme.gold,true);
            var version=Theme.Label(this,509,15,151,32,"v"+Bundle.Version,10.5f,Theme.gold,true);
            version.TextAlign=ContentAlignment.MiddleRight;
            title=Theme.Label(this,24,56,642,45,remove?"卸载织途":"正在检查游戏文件",17.3f,Theme.paper,true);
            subtitle=Theme.Label(this,28,105,633,28,"",9.9f,Theme.muted);
            track.SetBounds(29,140,632,4);track.BackColor=Theme.line;bar.SetBounds(0,0,1,4);bar.BackColor=Theme.gold;
            track.Controls.Add(bar);Controls.Add(track);
            pathHint=Theme.Label(this,28,151,632,28,"",9.4f,Theme.muted);
            pathHint.AutoEllipsis=true;
            details=Theme.Readout(this,28,185,634,161);
            details.AccessibleName="本机检查结果和建议";
            Theme.Label(this,28,354,634,35,remove?"存档、方案、个人轨迹及其他模组均保留。":"仅在本机检测。进入存档后请先从长椅起身，再按地图键。",9.4f,Theme.muted);
            browse=Theme.Button(this,28,405,104,43,"选择目录");
            refresh=Theme.Button(this,141,405,108,43,"重新检测");
            diagnostics=Theme.Button(this,258,405,124,43,"诊断报告");
            close=Theme.Button(this,391,405,87,43,"关闭");
            primary=Theme.Button(this,487,405,175,43,"一键安装",true);
            close.Click+=delegate{Close();};
            refresh.Click+=delegate{Run("diagnose",false,false);};
            browse.Click+=delegate{
                using(var dialog=new OpenFileDialog()){
                    dialog.Filter=Setup.Exe+"|"+Setup.Exe;dialog.Title="选择平时启动的游戏程序";
                    dialog.CheckFileExists=true;dialog.Multiselect=false;dialog.RestoreDirectory=true;
                    if(dialog.ShowDialog(this)==DialogResult.OK){
                        opts.requested=Path.GetDirectoryName(dialog.FileName);
                        if(remove)PromptRemove();else Run("diagnose",false,false);
                    }
                }
            };
            diagnostics.Click+=delegate{
                if(!busy && opts.report!=null)using(var w=new ReportForm(opts.report,opts.headline))w.ShowDialog(this);
            };
            primary.Click+=delegate{
                if(busy)return;
                if(next=="finish"){Close();return;}
                if(next=="report"){diagnostics.PerformClick();return;}
                if(next=="browse"){browse.PerformClick();return;}
                if(next=="rollback" && MessageBox.Show(this,"确认按上次安装备份恢复？恢复前将核对文件。","确认恢复",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                bool keep=opts.allowOther,disable=opts.disableOld;
                if(next=="install"){
                    string code=opts.operation=="diagnose"?opts.checkCode:opts.Status;
                    if(code=="OLD_MAP"){
                        if(MessageBox.Show(this,"将备份并停用列出的旧地图插件，再安装织途。继续吗？","确认处理旧地图",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                        disable=true;
                    }
                    if(code=="OTHER_MAP"){
                        if(MessageBox.Show(this,"保留当前地图模组并继续安装？两个模组的热键可能冲突。","保留其他地图",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                        keep=true;
                    }
                }
                Run(next,keep,disable);
            };
            Shown+=delegate{Theme.Fit(this);if(remove)PromptRemove();else Run("diagnose",false,false);};
            FormClosing+=delegate(object s,FormClosingEventArgs e){if(busy&&e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
            ResumeLayout(true);
        }
        void PromptRemove(){
            primary.Visible=true;close.Visible=true;diagnostics.Visible=refresh.Visible=false;
            primary.Text="确认卸载";next="uninstall";browse.Visible=true;
            title.Text="卸载织途地图";subtitle.Text="仅移除与本版校验值一致的地图插件和随包安装的地图资源";
            pathHint.Text=opts.requested!=null?"已选择本机游戏目录":"默认识别 Steam 中的游戏，或点击「选择目录」指定游戏。";
            Theme.Put(details,"不会移除 BepInEx 和 F1 设置工具。修改过的文件将保留。若要退回上一版本，请按照说明使用安装包的回退命令。");
        }
        void Meter(int n,string msg){
            if(n>=100)return;
            bar.Width=Math.Max(1,track.Width*n/100);subtitle.Text=msg;
        }
        void Run(string operation,bool keep,bool disable){
            if(busy)return;
            busy=true;ControlBox=false;
            browse.Visible=primary.Visible=close.Visible=diagnostics.Visible=refresh.Visible=false;
            var s=new Setup{requested=opts.requested,operation=operation,allowOther=keep,disableOld=disable,managed=opts.managed};
            opts=s;
            title.Text=operation=="diagnose"?"正在检查游戏和启动记录":operation=="uninstall"?"正在卸载":operation=="rollback"?"正在恢复":"正在安装并校验";
            pathHint.Text=s.requested!=null?"正在核对所选游戏目录":"正在查找 Steam 安装位置";
            Meter(1,"准备中");
            Theme.Put(details,operation=="diagnose"?"检查游戏版本、BepInEx、地图文件、实景图库及最近的加载记录。\n\n本次检查不会修改游戏。":"操作期间请保持游戏关闭。遇到不兼容的文件时会停止并提示。");
            s.progress=(i,t)=>{if(!IsDisposed&&IsHandleCreated)BeginInvoke((Action)(()=>Meter(i,t)));};
            ThreadPool.QueueUserWorkItem(delegate{
                s.Run();Setup check=null;
                if((operation=="install" || operation=="rollback") && !remove){
                    check=new Setup{operation="diagnose",requested=s.requested};check.Run();
                }
                if(IsDisposed||!IsHandleCreated)return;
                try{BeginInvoke((Action)(()=>Finished(s,check)));}catch(InvalidOperationException){}
            });
        }
        void Finished(Setup s,Setup check){
            result=s.exit;busy=false;ControlBox=true;bar.Width=track.Width;
            if(check!=null && check.exit==0 && check.report!=null){
                s.report=check.report;s.headline=check.headline;
            }
            bool success=s.exit==0;
            title.Text=s.operation=="diagnose" && success?s.headline:success?
                (s.Status=="VERIFIED"?"文件已完整":s.Status=="INSTALLED"?"文件安装完成  ·  待进游戏确认":s.Status=="ROLLED_BACK"?"已按备份恢复":"卸载检查完成"):
                s.Status=="GAME_RUNNING"?"请先退出游戏":s.Status=="SELECT_GAME"?"选择游戏位置":s.Status=="OLD_MAP"||s.Status=="OTHER_MAP"?"检查其他地图插件":"暂未完成";
            pathHint.Text=s.home!=null && s.checkCode!="SELECT_GAME" && s.Status!="SELECT_GAME"?"已选择本机游戏目录    ·    如需切换，请点击「选择目录」":"请确认包含 Hollow Knight Silksong.exe 的游戏文件夹";
            string detail=s.Message;
            if(s.info.ContainsKey("backup"))detail+="\n\n本次备份\n"+Setup.SafeLocation(Convert.ToString(s.info["backup"]));
            if(s.Status=="SELECT_GAME" || s.checkCode=="SELECT_GAME")opts.requested=null;
            primary.Visible=true;close.Visible=true;
            browse.Visible=s.Status!="RECOVERY_REQUIRED" && s.checkCode!="RECOVERY_REQUIRED" && !(remove&&success);
            refresh.Visible=!remove;
            diagnostics.Visible=!remove && s.report!=null;
            if(s.operation=="diagnose" && success){
                bool warning=s.report.log!="ready" || s.report.setup!="VERIFIED";
                subtitle.Text=warning?"本机自检已完成    ·    查看下方建议，或打开「诊断报告」":"本机自检已完成    ·    安装与最新启动记录都已核对";
                next=s.canRollback?"rollback":s.canInstall?"install":s.checkCode=="SELECT_GAME"?"browse":"finish";
                primary.Text=s.canRollback?"按备份恢复":s.canInstall?
                    (s.checkCode=="OLD_MAP"?"备份停用并继续":s.checkCode=="OTHER_MAP"?"保留并继续":s.report.issues.Contains("plugin_missing")?"一键安装":s.report.issues.Contains("plugin_outdated")?"安装更新":"一键检测并修复"):
                    next=="browse"?"选择游戏":"完成";
                if(next=="browse")browse.Visible=false;
                if(s.onlySettings && s.canInstall)primary.Text="补装 F1 设置";
                if(next=="finish")close.Visible=false;
            }else{
                subtitle.Text=success?(remove?"已完成本机卸载检查":"校验只确认文件状态，游戏内加载请再检测"):"以下是安装器返回的本机信息";
                next=success?"finish":s.Status=="RECOVERY_REQUIRED"?"rollback":s.Status=="SELECT_GAME"?"browse":
                    s.Status=="OLD_MAP"||s.Status=="OTHER_MAP"?"install":remove?"uninstall":"diagnose";
                primary.Text=success?"完成":next=="browse"?"选择游戏":s.Status=="OLD_MAP"?"备份停用并继续":s.Status=="OTHER_MAP"?"保留并继续":
                    next=="rollback"?"按备份恢复":remove?"重试":"再检查";
                if(success)close.Visible=false;
                if(next=="browse")browse.Visible=false;
                if(next=="diagnose")refresh.Visible=false;
            }
            Theme.Put(details,detail);primary.Focus();
        }
    }
}
