using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Landing {
    internal static class Desktop {
        delegate bool EnumFn(IntPtr h, IntPtr param);
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int left,top,right,bottom; }
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumFn fn,IntPtr arg);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder title,int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rect rc);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flag);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint n);
        [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint n);
        public static bool IsGame(IntPtr h){
            if(h==IntPtr.Zero||!IsWindowVisible(h))return false;
            StringBuilder s=new StringBuilder(128);GetWindowText(h,s,s.Capacity);
            if(s.ToString().Trim()!="跳一跳")return false;
            uint pid;GetWindowThreadProcessId(h,out pid);
            try {
                using (Process p=Process.GetProcessById((int)pid)){
                    string n=p.ProcessName.ToLowerInvariant();
                    return n=="wechatappex"||n=="wechatapphost"||n=="wechat"||n=="weixin"||n=="wechatappex64";
                }
            } catch {return false;}
        }
        public static IntPtr FindGame() {
            IntPtr game=IntPtr.Zero;
            IntPtr active=GetForegroundWindow();
            if(IsGame(active))return active;
            int count=0;
            EnumWindows(delegate(IntPtr h,IntPtr arg) {
                if(IsGame(h)&&!IsIconic(h)){game=h;count++;}
                return true;
            },IntPtr.Zero);
            return count==1?game:IntPtr.Zero;
        }
        public static Rectangle GetBounds(IntPtr h) {
            Rect r;Point p=new Point();
            if(!IsGame(h)||IsIconic(h)||!GetClientRect(h,out r)||!ClientToScreen(h,ref p))
                throw new Exception("请打开微信「跳一跳」并保持窗口可见");
            return new Rectangle(p.X,p.Y,r.right-r.left,r.bottom-r.top);
        }
        public static bool Down(int key){return GetAsyncKeyState(key)<0;}
        public static bool Stopped(){return Down(27);}
        static bool Covers(IntPtr h,Point p){return GetAncestor(WindowFromPoint(p),2)==h;}
        public static void Validate(IntPtr h,Rectangle r) {
            if(GetForegroundWindow()!=h||GetBounds(h)!=r)throw new Exception("窗口失焦或位置变化，已暂停");
            if(r.Width<245||r.Width>2400||r.Height<r.Width*1.24||r.Height>r.Width*2.82)
                throw new Exception("请恢复为竖屏小窗口，再试一次");
            for(int i=0;i<=6;i++) for(int j=0;j<=8;j++){
                Point p=new Point(r.Left+10+(r.Width-20)*i/6,r.Top+12+(r.Height-24)*j/8);
                if(!Covers(h,p))throw new Exception("游戏被遮挡或超出屏幕，已暂停");
            }
        }
        public static Frame Read(IntPtr h,Rectangle r) {
            Validate(h,r);
            using(Bitmap b=new Bitmap(r.Width,r.Height)){
                using(Graphics g=Graphics.FromImage(b)) g.CopyFromScreen(r.Location,Point.Empty,r.Size);
                Validate(h,r);
                return new Frame(b);
            }
        }
        public static double Hold(IntPtr h,Rectangle r,double ms,Func<bool> cancelled,Func<bool> abort){
            if(ms<110||ms>1470) throw new Exception("计算时长超出范围，已暂停");
            Validate(h,r);
            if(Down(1)||Down(2)||Down(4))throw new Exception("检测到鼠标按键，已暂停");
            Point target=new Point(r.X+r.Width*63/100,r.Y+r.Height*78/100);
            if(!Covers(h,target)||!SetCursorPos(target.X,target.Y))throw new Exception("无法定位游戏，已暂停");
            Thread.Sleep(30);
            Validate(h,r);
            Point p;
            if(!GetCursorPos(out p)||p!=target||!Covers(h,p)||Down(1)||cancelled()||Stopped())
                throw new OperationCanceledException();
            bool fine=timeBeginPeriod(1)==0;
            var watch=new Stopwatch();
            try{
                try{
                    watch.Start();
                    mouse_event(2,0,0,0,UIntPtr.Zero);
                    while(true) {
                        double remain=ms-watch.Elapsed.TotalMilliseconds;
                        if(remain<=0)break;
                        if(abort()||Stopped()||GetForegroundWindow()!=h)
                            throw new OperationCanceledException();
                        if(remain>3)Thread.Sleep(1);
                        else Thread.SpinWait(120);
                    }
                } finally {
                    mouse_event(4,0,0,0,UIntPtr.Zero);
                    watch.Stop();
                }
            } finally { if(fine)timeEndPeriod(1); }
            if(GetCursorPos(out p)&&(Math.Abs(p.X-target.X)>12||Math.Abs(p.Y-target.Y)>12))
                throw new Exception("检测到鼠标移动，已暂停");
            return watch.Elapsed.TotalMilliseconds;
        }
    }
}
