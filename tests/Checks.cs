using System;
using System.Drawing;

namespace Landing {
    // Offline checks only. Optionally pass game frames with expected centers as
    // triples: image path, target x, target y. Coordinates use a 400 px width.
    internal static class Checks {
        static int count=0;
        static void Check(bool condition,string desc) {
            if(!condition)throw new ApplicationException("Check failed: "+desc);
            count++;
        }
        static void Main(string[] args){
            if(args.Length%3!=0)throw new ArgumentException("Use groups of image, x, y");
            var t=new Timing();
            double before=t.Rate;
            Check(!t.Learn(new LandingError{Actual=155,Valid=false},742)&&before==t.Rate,"invalid alignment");
            Check(!t.Learn(new LandingError{Actual=155,Valid=true},1200)&&before==t.Rate,"timing outlier");
            Check(t.Learn(new LandingError{Actual=155,Valid=true},722)&&t.Rate>before,"correct short jump");
            before=t.Rate;
            Check(t.Learn(new LandingError{Actual=155,Valid=true},660)&&t.Rate<before,"correct overshoot");
            foreach(Color c in new Color[]{Color.Black,Color.White,Color.FromArgb(240,207,155),Color.FromArgb(55,54,94)}){
                using(var blank=new Bitmap(400,750)){
                    using(Graphics g=Graphics.FromImage(blank))g.Clear(c);
                    var frame=new Frame(blank);Check(!frame.Pawn&&!frame.Ready,"blank");
                }
            }
            Frame prev=null;
            for(int i=0;i<args.Length;i+=3) {
                using(var b=new Bitmap(args[i])){
                    double x=double.Parse(args[i+1]),y=double.Parse(args[i+2]);
                    Frame f=new Frame(b);
                    Console.WriteLine(args[i]+"  "+f);
                    if(prev!=null) {
                        var result=LandingError.Measure(prev,f);
                        Console.WriteLine(result);
                        Check(!f.Stable(prev),"reject frame change");
                    }
                    foreach(int w in new int[]{300,400,480,600,800}){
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
