using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.IO;
static class I {
  static GraphicsPath Round(float x,float y,float w,float h,float r){ var p=new GraphicsPath(); float d=2*r; p.AddArc(x,y,d,d,180,90); p.AddArc(x+w-d,y,d,d,270,90); p.AddArc(x+w-d,y+h-d,d,d,0,90); p.AddArc(x,y+h-d,d,d,90,90); p.CloseFigure(); return p; }
  static Bitmap Draw(int n){
    int k=n<64?8:4, N=n*k; var big=new Bitmap(N,N,PixelFormat.Format32bppArgb);
    using(var g=Graphics.FromImage(big)){ g.SmoothingMode=SmoothingMode.AntiAlias; g.ScaleTransform(N/256f,N/256f);
      using(var p=Round(8,8,240,240,54)) using(var b=new LinearGradientBrush(new Point(0,0),new Point(256,256),Color.FromArgb(22,196,140),Color.FromArgb(9,92,110))) g.FillPath(b,p);
      using(var pad=new GraphicsPath(FillMode.Winding)){
        pad.AddPath(Round(42,80,172,82,40),false);
        pad.AddPolygon(new[]{new PointF(44,112),new PointF(110,140),new PointF(74,192),new PointF(40,186)}); pad.AddPolygon(new[]{new PointF(216,186),new PointF(182,192),new PointF(146,140),new PointF(212,112)});
        pad.AddEllipse(34,146,50,50); pad.AddEllipse(172,146,50,50);
        g.FillPath(Brushes.White,pad); }
      using(var b=new SolidBrush(Color.FromArgb(10,104,112))){ float t=n<=20?20:16; g.FillRectangle(b,88-t/2,98,t,48); g.FillRectangle(b,64,122-t/2,48,t);
        if(n<=20) g.FillEllipse(b,150,104,36,36); else { g.FillEllipse(b,146,120,22,22); g.FillEllipse(b,170,100,22,22);} } }
    var o=new Bitmap(n,n,PixelFormat.Format32bppArgb); using(var g=Graphics.FromImage(o)){ g.InterpolationMode=InterpolationMode.HighQualityBicubic; g.PixelOffsetMode=PixelOffsetMode.HighQuality; g.DrawImage(big,new Rectangle(0,0,n,n)); } big.Dispose(); return o; }
  static byte[] Dib(Bitmap b){ int n=b.Width; var m=new MemoryStream(); var w=new BinaryWriter(m); w.Write(40); w.Write(n); w.Write(n*2); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
    for(int y=n-1;y>=0;y--) for(int x=0;x<n;x++) w.Write(b.GetPixel(x,y).ToArgb()); w.Write(new byte[((n+31)/32*4)*n]); return m.ToArray(); }
  static void Main(string[] a){ var sizes=new[]{16,20,24,32,40,48,64,256}; var data=new List<byte[]>(); var sheet=new Bitmap(560,276); 
    using(var g=Graphics.FromImage(sheet)){ g.Clear(Color.FromArgb(45,45,48)); int x=266; foreach(int n in sizes){ var b=Draw(n); if(n==256){ var m=new MemoryStream(); b.Save(m,ImageFormat.Png); data.Add(m.ToArray()); g.DrawImageUnscaled(b,4,10);} else { data.Add(Dib(b)); g.DrawImageUnscaled(b,x,110); x+=n+6; } } }
    sheet.Save(a[1]); using(var w=new BinaryWriter(File.Create(a[0]))){ w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length); int off=6+16*sizes.Length; for(int i=0;i<sizes.Length;i++){ byte s=(byte)(sizes[i]%256); w.Write(s); w.Write(s); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(data[i].Length); w.Write(off); off+=data[i].Length; } foreach(var d in data) w.Write(d); } }
}
