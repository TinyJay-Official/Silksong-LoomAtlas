using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace LoomOffline {
    static class Theme {
        internal static readonly Color ink=Color.FromArgb(17,22,35),surface=Color.FromArgb(29,37,54),line=Color.FromArgb(74,85,109),gold=Color.FromArgb(241,211,161),paper=Color.FromArgb(242,246,253),muted=Color.FromArgb(190,204,225),mint=Color.FromArgb(142,223,203);
        internal static void Init(Form form,int w,int h,string title){
            form.Text=title;form.BackColor=ink;form.ForeColor=paper;
            form.AutoScaleDimensions=new SizeF(96,96);form.AutoScaleMode=AutoScaleMode.Dpi;
            form.Font=new Font("Microsoft YaHei UI",10F);
            form.ClientSize=new Size(w,h);form.FormBorderStyle=FormBorderStyle.FixedSingle;
            form.MaximizeBox=false;form.ShowIcon=false;form.StartPosition=FormStartPosition.CenterScreen;
            form.AutoScroll=true;
        }
        internal static Label Label(Control form,int x,int y,int w,int h,string label,float pt,Color color,bool bold=false){
            var l=new Label{Text=label,ForeColor=color,Font=new Font("Microsoft YaHei UI",pt,bold?FontStyle.Bold:FontStyle.Regular),
                AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
            l.SetBounds(x,y,w,h);form.Controls.Add(l);return l;
        }
        internal static Button Button(Control form,int x,int y,int w,int h,string text,bool main=false){
            var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=main?gold:surface,ForeColor=main?ink:paper,Cursor=Cursors.Hand,
                UseVisualStyleBackColor=false};
            b.SetBounds(x,y,w,h);b.FlatAppearance.BorderColor=main?gold:line;
            b.FlatAppearance.MouseOverBackColor=main?Color.FromArgb(255,231,190):Color.FromArgb(49,62,86);
            b.FlatAppearance.MouseDownBackColor=main?Color.FromArgb(218,185,135):line;
            form.Controls.Add(b);return b;
        }
        internal static TextBox Readout(Control form,int x,int y,int w,int h,bool code=false){
            var bg=new Panel{BackColor=surface,Padding=new Padding(12,9,6,8)};bg.SetBounds(x,y,w,h);
            var box=new TextBox{BorderStyle=BorderStyle.None,ReadOnly=true,Multiline=true,WordWrap=true,ScrollBars=ScrollBars.Vertical,
                BackColor=surface,ForeColor=paper,Dock=DockStyle.Fill,TabStop=true,ShortcutsEnabled=true};
            if(code)box.Font=new Font("Consolas",10.3f);
            bg.Controls.Add(box);form.Controls.Add(bg);return box;
        }
        internal static void Fit(Form f){
            var area=Screen.FromControl(f).WorkingArea;
            if(f.Width<=area.Width && f.Height<=area.Height)return;
            f.AutoScrollMinSize=f.ClientSize;
            f.Size=new Size(Math.Min(f.Width+SystemInformation.VerticalScrollBarWidth,area.Width),Math.Min(f.Height,area.Height));
            f.Location=new Point(area.Left+(area.Width-f.Width)/2,area.Top+(area.Height-f.Height)/2);
        }
        internal static void Put(TextBox t,string v){
            t.Text=(v??"").Replace("\r","").Replace("\n",Environment.NewLine);t.Select(0,0);t.ScrollToCaret();
        }
    }

    sealed class ReportForm:Form {
        readonly TextBox preview;
        readonly Label status;
        readonly Button save,copy,back;
        internal ReportForm(DiagnosticReport report,string localSummary){
            SuspendLayout();
            Theme.Init(this,684,480,"织途  ·  本机诊断");
            StartPosition=FormStartPosition.CenterParent;
            Theme.Label(this,26,13,410,40,"本机诊断报告",17,Theme.gold,true);
            Theme.Label(this,490,19,170,30,"织途    "+Bundle.Version,10.5f,Theme.mint,true).TextAlign=ContentAlignment.MiddleRight;
            Theme.Label(this,28,58,626,32,localSummary,10.5f,Theme.paper,true);
            preview=Theme.Readout(this,28,103,628,228);
            preview.AccessibleName="本机诊断报告全文";
            Theme.Put(preview,Describe(report));
            Theme.Label(this,28,341,628,26,"仅保留检查结果和加载阶段，不含日志原文、路径、账号或存档。",9.5f,Theme.muted);
            status=Theme.Label(this,28,371,630,29,"报告只在本机显示。需要留存时，可复制或另存为文本。",9.7f,Theme.mint);
            copy=Theme.Button(this,28,415,148,42,"复制报告",true);
            save=Theme.Button(this,188,415,148,42,"保存为文本");
            back=Theme.Button(this,541,415,115,42,"返回");
            copy.Click+=delegate{
                try{Clipboard.SetText(preview.Text);status.Text="已将上方报告复制到剪贴板。";}
                catch{status.Text="剪贴板暂不可用，请选中上方文字后按 Ctrl+C。";}
            };
            save.Click+=delegate{Export();};
            back.Click+=delegate{Close();};
            CancelButton=back;
            Shown+=delegate{Theme.Fit(this);back.Focus();};
            ResumeLayout(true);
        }
        static string Translate(string code,string keys,string titles){
            int at=Array.IndexOf(keys.Split(' '),code);
            return at<0?code:titles.Split('|')[at];
        }
        internal static string Explain(string code){
            if(DiagnosticReport.Choice(code,DiagnosticReport.Issues))
                return Translate(code,DiagnosticReport.Issues,"找不到游戏|有多份游戏|游戏版本不匹配|未安装前置|前置待检查|前置已停用|未找到插件|无法识别插件|多份插件|插件待更新|缺地图数据|地图数据异常|缺少资源|资源校验异常|图库待补齐|多份 F1 工具|F1 工具无法识别|未装可选 F1|旧版互动地图|其他地图模组|外部管理器|无启动日志|旧日志|日志不可读|未发现插件加载|初始化未完成|插件异常|开图设置改动|目录访问受限|游戏运行中|需进一步核实");
            if(DiagnosticReport.Choice(code,DiagnosticReport.Events))
                return Translate(code,DiagnosticReport.Events,"前置启动|开始加载插件|加载 F1|跳过一份 F1|加载织途|读取图库|织途就绪|跳过织途|文件缺失|依赖异常|类型异常|权限异常|配置异常|读写异常|地图报错|插件加载流程结束|版本冲突|进入存档|收到开图请求|暂时无法开图|已成功开图|坐在长椅时开图受限");
            return Translate(code,"missing unknown invalid multiple","未找到|未确认|无法识别|多份");
        }
        static string Advice(DiagnosticReport r){
            if(r.setup=="NEEDS_REPAIR")return "退出游戏后，在安装器按提示安装、更新或修复。";
            if(r.setup!="VERIFIED" && r.setup!="GAME_RUNNING")return "请按安装器首页的检查结果核对游戏目录和前置组件。";
            if(r.log=="no_plugin")return "请核对启动的游戏目录和模组管理器中实际启用的配置。";
            if(r.log=="error")return "请核对游戏、前置与插件版本，并检查是否有多份地图插件。";
            if(r.log!="ready")return "从 Steam 进入存档，起身尝试开图，退出游戏后再重新检测。";
            if(r.events.Contains("bench_blocked"))return (r.events.Contains("map_opened")?"地图曾成功打开。":"")+"坐在长椅上时开图受限，请先起身，等角色能移动后再按地图键。";
            if(r.issues.Contains("key_changed"))return "开图配置有改动，请按自定义键，或到 F1 检查「控制」。";
            if(r.events.Contains("map_opened"))return "本次启动中已成功打开过地图。";
            return "先从长椅起身，结束对话并关闭背包和设置，再按 M 或轻按手柄 LB。";
        }
        internal static string Describe(DiagnosticReport report){
            report.LocalStatus();
            string state=Translate(report.setup,DiagnosticReport.States,"校验通过|待安装或修复|找不到游戏|多目录|版本不符|检查前置|插件冲突|外部启动|旧地图|其他地图|访问受限|未确认|检查异常|已有新版|游戏运行中");
            string start=Translate(report.log,"missing unreadable stale no_plugin loading ready error unknown","无日志|不可读|过期|未发现织途|初始化待确认|已加载|有异常|未确认");
            string manager=Translate(report.f1,"missing single duplicate unrecognized mixed unknown","未安装|已安装|多份|未识别|多版本混用|未确认");
            string notes=report.issues.Count==0?"无":String.Join("、",report.issues.ConvertAll(Explain).ToArray());
            string events=report.events.Count==0?"无本次有效记录":String.Join("、",report.events.ConvertAll(Explain).ToArray());
            return "丝之歌 · 织途地图    安装器 "+Bundle.Version+
                "\n游戏  "+Translate(report.game,"missing mismatch unknown","未发现|版本不符|未确认")+"    BepInEx  "+Explain(report.loader)+"    插件  "+Explain(report.plugin)+
                "\n文件  "+state+"    启动记录  "+start+"    F1  "+manager+
                "\n\n建议  "+Advice(report)+"\n\n提示  "+notes+"\n记录  "+events;
        }
        internal static void SaveText(string path,string content){
            string dest=Path.GetFullPath(path);
            if(!Setup.Eq(Path.GetExtension(dest),".txt") || dest.StartsWith(@"\\") || dest.IndexOf(':',2)>=0)
                throw new InvalidDataException();
            var drive=new DriveInfo(Path.GetPathRoot(dest));
            if(drive.DriveType!=DriveType.Fixed && drive.DriveType!=DriveType.Removable)
                throw new InvalidDataException();
            for(var dir=new DirectoryInfo(Path.GetDirectoryName(dest));dir!=null;dir=dir.Parent)
                if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
            using(var stream=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=new StreamWriter(stream,new UTF8Encoding(true)))writer.Write(content);
        }
        void Export(){
            using(var dialog=new SaveFileDialog()){
                dialog.Filter="文本文档 (*.txt)|*.txt";dialog.FileName="织途诊断-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt";
                dialog.DefaultExt="txt";dialog.AddExtension=true;dialog.RestoreDirectory=true;
                dialog.Title="保存本机诊断报告";dialog.OverwritePrompt=false;
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                try{
                    SaveText(dialog.FileName,preview.Text);
                    status.Text="已在本机保存上方报告。";
                }catch{
                    status.Text="请在本机可写目录选择未使用的 .txt 文件名，已有文件不会被覆盖。";
                }
            }
        }
    }
}
