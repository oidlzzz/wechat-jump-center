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
        // Linear fit to travel observed on the Windows client. Keep the
        // fixed input cost separate so that short hops do not skew long ones.
        public const double Initial=4.12;
        public const double Bias=48;
        public double Rate=Initial;
        public int Count;
        // Local adjustments are measured in milliseconds. A short hop must
        // never multiply a one-pixel measurement error across all long jumps.
        readonly double[] trim=new double[6];
        static double Bucket(double distance){return Math.Max(0,Math.Min(5,(distance-40)/45.0));}
        public double Estimate(double distance) {
            double p=Bucket(distance);
            int i=(int)p,j=Math.Min(i+1,5);
            return Rate*distance+Bias+trim[i]*(1-(p-i))+trim[j]*(p-i);
        }
        public double Duration(Frame a){return Estimate(a.Aim);}
        public void Reset(double value) {
            Rate=Math.Max(3,Math.Min(5.8,value));Count=0;
            Array.Clear(trim,0,trim.Length);
        }
        public bool Learn(LandingError e,double ms) {
            if(!e.Valid || !(e.Actual>13&&e.Actual<330) || !(ms>=110&&ms<=1470))return false;
            double residual=ms-Estimate(e.Actual);
            if(Math.Abs(residual)>Math.Min(86,ms*.19))return false;
            double delta=Math.Max(-30,Math.Min(30,residual));
            double p=Bucket(e.Actual);
            double global=e.Actual<96 ? 0 : delta*(Count<3?.13:.055)/e.Actual;
            Rate=Math.Max(3,Math.Min(5.8,Rate+global));
            for(int i=0;i<trim.Length;i++){
                double weight=Math.Max(0,1-Math.Abs(p-i));
                trim[i]=Math.Max(-24,Math.Min(24,trim[i]+weight*delta*.17));
            }
            Count++;
            return true;
        }
        public static string Folder {
            get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"JumpCenter");}
        }
        string PathName {
            get {return Path.Combine(Folder,"timing.txt");}
        }
        public void Load(){
            try{
                double value;
                if(!double.TryParse(File.ReadAllText(PathName),NumberStyles.Float,CultureInfo.InvariantCulture,out value)||
                    !(value>=3&&value<=5.8))return;
                Rate=value; Count=3;
                string[] lines=File.ReadAllLines(Path.Combine(Folder,"adjustments.txt"));
                if(lines.Length!=trim.Length+1||lines[0]!=Rate.ToString("F6",CultureInfo.InvariantCulture))return;
                for(int i=0;i<trim.Length;i++)
                    if(double.TryParse(lines[i+1],NumberStyles.Float,CultureInfo.InvariantCulture,out value)&&Math.Abs(value)<=24)
                        trim[i]=value;
            }catch {}
        }
        public bool Save(){
            try{
                Directory.CreateDirectory(Folder);
                string[] values=new string[trim.Length+1];
                values[0]=Rate.ToString("F6",CultureInfo.InvariantCulture);
                for(int i=0;i<trim.Length;i++)values[i+1]=trim[i].ToString("F3",CultureInfo.InvariantCulture);
                File.WriteAllText(PathName,values[0]);
                File.WriteAllLines(Path.Combine(Folder,"adjustments.txt"),values);
                return true;
            }catch{return false;}
        }
    }
}
