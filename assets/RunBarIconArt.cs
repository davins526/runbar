using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
public static class RunBarIconArt {
    static GraphicsPath Tile(){
        var p=new GraphicsPath();var r=new RectangleF(4,4,56,56);float d=26;
        p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();
        return p;
    }
    static Bitmap Draw(int n){
        var b=new Bitmap(n,n,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(b)){
            g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.ScaleTransform(n/64f,n/64f);
            using(var p=Tile())
            using(var brush=new LinearGradientBrush(new RectangleF(0,0,64,64),Color.White,Color.FromArgb(219,219,219),70)){
                g.FillPath(brush,p);
                using(var border=new Pen(Color.FromArgb(240,255,255,255),1f))g.DrawPath(border,p);
            }
            using(var stroke=new Pen(Color.FromArgb(21,21,21),7.2f)){
                stroke.StartCap=LineCap.Round;stroke.EndCap=LineCap.Round;stroke.LineJoin=LineJoin.Round;
                g.DrawLines(stroke,new[]{new PointF(19.2f,21.2f),new PointF(30.2f,32f),new PointF(19.2f,42.8f)});
            }
            using(var ink=new SolidBrush(Color.FromArgb(21,21,21)))g.FillEllipse(ink,37.3f,36.2f,8.7f,8.7f);
        }
        return b;
    }
    static byte[] Dib(Bitmap b) {
        int n=b.Width,maskStride=((n+31)/32)*4;
        using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){
            w.Write(40);w.Write(n);w.Write(2*n);w.Write((ushort)1);w.Write((ushort)32);
            w.Write(0);w.Write((n*4+maskStride)*n);w.Write(0);w.Write(0);w.Write(0);w.Write(0);
            var data=b.LockBits(new Rectangle(0,0,n,n),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            var row=new byte[n*4];
            try{
                for(int y=n-1;y>=0;y--){Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);w.Write(row);}
                for(int y=n-1;y>=0;y--){
                    Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);var mask=new byte[maskStride];
                    for(int x=0;x<n;x++)if(row[4*x+3]==0)mask[x/8]|=(byte)(0x80>>(x%8));
                    w.Write(mask);
                }
            }finally{b.UnlockBits(data);}
            return m.ToArray();
        }
    }
    public static void Write(string ico,string png) {
        int[] sizes={16,20,24,32,40,48,64,128,256};
        var frames=new byte[sizes.Length][];
        for(int i=0;i<sizes.Length;i++)using(var b=Draw(sizes[i])){
            if(sizes[i]==256)b.Save(png,ImageFormat.Png);frames[i]=Dib(b);
        }
        using(var file=File.Create(ico))using(var w=new BinaryWriter(file)){
            w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)sizes.Length);int offset=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++){
                byte s=(byte)(sizes[i]%256);w.Write(s);w.Write(s);w.Write((byte)0);w.Write((byte)0);
                w.Write((ushort)1);w.Write((ushort)32);w.Write(frames[i].Length);w.Write(offset);offset+=frames[i].Length;
            }
            foreach(var frame in frames)w.Write(frame);
        }
    }
}
