using System;
using System.Drawing;

namespace Landing{
    class Probe {
        static void Main(string[] args) {
            Console.OutputEncoding=System.Text.Encoding.UTF8;
            Frame prev=null;
            foreach(string arg in args) {
                using(Bitmap b=new Bitmap(arg)){
                    Frame f=new Frame(b);
                    Console.WriteLine("{0} {1}x{2}  {3}",arg,b.Width,b.Height,f);
                    if(prev!=null)Console.WriteLine(LandingError.Measure(prev,f));
                    prev=f;
                }
            }
        }
    }
}
