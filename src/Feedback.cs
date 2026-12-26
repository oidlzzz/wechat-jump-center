using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Landing {
    internal sealed class LandingError {
        public double Along, Side, Actual, Match;
        public bool Valid;
        public override string ToString(){
            return String.Format("travel {0:F2}  long {1:F2} side {2:F2} match {3:F2} valid {4}",Actual,Along,Side,Match,Valid);
        }
        struct Sample {public int idx,color; public Sample(int i,int c){idx=i;color=c;}}
        // Align the same platform before and after the camera pans. Ignore the new
        // pawn and cap per-pixel differences to limit the effect of shadows.
        public static LandingError Measure(Frame a,Frame b) {
            var result=new LandingError();
            if(!a.Ready||!b.Pawn||a.H!=b.H)return result;
            int u=(int)Math.Round(b.X-a.Tx), v=(int)Math.Round(b.Y-a.Ty);
            int r=(int)a.Radius,x0=(int)a.Tx,y0=(int)a.Ty;
            var samples=new List<Sample>();
            for(int y=(int)a.Top-2;y<Math.Min(a.H-3,y0+r*.58+55);y+=2){
                for(int x=Math.Max(3,x0-r-2);x<=Math.Min(396,x0+r+2);x+=2) {
                    int i=y*Frame.W+x;
                    if(Math.Abs(x-a.X)<19&&Math.Abs(y-a.Y)<80)continue;
                    if(Frame.Diff(a.C[i-2],a.C[i+2])<13&&Frame.Diff(a.C[i-800],a.C[i+800])<13)continue;
                    samples.Add(new Sample(i,a.C[i]));
                }
            }
            if(samples.Count<35)return result;
            var points=samples.ToArray();
            double best=1e9;int bx=0,by=0;
            for(int pass=0;pass<2;pass++){
                int cx=pass==0?u:bx,cy=pass==0?v:by;
                int rx=pass==0?32:3,ry=pass==0?20:3,step=pass==0?2:1;
                for(int j=cy-ry;j<=cy+ry;j+=step)
                for(int i=cx-rx;i<=cx+rx;i+=step){
                    int total=0,loss=0,matched=0;
                    if(Math.Abs(j-v)>.58*Math.Abs(i-u)+10)continue;
                    for(int k=0;k<points.Length;k++){
                        int x=points[k].idx%400+i,y=points[k].idx/400+j;
                        if(x<3||x>=397||y<0||y>=b.H|| (Math.Abs(x-b.X)<17&&y>b.Y-78&&y<b.Y+10))continue;
                        int delta=Frame.Diff(points[k].color,b.C[y*400+x]);
                        loss+=Math.Min(44,delta);total++;
                        if(delta<17)matched++;
                    }
                    if(total<Math.Max(30,points.Length*.35))continue;
                    double cost=loss/(double)total+.037*(Math.Abs(i-u)+Math.Abs(j-v));
                    if(cost<best){best=cost;bx=i;by=j;result.Match=matched/(double)total;}
                }
            }
            double dx=(b.X-a.X-bx)*Math.Sign(a.Dx);
            double dy=a.Y-b.Y+by;
            double ex=dx-Math.Abs(a.Dx),ey=dy-(a.Y-a.Ty);
            result.Actual=Math.Sqrt((dx*dx+3*dy*dy)*.5);
            result.Along=result.Actual-a.Aim;
            result.Side=ey-ex*.577350269;
            // A tiny platform may yield a good match one stripe away from the
            // true displacement. Independently estimate where the landed pawn
            // is relative to the camera midpoint, and discard conflicting fits.
            double camX=(b.X+b.Tx-2*Frame.CamX)*Math.Sign(a.Dx);
            double camY=2*b.CamY-b.Ty-b.Y;
            bool consistent=!b.Ready || (Math.Abs(camX-ex)<8 && Math.Abs(camY-ey)<6);
            result.Valid=consistent && result.Match>.49 && Math.Abs(result.Side)<7 &&
                Math.Abs(ex)<32 && dx>11 && result.Actual>13 &&
                Math.Abs(result.Along)<Math.Max(7,a.Aim*.24);
            return result;
        }
    }
    internal sealed class Timing {
        // A 240 ms range is a change in slope in the observed hold/travel
        // relation. Invert it monotonically instead of blending distant jumps.
        public const double Initial=4.375;
        public double Rate=Initial;
        double shortRatio=1.0, delay=1.5;
        readonly double[] adjust=new double[5];
        readonly int[] seen=new int[5];
        public int Count;
        public static string Folder {
            get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"JumpCenter");}
        }
        static double Bound(double v,double a,double b){return Math.Max(a,Math.Min(b,v));}
        static int Band(double ms){return Math.Min(4,(int)(ms/240));}
        static double Median(List<double> v) {
            v.Sort();int n=v.Count;
            return (v[n/2]+v[(n-1)/2])*.5;
        }
        // Read valid older landing pairs only, with no dependence on the
        // saved slope and offsets of the previous model.
        public int Import(IEnumerable<string> lines) {
            var factors=new List<double>();
            var shortRates=new List<double>();
            var regex=new System.Text.RegularExpressions.Regex(
                @"([\d.,]+) px · ([\d.,]+) ms · 偏差 ([-+\d.,]+) px");
            foreach(string line in lines) {
                var m=regex.Match(line);
                if(!m.Success)continue;
                double d,ms,err;
                if(!Parse(m.Groups[1].Value,out d)||!Parse(m.Groups[2].Value,out ms)||!Parse(m.Groups[3].Value,out err))continue;
                double travel=d+err;
                if(!(d>20&&d<310&&Math.Abs(err)<7&&ms>=110&&ms<1350))continue;
                if(ms>=246&&ms<=340 && travel>50 && travel<81)shortRates.Add(ms/travel);
                if(travel<83||travel>270)continue;
                double factor=ms*(37+Band(ms))/travel/39;
                if(factor>3.68&&factor<5.2)factors.Add(factor);
            }
            if(factors.Count<10)return 0;
            double center=Median(factors);
            factors.RemoveAll(delegate(double f){return Math.Abs(f-center)>.115;});
            if(factors.Count<10)return 0;
            Rate=Median(factors);
            if(shortRates.Count>=4)shortRatio=Bound(Median(shortRates)/Rate,.98,1.02);
            Count=factors.Count;
            return Count;
        }
        static bool Parse(string s,out double number) {
            return double.TryParse(s.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out number)
                   &&!double.IsNaN(number)&&!double.IsInfinity(number);
        }
        public double Estimate(double distance) {
            double factor=Rate*39;
            // The very shortest hops approach the game's minimum hold.
            // Blend the low-distance correction only over its observed range.
            double blend=Bound((distance-70)/12,0,1);
            double s1=Rate*shortRatio*(1-blend)+factor/38*blend;
            double value=distance*factor/37+adjust[0];
            if(value>=240)value=Math.Max(240,distance*s1+adjust[1]);
            for(int i=2;i<=4;i++){
                double threshold=240*i;
                if(value<threshold)break;
                double next=distance*factor/(37+i)+adjust[i];
                value=Math.Max(threshold,next);
            }
            return Bound(value,112,1460);
        }
        public double Duration(Frame a){return Math.Max(110,Estimate(a.Aim)-delay);}
        public void MeasureOverhead(double requested,double elapsed) {
            if(elapsed>=requested && elapsed-requested<7)
                delay=Bound(.85*delay+.15*(elapsed-requested),0,4);
        }
        public void Reset(double value) {
            Rate=Bound(value,3.4,5.5); Count=0;shortRatio=1;delay=1.5;
            Array.Clear(adjust,0,adjust.Length);Array.Clear(seen,0,seen.Length);
        }
        public bool Learn(LandingError e,double ms) {
            if(!e.Valid||!(e.Actual>13&&e.Actual<320)||!(ms>=110&&ms<=1470))return false;
            int i=Band(ms);
            double residual=ms-Estimate(e.Actual);
            // Do not teach the model a system stall or a disputed landing.
            if(Math.Abs(residual)>Math.Min(60,ms*.14)||Math.Abs(e.Along)>8)return false;
            if(Math.Abs(ms-240*Math.Round(ms/240))<5)return false;
            double correction=Bound(residual,-12,12);
            double gain=Count<8?.15:.025;
            if(i>=2){
                double global=correction*gain/e.Actual;
                Rate=Bound(Rate+global,3.4,5.5);
            }
            adjust[i]=Bound(adjust[i]+(seen[i]<6?.15:.08)*correction,-12,12);
            seen[i]++;Count++;
            return true;
        }
        string PathName {get{return Path.Combine(Folder,"curve-v3.txt");}}
        public void Load() {
            try {
                if(File.Exists(PathName)){
                    string[] lines=File.ReadAllLines(PathName);
                    double[] v=new double[8];
                    if(lines.Length==v.Length){
                        bool ok=true;
                        for(int j=0;j<v.Length;j++)if(!Parse(lines[j],out v[j]))ok=false;
                        if(ok&&v[0]>=3.4&&v[0]<=5.5&&v[1]>=.98&&v[1]<=1.02){
                            Rate=v[0];shortRatio=v[1];Count=(int)Bound(v[2],0,5000);
                            for(int j=0;j<5;j++){adjust[j]=Bound(v[3+j],-12,12);seen[j]=Math.Min(6,Count/5);}
                            return;
                        }
                    }
                }
                string log=Path.Combine(Folder,"recent.txt");
                if(File.Exists(log)&&new FileInfo(log).Length<131072)Import(File.ReadLines(log));
            }catch{}
        }
        public bool Save(){
            try{
                Directory.CreateDirectory(Folder);
                var values=new List<double>{Rate,shortRatio,Count};values.AddRange(adjust);
                string temp=PathName+".new";
                File.WriteAllLines(temp,values.ConvertAll(v=>v.ToString("R",CultureInfo.InvariantCulture)).ToArray());
                if(File.Exists(PathName))File.Replace(temp,PathName,null);
                else File.Move(temp,PathName);
                return true;
            }catch{return false;}
        }
    }
}
