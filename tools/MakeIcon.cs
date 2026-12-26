using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class MakeIcon {
    static byte[] Layer(int size) {
        using(var b=new Bitmap(size,size,PixelFormat.Format32bppArgb))
        using(var g=Graphics.FromImage(b))
        using(var strip=new MemoryStream()){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(size/64f,size/64f);
            using(var path=new GraphicsPath())
            using(var brush=new LinearGradientBrush(new Rectangle(0,0,64,64),Color.FromArgb(0,143,119),Color.FromArgb(0,83,76),65f))
            using(var ring=new Pen(Color.White,4.5f))
            using(var dot=new SolidBrush(Color.FromArgb(255,193,77))) {
                path.AddArc(2,2,28,28,180,90);path.AddArc(34,2,28,28,270,90);
                path.AddArc(34,34,28,28,0,90);path.AddArc(2,34,28,28,90,90);path.CloseFigure();
                g.FillPath(brush,path);
                g.DrawEllipse(ring,14,14,36,36);
                g.DrawLine(ring,32,8,32,20);g.DrawLine(ring,32,44,32,56);
                g.DrawLine(ring,8,32,20,32);g.DrawLine(ring,44,32,56,32);
                g.FillEllipse(dot,25,25,14,14);
            }
            b.Save(strip,ImageFormat.Png);
            return strip.ToArray();
        }
    }
    static void Main(string[] args) {
        int[] sizes={16,24,32,48,64,128,256};
        byte[][] data=new byte[sizes.Length][];
        using(var w=new BinaryWriter(File.Create(args[0]))){
            w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)sizes.Length);
            int off=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++){
                data[i]=Layer(sizes[i]);
                w.Write((byte)sizes[i]);w.Write((byte)sizes[i]);w.Write((ushort)0);
                w.Write((ushort)1);w.Write((ushort)32);w.Write(data[i].Length);w.Write(off);
                off+=data[i].Length;
            }
            foreach(var d in data)w.Write(d);
        }
    }
}
