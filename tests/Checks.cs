using System;
using System.Drawing;

namespace Landing {
    // Offline checks only. Optionally pass game frames with expected centers as
    // triples: image path, target x, target y. Coordinates use a 400 px width.
    internal static class Checks {
        static int count=0;
        static void Check(bool condition,string desc) {
            if(!condition){Console.Error.WriteLine("Check failed: "+desc);Environment.Exit(1);}
            count++;
        }
        static void TrackingChecks(Frame a,Frame b) {
            var gate=new FrameGate(a);
            for(int i=0;i<14;i++)Check(!gate.Accept(a),"never refire on unchanged scene");
            Check(!gate.Accept(null),"frame missing");
            Check(!gate.Accept(b),"single candidate");
            Check(!gate.Accept(a),"reject stale camera");
            Check(!gate.Accept(b),"require consecutive frames");
            bool second=gate.Accept(b);
            if(b.ShortHop||b.Recovered||b.Quality<.70)Check(!second,"extra observation");
            Check(gate.Accept(b),"automatic recovery");
        }
        static void ShortChecks(Frame f) {
            // Replay the exact same measured surface with and without the
            // isolated marker, including a partial change between samples.
            using(var b=new Bitmap(Frame.W,f.H)){
                for(int y=0;y<f.H;y++)for(int x=0;x<Frame.W;x++)
                    b.SetPixel(x,y,Color.FromArgb(f.C[y*Frame.W+x]));
                int cx=(int)Math.Round(f.Tx),cy=(int)Math.Round(f.Ty);
                using(var g=Graphics.FromImage(b))
                using(var sample=new SolidBrush(b.GetPixel(cx,cy+8)))
                    g.FillRectangle(sample,cx-9,cy-6,19,13);
                Frame h=new Frame(b);
                Console.WriteLine("No marker: "+h);
                Check(h.Ready&&!h.Dot&&Math.Abs(h.Tx-f.Tx)<3&&Math.Abs(h.Ty-f.Ty)<3,"no center marker");
                Check(!h.Advanced(f),"marker loss is not a jump");
                FrameGate gate=new FrameGate(null);
                Check(!gate.Accept(h)&&!gate.Accept(null)&&!gate.Accept(h)&&!gate.Accept(f)&&gate.Accept(f),"marker flicker");
                // Turn part of the surface into a different color without
                // moving the foot or top. A new set of blocks can repeat the
                // coordinates and still warrant a new observation.
                using(var g=Graphics.FromImage(b))
                    g.FillRectangle(Brushes.SaddleBrown,cx-17,cy-8,35,70);
                Frame repeat=new Frame(b);
                Check(repeat.Ready&&Math.Abs(repeat.Tx-f.Tx)<3&&repeat.Advanced(f),"same positions, different block");
            }
        }
        // Abstract masks exercise the geometry independently of game artwork.
        // Solid bands stand in for the detected head, stem and base.
        static Frame Mask(int dx,int radius,bool round,bool dot,int shift,bool target){
            using(var b=new Bitmap(400,750)){
                int tx=208+dx/2, ty=(int)Math.Round(402-Math.Abs(dx)*.288675);
                int x=208-dx/2+shift,y=(int)Math.Round(402+Math.Abs(dx)*.288675);
                using(var g=Graphics.FromImage(b))
                using(var ink=new SolidBrush(Color.FromArgb(54,53,94))){
                    g.Clear(Color.FromArgb(193,215,237));
                    g.FillRectangle(Brushes.White,0,0,400,44);
                    if(target){
                        for(int k=-radius;k<=radius;k++){
                            int h=(int)Math.Round(.57735*(round?Math.Sqrt(radius*radius-k*k):radius-Math.Abs(k)));
                            g.FillRectangle(Brushes.SeaGreen,tx+k,ty-h,1,h*2+1);
                            g.FillRectangle(Brushes.DarkGreen,tx+k,ty+h+1,1,38);
                        }
                        if(dot)g.FillEllipse(Brushes.White,tx-7,ty-5,14,8);
                    }
                    g.FillRectangle(ink,x-10,y-68,21,19);
                    g.FillRectangle(ink,x-9,y-43,19,29);
                    g.FillRectangle(ink,x-13,y-15,27,23);
                }
                return new Frame(b);
            }
        }
        static void GeometryChecks(){
            int failed=0,wrong=0,total=0;
            foreach(int dx in new int[]{20,24,28,32,36,40,42,44,50,58,68,84,96})
            foreach(int sign in new int[]{1,-1})
            foreach(bool circle in new bool[]{true,false})
            foreach(bool dot in new bool[]{true,false}){
                int r=Math.Min(38,(int)(dx*.62));
                Frame f=Mask(dx*sign,r,circle,dot,0,true);
                total++;
                if(!f.Ready)failed++;
                else if(Math.Abs(f.Tx-(208+dx*sign/2))>3||Math.Abs(f.Ty-(402-dx*.288675))>3)wrong++;
            }
            Console.WriteLine("Close masks: {0} cases, {1} missed, {2} wrong",total,failed,wrong);
            Check(wrong==0,"mask position errors");
            Check(failed==0,"mask rejected");
            Check(!Mask(-40,20,false,false,0,false).Ready,"never infer by midpoint alone");
            Check(!Mask(26,16,false,false,0,false).Ready,"empty near pawn");
        }
        static void Main(string[] args){
            if(args.Length%3!=0)throw new ArgumentException("Use groups of image, x, y");
            var t=new Timing();
            double before=t.Rate;
            Check(!t.Learn(new LandingError{Actual=155,Valid=false},742)&&before==t.Rate,"invalid alignment");
            Check(!t.Learn(new LandingError{Actual=155,Valid=true},1200)&&before==t.Rate,"timing outlier");
            Check(!t.Learn(new LandingError{Actual=155,Valid=true},722)&&t.Rate==before,"hold at transition");
            Check(t.Learn(new LandingError{Actual=155,Valid=true},700)&&t.Rate>before,"correct short jump");
            before=t.Rate;
            Check(t.Learn(new LandingError{Actual=155,Valid=true},660)&&t.Rate<before,"correct overshoot");
            double longMs=t.Estimate(215),shortMs=t.Estimate(42);
            for(int i=0;i<30;i++)Check(t.Learn(new LandingError{Actual=42,Valid=true},shortMs+14),"short calibration");
            Check(t.Estimate(42)>shortMs+8 && Math.Abs(t.Estimate(215)-longMs)<.001,"isolate short hops");
            Check(!t.Learn(new LandingError{Actual=42,Valid=true},620),"reject anomalous sample");
            t.Reset(Timing.Initial);
            Check(Math.Abs(t.Estimate(42)-Timing.Initial*42*39/37)<.001,"clear trim");
            for(double x=20;x<=300;x+=.25)
                Check(t.Estimate(x+.25)>=t.Estimate(x)-.001,"monotone press curve");
            foreach(Color c in new Color[]{Color.Black,Color.White,Color.FromArgb(240,207,155),Color.FromArgb(55,54,94)}){
                using(var blank=new Bitmap(400,750)){
                    using(Graphics g=Graphics.FromImage(blank))g.Clear(c);
                    var frame=new Frame(blank);Check(!frame.Pawn&&!frame.Ready,"blank");
                }
            }
            Frame prev=null;
            GeometryChecks();
            for(int i=0;i<args.Length;i+=3) {
                using(var b=new Bitmap(args[i])){
                    double x=double.Parse(args[i+1]),y=double.Parse(args[i+2]);
                    Frame f=new Frame(b);
                    Console.WriteLine(args[i]+"  "+f);
                    Check(f.Ready&&Math.Abs(f.Tx-x)<4&&Math.Abs(f.Ty-y)<4,"native resolution");
                    Check(!f.Advanced(f),"identical screenshot");
                    if(f.ShortHop&&f.Dot)ShortChecks(f);
                    if(prev!=null) {
                        var result=LandingError.Measure(prev,f);
                        Console.WriteLine(result);
                        Check(!f.Stable(prev),"reject frame change");
                        TrackingChecks(prev,f);
                    }
                    foreach(int w in new int[]{250,300,360,400,480,600,800,1000}){
                        using(var scaled=new Bitmap(b,w,(int)Math.Round(w*b.Height/(double)b.Width))){
                            var target=new Frame(scaled);
                            string name=args[i]+" @"+w;
                            Check(target.Ready,name+" detection");
                            Check(Math.Abs(target.Tx-x)<4 && Math.Abs(target.Ty-y)<4,name+" position");
                            Check(target.Stable(new Frame(scaled)),name+" stable");
                            Check(Math.Abs(target.Aim-f.Aim)<4.5,name+" scale");
                        }
                    }
                    prev=f;
                }
            }
            Console.WriteLine("Passed {0} checks.",count);
        }
    }
}
