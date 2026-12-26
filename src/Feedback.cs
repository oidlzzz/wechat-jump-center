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
            result.Valid=result.Match>.49 && Math.Abs(result.Side)<7 && Math.Abs(ex)<32 && dx>39 && Math.Abs(result.Actual/a.Aim-1)<.24;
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
        public double Duration(Frame a){return Rate*a.Aim+Bias;}
        public bool Learn(LandingError e,double ms) {
            if(!e.Valid)return false;
            double rate=(ms-Bias)/e.Actual;
            if(rate<3.0||rate>5.8||Math.Abs(rate/Rate-1)>.24)return false;
            double weight=Count==0?.4:Count<4?.26:.16;
            Rate+=Math.Max(-.36,Math.Min(.36,rate-Rate))*weight;
            Count++;
            return true;
        }
        string PathName {
            get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"JumpCenter","timing.txt");}
        }
        public void Load(){
            try{
                double value;
                if(double.TryParse(File.ReadAllText(PathName),NumberStyles.Float,CultureInfo.InvariantCulture,out value)&&value>=3&&value<=5.8) {
                    Rate=value; Count=2;
                }
            }catch {}
        }
        public bool Save(){
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(PathName));
                File.WriteAllText(PathName,Rate.ToString("F6",CultureInfo.InvariantCulture));
                return true;
            }catch{return false;}
        }
    }
}
