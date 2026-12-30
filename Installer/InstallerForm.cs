using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;
namespace LoomOffline {
    sealed class InstallerForm:Form {
        readonly Color ink=Color.FromArgb(17,21,33),line=Color.FromArgb(73,80,102),accent=Color.FromArgb(232,207,159),snow=Color.FromArgb(243,243,247);
        readonly Font body=new Font("Microsoft YaHei UI",10f);
        readonly Button primary=new Button(),browse=new Button(),close=new Button();
        readonly Label title=new Label(),subtitle=new Label(),tag=new Label();
        readonly TextBox details=new TextBox();
        readonly Panel track=new Panel(),bar=new Panel();
        Setup opts;bool busy;string initialOp;
        internal int result=1;
        internal InstallerForm(Setup initial){
            opts=initial;initialOp=opts.operation;
            Text="织途  ·  "+(initialOp=="uninstall"?"卸载":"离线安装");
            BackColor=ink;ForeColor=snow;
            AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(584,384);
            FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
            ShowIcon=false;DoubleBuffered=true;
            AddTitle(tag,32,22,505,25,"织 途    /    互 动 地 图                                        v"+Bundle.Version,10,accent);
            AddTitle(title,29,63,527,47,initialOp=="uninstall"?"卸载织途":"准备安装",19,snow);
            AddTitle(subtitle,32,120,518,30,"本地校验   ·   备份   ·   安装   ·   复核",10,Color.FromArgb(186,201,223));
            track.SetBounds(34,160,516,4);track.BackColor=line;bar.SetBounds(0,0,0,4);bar.BackColor=accent;
            track.Controls.Add(bar);Controls.Add(track);
            details.SetBounds(34,182,516,114);details.Font=body;details.BackColor=ink;details.ForeColor=snow;
            details.BorderStyle=BorderStyle.None;details.Multiline=true;details.ReadOnly=true;details.TabStop=false;
            details.ScrollBars=ScrollBars.Vertical;Controls.Add(details);
            AddButton(browse,34,122,"选择目录",false);AddButton(close,253,103,"关闭",false);AddButton(primary,366,184,"开始",true);
            close.Click+=delegate{Close();};
            browse.Click+=delegate{
                using(var dialog=new OpenFileDialog()){
                    dialog.Filter=Setup.Exe+"|"+Setup.Exe;dialog.Title="选择平时打开的丝之歌程序";
                    dialog.CheckFileExists=true;dialog.Multiselect=false;dialog.RestoreDirectory=true;
                    if(dialog.ShowDialog(this)==DialogResult.OK){
                        opts.allowOther=false;opts.disableOld=false;opts.requested=Path.GetDirectoryName(dialog.FileName);Start();
                    }
                }
            };
            primary.Click+=delegate{
                if(opts.info.ContainsKey("status")){
                    if(opts.Status=="OLD_MAP")opts.disableOld=true;
                    if(opts.Status=="OTHER_MAP")opts.allowOther=true;
                    if(opts.Status=="RECOVERY_REQUIRED"){opts.operation="rollback";}
                    if(opts.exit==0){Close();return;}
                }
                Start();
            };
            Shown+=delegate{
                if(initialOp=="uninstall"){
                    primary.Text="确认卸载";browse.Visible=false;
                    subtitle.Text="仅移除此版本的织途插件和随包安装的地图文件";
                    ShowText("保留存档、勾选、轨迹、个人截图和其他插件。共享前置也会保留。如想返回上一版，请使用安装包中的回退命令。");
                }else Start();
            };
            FormClosing+=delegate(object s,FormClosingEventArgs e){if(busy && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
        }
        void AddTitle(Label l,int x,int y,int w,int h,string t,float pt,Color color){
            l.SetBounds(x,y,w,h);l.Font=new Font("Microsoft YaHei UI",pt,FontStyle.Bold);l.Text=t;
            l.ForeColor=color;l.TextAlign=ContentAlignment.MiddleLeft;l.AutoEllipsis=true;Controls.Add(l);
        }
        void AddButton(Button b,int x,int width,string text,bool main){
            b.SetBounds(x,315,width,40);b.Font=body;b.Text=text;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=main?accent:line;
            b.BackColor=main?accent:ink;b.ForeColor=main?ink:snow;b.Cursor=Cursors.Hand;Controls.Add(b);
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            float scale=ClientSize.Width/584f;
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(scale,scale);
            using(var p=new Pen(accent,1.1f)){
                g.DrawLine(p,544,20,544,50);
                g.DrawBezier(p,533,33,540,34,543,36,544,44);
                g.DrawBezier(p,555,33,548,34,545,36,544,44);
                g.DrawPolygon(p,new PointF[]{new PointF(544,19),new PointF(547,26),new PointF(544,32),new PointF(541,26)});
            }
        }
        void ShowText(string value){details.Text=(value??"").Replace("\r","").Replace("\n",Environment.NewLine);details.SelectionStart=0;}
        void UpdateStatus(int v,string t){bar.Width=Math.Max(1,track.Width*v/100);if(v<100)subtitle.Text=t;}
        void Start(){
            if(busy)return;
            busy=true;primary.Visible=false;close.Visible=false;browse.Visible=false;ControlBox=false;
            title.Text=opts.operation=="uninstall"?"正在卸载":opts.operation=="rollback"?"正在恢复":"正在安装";
            ShowText("操作期间请保持游戏关闭。遇到目录选择或插件冲突时，会在此处提示。");
            var job=new Setup{requested=opts.requested,operation=opts.operation,managed=opts.managed,allowOther=opts.allowOther,disableOld=opts.disableOld};
            opts=job;
            job.progress=(i,t)=>{BeginInvoke((Action)(()=>UpdateStatus(i,t)));};
            ThreadPool.QueueUserWorkItem(delegate{job.Run();BeginInvoke((Action)(()=>Finished(job)));});
        }
        void Finished(Setup s){
            result=s.exit;busy=false;ControlBox=true;primary.Visible=true;primary.Enabled=true;
            bool success=s.exit==0;
            title.Text=success?(s.Status=="VERIFIED"?"已经是完整版本":s.Status=="INSTALLED"?"安装完成":s.Status=="ROLLED_BACK"?"已还原":"卸载检查完成"):
                s.Status=="GAME_RUNNING"?"请先退出游戏":s.Status=="SELECT_GAME"?"选择游戏位置":s.Status=="OLD_MAP"||s.Status=="OTHER_MAP"?"检查其他地图插件":"暂未完成";
            subtitle.Text=success?"织途 · "+Bundle.Version+"    /    Windows x64":"选择包含 Hollow Knight Silksong.exe 的目录";
            string bodyText=s.Message;
            if(s.info.ContainsKey("backup"))bodyText+="\n\n本次备份\n"+Setup.SafeLocation(Convert.ToString(s.info["backup"]));
            if(s.Status=="OLD_MAP")bodyText+="\n继续将备份并暂时停用上面列出的旧地图，其他插件保留。";
            if(s.Status=="OTHER_MAP")bodyText+="\n选择保留后继续，两个地图插件可能有热键冲突。";
            if(s.Status=="VERIFIED")bodyText="按 M 或轻按 LB 打开地图。"+(s.info.ContainsKey("managerWarning")?"":"按 F1 打开插件设置。")+"\n"+bodyText;
            ShowText(bodyText);close.Visible=!success;
            browse.Visible=!success && s.Status!="RECOVERY_REQUIRED";
            primary.Text=success?"完成":s.Status=="OLD_MAP"?"备份停用并继续":s.Status=="OTHER_MAP"?"保留并继续":
                s.Status=="RECOVERY_REQUIRED"?"尝试恢复":s.Status=="SELECT_GAME"?"重新检测":"重试";
            if(s.Status=="SELECT_GAME")opts.requested=null;
            if(success)bar.Width=track.Width;
        }
    }
}
