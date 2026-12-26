using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Landing {
    // A common scale lets the same timing model work after a window resize.
    internal sealed class Frame {
        public const int W=400;
        public readonly int H;
        public readonly int[] C;
        readonly byte[] ink, silhouette;
        public double X, Y, Tx, Ty, Top, Radius, Quality, Slope;
        public double Dx { get { return Tx-X; } }
        public double Distance { get { return Math.Sqrt(Dx*Dx+(Ty-Y)*(Ty-Y)); } }
        public bool Pawn, Ready, Round, Dot;
        public const double CamX=207.8;
        public double CamY;
        public double Aim {
            get {
                double dx=Math.Abs(Dx);
                // Orthographic projection shortens the vertical screen axis.
                // On turns a previous miss is almost perpendicular to this jump.
                double dy=(Y-Ty)*Math.Sqrt(3);
                dy=Clamp(dy,dx-38,dx+38);
                return Math.Sqrt((dx*dx+dy*dy)/2);
            }
        }
        public string Reason="没有找到棋子，请先进入对局";
        public double FootScore;
        public Frame(Bitmap src) {
            H=(int)Math.Round((double)src.Height*W/src.Width);
            if (H<480 || H>1150) throw new Exception("请将游戏窗口调成竖屏比例");
            C=new int[W*H];
            using(Bitmap b=new Bitmap(W,H,PixelFormat.Format32bppRgb)) {
                using(Graphics g=Graphics.FromImage(b)){
                    g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                    g.DrawImage(src,new Rectangle(0,0,W,H),0,0,src.Width,src.Height,GraphicsUnit.Pixel);
                }
                BitmapData data=b.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
                try { Marshal.Copy(data.Scan0,C,0,C.Length); }
                finally {b.UnlockBits(data);}
            }
            ink=new byte[C.Length]; silhouette=new byte[C.Length];
            Analyze();
        }
        public static int R(int c) {return (c>>16)&255;}
        public static int G(int c) {return (c>>8)&255;}
        public static int B(int c) {return c&255;}
        public static int Diff(int c, int d) {
            return Math.Max(Math.Abs(R(c)-R(d)),Math.Max(Math.Abs(G(c)-G(d)),Math.Abs(B(c)-B(d))));
        }
        int Median(int y) {
            int[] a=new int[75], b=new int[75], c=new int[75];
            for(int i=0;i<75;i++) {
                int p=C[y*W+15+i*5];
                a[i]=R(p);b[i]=G(p);c[i]=B(p);
            }
            Array.Sort(a);Array.Sort(b);Array.Sort(c);
            return (a[37]<<16)|(b[37]<<8)|c[37];
        }
        static double Clamp(double x,double min,double max){return Math.Max(min,Math.Min(max,x));}
        void Analyze() {
            int y0=H*23/100,y1=H*34/100;
            int a=Median(y0),b=Median(y1);
            int bar=0;
            for(int y=2;y<Math.Min(105,y0);y++){
                int c=Median(y);
                if(Diff(c,a)<24){bar=y;break;}
            }
            if(bar<8)bar=0;
            CamY=(H+bar-1)/2.0+6.6;
            if(Math.Max(Math.Max(R(a),G(a)),B(a))<157||Diff(a,b)>43) {
                Reason="画面不在对局中，请检查游戏窗口"; return;
            }
            for(int y=y0;y<H*86/100;y++) {
                double t=(y-y0)/(double)(y1-y0);
                int r=(int)(R(a)+t*(R(b)-R(a))), g=(int)(G(a)+t*(G(b)-G(a))), v=(int)(B(a)+t*(B(b)-B(a)));
                for(int i=y*W+3;i<(y+1)*W-3;i++) {
                    int p=C[i],red=R(p),green=G(p),blue=B(p);
                    if(Math.Abs(red-r)>12||Math.Abs(green-g)>12||Math.Abs(blue-v)>12||
                        Math.Abs((red-r)-(blue-v))>10||Math.Abs((green-g)-(blue-v))>10) silhouette[i]=1;
                    if(red>=30 && red<=99 && green>=28 && green<=94 && blue>=58 && blue<=144 &&
                       blue-green>=14 && blue-red>=10 && Math.Abs(red-green)<=28)
                        ink[i]=(byte)(blue-green>=24 && blue-red>=19 && red<=79 && green<=77 && blue<=118?2:1);
                }
            }
            FindPawn();
            if(!Pawn) return;
            Reason="目标不清晰，已停止按压";
            FindBoard();
            FindDot();
        }

        // Score the purple base, narrow stem and round head together.
        void FindPawn(){
            double best=0;
            for(int y=H*40/100;y<H*77/100;y++) for(int x=26;x<W-26;x++){
                int i=y*W+x;
                if(ink[i]==0||ink[i-6*W]==0||ink[i-16*W]==0)continue;
                int score=0;
                for(int j=-17;j<=4;j+=3)
                    for(int k=-9;k<=9;k+=3)score+=ink[i+j*W+k];
                if(score<77)continue;
                for(int j=-38;j<=-20;j+=3)
                    for(int k=-6;k<=6;k+=3)score+=ink[i+j*W+k];
                for(int j=-64;j<=-53;j+=2)
                    for(int k=-6;k<=6;k+=3)score+=ink[i+j*W+k];
                for(int j=-15;j<=3;j+=2)score-=ink[i+j*W-16]+ink[i+j*W+16];
                for(int k=-9;k<=9;k+=2)score-=ink[i+9*W+k]+ink[i-73*W+k];
                for(int k=-7;k<=7;k+=2) {
                    score-=ink[i+8*W+k]*2;
                    score+=ink[i+5*W+k]+ink[i-66*W+k];
                }
                if(score>best){best=score;X=x;Y=y;}
            }
            FootScore=best;
            if(best<156)return;
            // Refine by measuring opposite edges of the base and the head.
            double sx=0,sy=0;int nx=0,ny=0;
            for(int j=-18;j<=1;j++) {
                int i=((int)Y+j)*W+(int)X, l=0,r=0;
                while(l<19 && ink[i-l-1]!=0)l++;
                while(r<19 && ink[i+r+1]!=0)r++;
                if(l+r>=16&&l+r<=30&&l<18&&r<18){sx+=X+.5*(r-l);nx++;}
            }
            if(nx>=6)X=sx/nx;
            for(int k=-6;k<=6;k++) {
                int i=(int)Math.Round(X)+k,d=(int)Y+3;
                while(d<Y+12&&ink[d*W+i]!=0)d++;
                if(d>Y+3&&d<Y+12){sy+=d-7.25;ny++;}
            }
            if(ny>=5)Y=sy/ny;
            Pawn=true;
        }
        bool Mark(int x,int y) {
            return x>=4 && x<W-4 && y>0 && y<H && silhouette[y*W+x]!=0 &&
                !(Math.Abs(x-X)<18 && y>Y-77 && y<Y+10);
        }
        double ExpectedY(double x){
            return CamY-Math.Abs(x-CamX)*.577350269;
        }
        bool Plausible(double x,double y) {
            return Math.Abs(x+X-2*CamX)<36 && Math.Abs(y+Y-2*CamY)<27 &&
                Math.Abs(y-ExpectedY(x))<10 && Math.Abs(x-X)>43 && Math.Abs(x-X)<286;
        }
        // A center marker is a small isolated white ellipse. Require both
        // geometry and a darker ring so a white platform cannot act as a dot.
        bool White(int x,int y) {
            int p=C[y*W+x];
            return Math.Min(R(p),Math.Min(G(p),B(p)))>=233&&
                Math.Max(R(p),Math.Max(G(p),B(p)))-Math.Min(R(p),Math.Min(G(p),B(p)))<17;
        }
        void FindDot(){
            double best=0,tx=0,ty=0;
            int cx=(int)Math.Round(CamX*2-X);
            for(int x=Math.Max(cx-35,14);x<=Math.Min(cx+35,385);x++) {
                int y0=(int)Math.Round(ExpectedY(x));
                for(int y=y0-7;y<=y0+7;y++){
                    if(!White(x,y)||!Plausible(x,y))continue;
                    int w=0,k=0;
                    for(int i=-5;i<=5;i++)for(int j=-3;j<=3;j++)
                        if(i*i+3*j*j<32 && White(x+i,y+j))w++;
                    for(int i=-8;i<=8;i++){
                        if(!White(x+i,y-6))k++;
                        if(!White(x+i,y+6))k++;
                    }
                    for(int i=-4;i<=4;i++){
                        if(!White(x-10,y+i))k++;
                        if(!White(x+10,y+i))k++;
                    }
                    if(w<44||k<42)continue;
                    int l=x,r=x,t=y,b=y;
                    while(l>x-10 && White(l-1,y))l--;
                    while(r<x+10 && White(r+1,y))r++;
                    while(t>y-6 && White(x,t-1))t--;
                    while(b<y+6 && White(x,b+1))b++;
                    if(r-l<9||r-l>16||b-t<4||b-t>10)continue;
                    double score=w+k-.75*Math.Abs(y-ExpectedY(x));
                    if(score>best){best=score;tx=(l+r)*.5;ty=(t+b)*.5;}
                }
            }
            if(best==0)return;
            if(!Ready||Math.Abs(tx-Tx)>5){Radius=51;Top=ty-30;}
            Dot=true;Ready=true;Tx=tx;Ty=ty+.65;Quality=1;
            Slope=(Y-Ty)/Math.Abs(Dx);
            Reason="已识别中心白点";
        }
        void FindBoard(){
            int attempts=0;
            int lo=(int)(H*.28),hi=(int)(Y-29);
            for(int y=lo;y<hi;y++){
                for(int x=6;x<W-6;x++){
                    if(!Mark(x,y))continue;
                    int start=x;
                    while(x<W-5&&Mark(x,y))x++;
                    if(x-start<5)continue;
                    int cx=(start+x-1)/2;
                    if(Math.Abs(cx-X)<36||Math.Abs(cx-X)>305) continue;
                    double s=0;int n=0;
                    for(int k=0;k<=10;k++) {
                        int j=y+k,l=cx,r=cx;
                        if(!Mark(cx,j))continue;
                        while(l>4&&Mark(l-1,j))l--;
                        while(r<W-5&&Mark(r+1,j))r++;
                        if(r-l>100||r-l<4)continue;
                        if(k>=6&&r-l<13)continue;
                        s+=(l+r)*.5;n++;
                    }
                    if(n<7)continue;
                    double center=s/n;
                    if(Math.Abs(center-X)<43 || center<18 || center>W-18)continue;
                    if(Math.Abs(center+X-2*CamX)>39) continue;
                    double guessY=ExpectedY(center);
                    if(guessY<y-11||guessY>y+75) continue;
                    // Look for the two visible upper edges of a diamond or a cylinder.
                    Fit(center,y,guessY);
                    if(Ready)return;
                    if(++attempts>=5||Quality>.48)return;
                }
            }
        }
        void Fit(double seed,int top,double guessY) {
            double best=-1000,bx=0,br=0,by=0;bool circle=false;
            int[] roof=new int[W];
            int min=Math.Max(4,(int)seed-110),max=Math.Min(W-5,(int)seed+110);
            for(int x=min;x<=max;x++){
                int y=top-5;
                while(y<top+74&&(!Mark(x,y)||!Mark(x,y+1)))y++;
                roof[x]=y;
            }
            for(int kind=0;kind<=1;kind++){
                for(int tx=(int)seed-5;tx<=(int)seed+5;tx++)
                for(int rad=18;rad<=96;rad++){
                    double expected=guessY-rad*.57735;
                    if(Math.Abs(expected-top)>19)continue;
                    for(int ty=top-2;ty<=top+1;ty++){
                        double hit=0, total=0;
                        for(int k=-rad;k<=rad;k+=2) {
                            int x=tx+k;
                            if(x<min||x>max)continue;
                            double h=kind==0 ? Math.Abs(k):rad-Math.Sqrt(rad*rad-k*k);
                            double diff=Math.Abs(roof[x]-(ty+h*.577350269));
                            hit+=Math.Max(-.7,1-diff*.22);total++;
                        }
                        if(total<14)continue;
                        double score=hit/total;
                        double cy=ty+rad*.57735;
                        // The far right wall is free of the cast shadow.
                        int wall=tx+rad, yy=(int)Math.Round(cy);
                        if(wall<W-8) {
                            int edge=0;
                            for(int j=2;j<=28;j+=4){
                                if(Mark(wall-3,yy+j)&&!Mark(wall+3,yy+j))edge++;
                            }
                            score+=.036*edge;
                        }
                        score-=Math.Abs(guessY-cy)*.010+Math.Abs(seed-tx)*.013;
                        if(score>best){best=score;bx=tx;by=ty;br=rad;circle=kind==1;}
                    }
                }
            }
            if(best<Quality)return;
            Quality=best;Top=by;Radius=br;Round=circle;
            Tx=Math.Abs(seed-bx)<1.4 ? (seed+bx)*.5:bx;
            double faceY=by+br*.57735;
            Ty=.27*faceY+.73*ExpectedY(Tx);
            Slope=(Y-Ty)/Math.Abs(Dx);
            Ready=best>.56 && Plausible(Tx,faceY) && Slope>.29 && Slope<.94 && Math.Abs(Dx)>43 &&
                Math.Abs(Dx)<286 && Distance<325 && Ty>H*.27 && Ty<H*.67;
            if(Ready)Reason="已识别平台中心";
        }
        public bool Stable(Frame b) {
            return b!=null && Ready && b.Ready && H==b.H &&
                Math.Abs(X-b.X)<1.6&&Math.Abs(Y-b.Y)<1.7&&Math.Abs(Tx-b.Tx)<1.8&&Math.Abs(Ty-b.Ty)<2;
        }
        public override string ToString() {
            return String.Format("{0}  pawn {1:F2},{2:F2} s{3:F0} target {4:F2},{5:F2} r{6} top{7} {8} q{9:F3} slope{10:F3} dist{11:F2}  mid {12:F2},{13:F2}",
              Reason,X,Y,FootScore,Tx,Ty,Radius,Top,Round?"circle":"square",Quality,Slope,Distance,(X+Tx)/2,(Y+Ty)/2)
              +String.Format(" camY{0:F1} aim{1:F2}",CamY,Aim);
        }
    }
}
