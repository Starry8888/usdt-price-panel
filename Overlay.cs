using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Ticker {
    const int Layered=0x80000,Pass=0x20;
    protected override CreateParams CreateParams{
        get{var p=base.CreateParams;p.ExStyle|=Layered;return p;}
    }
    [StructLayout(LayoutKind.Sequential,Pack=1)]
    struct Blend {public byte Op,Flags,Alpha,Format;}
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int i,int val);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr source);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dc,ref Point dst,ref Size size,IntPtr src,ref Point pt,int color,ref Blend blend,int flags);
    void SetThrough(bool yes){
        opt.Through=yes;
        int style=GetWindowLong(Handle,-20);
        SetWindowLong(Handle,-20,yes?style|Pass:style&~Pass);
        if(yes)tip.Hide(this);
    }
    bool Render(){
        if(!IsHandleCreated||IsDisposed||Width<1||Height<1)return false;
        using(var img=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb)){
            using(var g=Graphics.FromImage(img))PaintPanel(g);
            IntPtr dc=CreateCompatibleDC(IntPtr.Zero),bmp=img.GetHbitmap(Color.FromArgb(0)),old=SelectObject(dc,bmp);
            try{
                Point pos=Location,origin=Point.Empty;Size size=Size;
                var blend=new Blend{Alpha=255,Format=1};
                return UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref size,dc,ref origin,0,ref blend,2);
            }finally{SelectObject(dc,old);DeleteObject(bmp);DeleteDC(dc);}
        }
    }
    void Background(Graphics g){
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
            int d=(int)(28*scale),x=Width-d,y=Height-d;
            path.AddArc(0,0,d,d,180,90);path.AddArc(x,0,d,d,270,90);path.AddArc(x,y,d,d,0,90);path.AddArc(0,y,d,d,90,90);path.CloseFigure();
            // One alpha unit keeps the empty space draggable in transparent mode.
            using(var bg=new SolidBrush(Color.FromArgb(theme==2?1:opt.Alpha*255/100,theme==1?Color.White:Color.Black)))g.FillPath(bg,path);
        }
    }
}
