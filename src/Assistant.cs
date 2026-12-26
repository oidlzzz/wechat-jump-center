using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Diagnostics;

namespace Landing {
    class Assistant:Form {
        static readonly Color Dark=Color.FromArgb(15,44,48), Teal=Color.FromArgb(0,116,95), Quiet=Color.FromArgb(78,100,104), Pale=Color.FromArgb(224,240,235);
        readonly Timing timing=new Timing();
        readonly Button play=new Button(),once=new Button(),preview=new Button(),minus=new Button(),plus=new Button(),reset=new Button(),records=new Button();
        readonly History history=new History();
        readonly CheckBox learn=new CheckBox(),direct=new CheckBox();
        readonly Label message=new Label();
        readonly float z;
        volatile bool running,stop;
        volatile bool closePending;
        bool autoLearn=true,viewingHistory,checking,windowInput;
        Frame last;
        Bitmap picture;
        int jumps,rechecks;
        double? error;
        bool hasF8,hasF9;
        string hint="进入游戏后，先点「预览」确认圆圈位置";
        public Assistant(){
            AutoScaleMode=AutoScaleMode.None;
            DoubleBuffered=true;
            using(var g=CreateGraphics()) z=Math.Max(.82f,Math.Min(g.DpiX/96f,(Screen.FromHandle(Handle).WorkingArea.Height-50)/605f));
            Font=new Font("Microsoft YaHei UI",10*z,FontStyle.Regular,GraphicsUnit.Pixel);
            Text="落点助手 · 跳一跳";BackColor=Color.FromArgb(243,247,246);
            FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
            StartPosition=FormStartPosition.Manual;
            ClientSize=new Size(P(384),P(600));
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            PositionBesideGame();
            timing.Load();
            Btn(play,"开始连跳",18,470,164,46,true,14);
            Btn(once,"单跳",191,470,87,46,false,14);
            Btn(preview,"预览",287,470,79,46,false,14);
            Btn(minus,"−",131,398,34,32,false,18);
            Btn(plus,"＋",231,398,34,32,false,16);
            Btn(reset,"恢复默认",275,398,83,32,false,12);
            learn.Bounds=Box(27,434,110,26);learn.Text="自动校准";learn.Font=Ft(13,false);
            learn.BackColor=Color.White;learn.ForeColor=Dark;learn.Checked=true;Controls.Add(learn);
            direct.Bounds=Box(138,434,134,26);direct.Text="不移动鼠标";direct.Font=Ft(13,false);
            direct.BackColor=Color.White;direct.ForeColor=Dark;direct.Checked=true;Controls.Add(direct);
            message.Bounds=Box(16,522,352,42);message.Font=Ft(13,false);message.TextAlign=ContentAlignment.MiddleCenter;message.ForeColor=Dark;
            message.Text=hint; Controls.Add(message);
            direct.CheckedChanged+=delegate{Notify(direct.Checked?"仅向游戏窗口发送按压，需保持游戏在前台":"兼容模式会使用鼠标，按压时请勿切换窗口");};
            play.Click+=delegate{Begin(2);};once.Click+=delegate{Begin(1);};preview.Click+=delegate{Begin(0);};
            minus.Click+=delegate{Adjust(-.02);};plus.Click+=delegate{Adjust(.02);};
            reset.Click+=delegate{timing.Reset(Timing.Initial);error=null;Notify(timing.Save()?"已恢复默认力度":"本次已恢复，未能写入本地设置");};
            Btn(records,"运行记录",275,433,83,24,false,12);
            records.Click+=delegate{ShowRecords();};
            Shown+=delegate{
                hasF8=Desktop.RegisterHotKey(Handle,8,0x4000,119);
                hasF9=Desktop.RegisterHotKey(Handle,9,0x4000,120);
                Invalidate();
            };
            FormClosing+=delegate(object o,FormClosingEventArgs e) {
                if(running) {stop=true;closePending=true;e.Cancel=true;}
            };
            FormClosed+=delegate{
                if(hasF8)Desktop.UnregisterHotKey(Handle,8);
                if(hasF9)Desktop.UnregisterHotKey(Handle,9);
                if(picture!=null)picture.Dispose();
            };
        }
        void PositionBesideGame(){
            Rectangle a=Screen.PrimaryScreen.WorkingArea;
            Location=new Point(a.Left+P(32),a.Top+P(32));
            try{
                Rectangle r=Desktop.GetBounds(Desktop.FindGame());
                a=Screen.FromRectangle(r).WorkingArea;
                int left=r.Left-Width-P(22),right=r.Right+P(22);
                int x=left>=a.Left?left:right+Width<=a.Right?right:a.Left+P(8);
                Location=new Point(x,Math.Max(a.Top,Math.Min(a.Bottom-Height,r.Top+(r.Height-Height)/2)));
            }catch{}
        }
        int P(float n){return (int)Math.Round(n*z);}
        Rectangle Box(int x,int y,int w,int h){return new Rectangle(P(x),P(y),P(w),P(h));}
        Font Ft(int size,bool bold){return new Font("Microsoft YaHei UI",size*z,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
        void Btn(Button b,string s,int x,int y,int w,int h,bool strong,int font){
            b.Text=s;b.BackColor=strong?Teal:Pale;b.ForeColor=strong?Color.White:Teal;
            b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Font=Ft(font,true);b.Cursor=Cursors.Hand;
            b.Bounds=Box(x,y,w,h);b.TabStop=false;
            Controls.Add(b);
        }
        void Adjust(double d){
            timing.Rate=Math.Max(3.4,Math.Min(5.5,timing.Rate+d));timing.Count=2;
            Notify(timing.Save()?"力度已调整，跳短加大，跳远减小":"已调整，未能写入本地设置");
        }
        void Notify(string s){message.Text=s;Invalidate();}
        void ShowRecords(){
            if(running||viewingHistory)return;
            viewingHistory=true;
            try{
                using(Form dlg=new Form()){
                    dlg.Text="运行记录 · 落点助手";
                    dlg.StartPosition=FormStartPosition.CenterParent;
                    dlg.Icon=Icon;dlg.MinimizeBox=false;dlg.MaximizeBox=false;
                    dlg.ClientSize=new Size(P(520),P(390));dlg.BackColor=BackColor;
                    Label info=new Label();
                    info.Text="最近 300 条记录，仅保存在本机。偏差为正代表跳远，为负代表跳短。";
                    info.Bounds=Box(13,12,496,30);info.Font=Ft(12,false);info.ForeColor=Quiet;
                    info.TextAlign=ContentAlignment.MiddleLeft;
                    TextBox list=new TextBox();
                    list.Multiline=true;list.ReadOnly=true;list.ScrollBars=ScrollBars.Vertical;
                    list.Bounds=Box(14,49,492,326);list.Font=Ft(13,false);
                    list.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
                    list.BackColor=Color.White;list.ForeColor=Dark;list.BorderStyle=BorderStyle.FixedSingle;
                    list.Text=history.Text;list.SelectionStart=0;list.SelectionLength=0;
                    dlg.Controls.Add(list);dlg.Controls.Add(info);
                    dlg.ShowDialog(this);
                }
            }finally{viewingHistory=false;}
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==0x0312){
                IntPtr front=Desktop.GetForegroundWindow();
                if(running||front==Handle||Desktop.IsGame(front)){
                    if(m.WParam.ToInt32()==8)Begin(2);
                    if(m.WParam.ToInt32()==9&&!running)Begin(1);
                }
            }
            base.WndProc(ref m);
        }
        void Begin(int mode) {
            if(viewingHistory)return;
            if(running){stop=true;Notify("正在停止…");return;}
            IntPtr h=Desktop.FindGame();
            if(h==IntPtr.Zero){
                history.Add("暂停 · 未找到可用的游戏窗口");
                Notify("请打开电脑版微信「跳一跳」，不要最小化");return;
            }
            stop=false;running=true;checking=false;rechecks=0;autoLearn=learn.Checked;windowInput=direct.Checked;
            UpdateButtons();
            Notify("正在确认游戏窗口…");
            Desktop.SetForegroundWindow(h);
            Thread worker=new Thread(new ThreadStart(delegate{Run(h,mode);}));
            worker.IsBackground=true;worker.Start();
        }
        void UpdateButtons(){
            play.Text=running?"停止":"开始连跳"; play.BackColor=running?Color.FromArgb(163,65,47):Teal;
            direct.Enabled=records.Enabled=learn.Enabled=minus.Enabled=plus.Enabled=reset.Enabled=once.Enabled=preview.Enabled=!running;
            Invalidate();
        }
        bool Cancelled(){return stop||Desktop.Stopped();}
        void Wait(int millis,IntPtr h) {
            Stopwatch sw=Stopwatch.StartNew();
            while(sw.ElapsedMilliseconds<millis){
                if(Cancelled())throw new OperationCanceledException();
                if(Desktop.GetForegroundWindow()!=h)throw new Exception("窗口失焦，已暂停");
                Thread.Sleep(14);
            }
        }
        void ShowFrame(Frame f,string msg){
            Invoke(new Action(delegate{
                if(f!=null && f!=last){
                    if(picture!=null)picture.Dispose();
                    last=f;
                    picture=new Bitmap(400,f.H,PixelFormat.Format32bppRgb);
                    BitmapData b=picture.LockBits(new Rectangle(0,0,400,f.H),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
                    try{Marshal.Copy(f.C,0,b.Scan0,f.C.Length);}
                    finally{picture.UnlockBits(b);}
                }
                Notify(msg);
            }));
        }
        Frame StableFrame(IntPtr h,Rectangle r,Frame before,Frame first=null){
            FrameGate gate=new FrameGate(before);
            Frame f=null;
            Stopwatch timer=Stopwatch.StartNew();
            long update=first==null?520:0;
            bool retry=false;int results=0;
            while(timer.ElapsedMilliseconds<6200){
                if(Cancelled())throw new OperationCanceledException();
                f=first??Desktop.Read(h,r); first=null;
                results=f.Ended?results+1:0;
                if(results>=2)throw new Exception("本局已结束，请先手动再玩一局");
                if(gate.Accept(f)){
                    if(retry)Invoke(new Action(delegate{
                        checking=false;
                        history.Add("复核成功 · "+f.Method+" · "+gate.Seen+" 帧");
                    }));
                    return f;
                }
                if(timer.ElapsedMilliseconds>=update){
                    if(!retry){
                        Invoke(new Action(delegate{checking=true;rechecks++;}));
                        retry=true;
                    }
                    update=timer.ElapsedMilliseconds+520;
                    ShowFrame(f.Pawn?f:null,gate.Why+"，自动重试中…");
                }
                Wait(timer.ElapsedMilliseconds<1500?92:165,h);
            }
            if(f!=null&&f.Pawn)ShowFrame(f,"已暂停");
            if(windowInput&&before!=null&&f!=null&&f.Ready&&!f.Advanced(before))
                throw new Exception("画面未变，请取消勾选「不移动鼠标」后再试");
            throw new Exception(gate.Why+"，重试 6 秒后暂停");
        }
        void Run(IntPtr h,int mode){
            string result="已停止";
            string kind=mode==0?"预览":mode==1?"单跳":"连跳";
            int startCount=jumps;
            string pending=null;
            try{
                Thread.Sleep(190);
                for(int k=0;k<14&&Desktop.GetForegroundWindow()!=h;k++){if(Cancelled())throw new OperationCanceledException();Thread.Sleep(55);}
                if(Desktop.GetForegroundWindow()!=h)throw new Exception("请先点游戏标题栏，再用快捷键操作");
                Rectangle r=Desktop.GetBounds(h);
                Frame before=null;
                Frame f=StableFrame(h,r,before);
                if(mode==0){
                    ShowFrame(f,"橙点为起点，绿圈为目标中心");
                    result=(f.ShortHop?"短跳 · ":"")+f.Method+"已确认，预览未按压";
                    return;
                }
                while(true){
                    // Allow a delayed center marker or a second camera motion
                    // to settle. Never fire from the stale preview.
                    for(int check=0;;check++){
                        ShowFrame(f,(f.ShortHop?"短跳 · ":"")+"准备按压 "+timing.Duration(f).ToString("0")+" 毫秒");
                        Wait(115,h);
                        Frame latest=Desktop.Read(h,r);
                        if(latest.Stable(f)&&latest.Advanced(before)){
                            f=latest;break;
                        }
                        if(check>=3)throw new Exception("按压前画面持续变化，已暂停");
                        f=StableFrame(h,r,before,latest);
                    }
                    double ms=timing.Duration(f);
                    double elapsed=Desktop.Hold(h,r,ms,windowInput,Cancelled,delegate{return closePending;});
                    timing.MeasureOverhead(ms,elapsed);
                    pending=String.Format("第 {0} 跳 · {1} · {2} · {3:0.0} px · 实按 {4:0} ms，预计 {5:0} ms",jumps+1,
                        windowInput?"窗口":"鼠标",f.Method,f.Aim,elapsed,ms);
                    Invoke(new Action(delegate{jumps++;error=null;Notify("正在等棋子落稳…");}));
                    Wait(1010,h);
                    Frame next=StableFrame(h,r,f);
                    LandingError e=LandingError.Measure(f,next);
                    pending=null;
                    bool saved=true,learned=false;
                    Invoke(new Action(delegate{
                        if(e.Valid)error=e.Along;
                        learned=autoLearn&&Math.Abs(elapsed-ms)<10&&timing.Learn(e,elapsed);
                        if(learned)saved=timing.Save();
                        history.Add(String.Format("第 {0} 跳 · {1}{2} · {3:0.0} px · {4:0} ms · {5} · {6}",jumps,
                            f.ShortHop?"短跳 ":"",f.Method,f.Aim,elapsed,
                            e.Valid?"偏差 "+e.Along.ToString("+0.0;-0.0;0.0")+" px":"偏差待确认",windowInput?"窗口":"鼠标"));
                        Invalidate();
                    }));
                    string feedback=!saved?"校准成功，未能写入本地设置":!e.Valid?"平台已变化，本跳未校准":
                        Math.Abs(e.Along)<=1.5?"落点接近中心":String.Format("估计{0} {1:F1} 像素{2}",e.Along>0?"跳远":"跳短",Math.Abs(e.Along),learned?"，已校准":"");
                    result=feedback;
                    ShowFrame(next,feedback);
                    if(mode==1)break;
                    Wait(420,h);
                    before=f;f=next;
                }
            }catch(OperationCanceledException){result="已停止，点「预览」可刷新画面";}
            catch(Exception e){result=e.Message;}
            finally{
                BeginInvoke(new Action(delegate{
                    checking=false;running=false;
                    if(pending!=null)history.Add(pending+" · 未确认落稳");
                    string summary=kind+(mode==0?"":" "+(jumps-startCount)+" 次")+(rechecks>0?" · 复核 "+rechecks+" 次":"");
                    history.Add(summary+" · "+result);
                    UpdateButtons();Notify(result);
                    if(closePending)Close();
                }));
            }
        }
        void TextAt(Graphics g,string s,int x,int y,int w,int h,int size,Color col,bool bold,bool middle) {
            using(Font f=Ft(size,bold))TextRenderer.DrawText(g,s,f,Box(x,y,w,h),col,
                TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|(middle?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
        }
        void Fill(Graphics g,Rectangle r,Color color,int radius){
            int d=P(radius)*2;
            using(var b=new SolidBrush(color))
            using(var path=new GraphicsPath()){
                path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
                path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);
                path.CloseFigure();g.FillPath(b,path);
            }
        }
        void PaintScene(Graphics g){
            Rectangle dest=Box(18,66,348,236);
            Fill(g,dest,Color.FromArgb(224,235,232),12);
            if(last==null||picture==null){
                using(Pen p=new Pen(Color.FromArgb(126,171,160),P(2))) {
                    g.DrawEllipse(p,Box(164,126,56,56));g.DrawEllipse(p,Box(176,138,32,32));
                    g.DrawLine(p,P(192),P(118),P(192),P(146));g.DrawLine(p,P(192),P(162),P(192),P(190));
                    g.DrawLine(p,P(156),P(154),P(184),P(154));g.DrawLine(p,P(200),P(154),P(228),P(154));
                }
                TextAt(g,"等待游戏画面",18,203,348,26,16,Dark,true,true);
                TextAt(g,"预览只识别位置，不会按下鼠标",18,232,348,22,12,Quiet,false,true);
                return;
            }
            var f=last;
            int y=Math.Max(0,Math.Min(f.H-271,(int)(f.Ready?(f.Y+f.Ty)*.5:f.Y-50)-135));
            g.DrawImage(picture,dest,0,y,400,271,GraphicsUnit.Pixel);
            float x1=(float)(dest.Left+f.X*dest.Width/400),y1=(float)(dest.Top+(f.Y-y)*dest.Height/271);
            float x2=(float)(dest.Left+f.Tx*dest.Width/400),y2=(float)(dest.Top+(f.Ty-y)*dest.Height/271);
            int rad=P(13);
            using(Pen white=new Pen(Color.White,P(5)))
            using(Pen pen=new Pen(Teal,P(3))){
                if(f.Ready){
                    g.DrawLine(white,x1,y1,x2,y2);pen.DashStyle=DashStyle.Dot;g.DrawLine(pen,x1,y1,x2,y2);pen.DashStyle=DashStyle.Solid;
                    g.DrawEllipse(white,x2-rad,y2-rad,2*rad,2*rad);g.DrawEllipse(pen,x2-rad,y2-rad,2*rad,2*rad);
                    g.FillEllipse(pen.Brush,x2-P(4),y2-P(4),P(8),P(8));
                }
                g.FillEllipse(Brushes.White,x1-P(8),y1-P(8),P(16),P(16));
                g.FillEllipse(Brushes.DarkOrange,x1-P(6),y1-P(6),P(12),P(12));
            }
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);if(z<.1f)return;
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            TextAt(g,"落点助手",18,12,132,40,23,Dark,true,false);
            TextAt(g,"微信跳一跳  v3.0",131,18,144,32,13,Quiet,false,false);
            Fill(g,Box(285,18,81,28),running?Teal:Pale,13);
            TextAt(g,checking?"复核中":running?"运行中":"已暂停",285,18,81,28,12,running?Color.White:Teal,true,true);
            PaintScene(g);
            Fill(g,Box(18,313,348,70),Color.White,11);
            string[] values={last!=null&&last.Ready?timing.Duration(last).ToString("F0"):"—",error.HasValue?error.Value.ToString("+0.0;-0.0;0.0"):"—",jumps.ToString()};
            string[] names={"预计按压 (ms)","上跳偏差 (px)","已按压 (次)"};
            for(int i=0;i<3;i++) {
                int x=18+i*116;
                TextAt(g,names[i],x,319,116,23,12,Quiet,false,true);
                TextAt(g,values[i],x,341,116,33,20,Dark,true,true);
            }
            Fill(g,Box(18,393,348,68),Color.White,11);
            TextAt(g,"力度系数",28,398,98,32,14,Dark,true,false);
            TextAt(g,timing.Rate.ToString("F3"),166,398,64,32,15,Teal,true,true);
            TextAt(g,(hasF8?"F8 连跳 / 停止     ":"")+(hasF9?"F9 单跳     ":"")+"Esc 紧急停止",4,562,376,25,12,Quiet,false,true);
        }
        [STAThread] static void Main(){
            Desktop.SetProcessDPIAware();
            bool created;
            using(var m=new Mutex(true,@"Local\JumpCenterDesktop_WX_v1",out created)){
                if(!created){MessageBox.Show("落点助手已经在运行。","落点助手");return;}
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new Assistant());
            }
        }
    }
}
