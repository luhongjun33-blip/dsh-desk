using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Only the hollow black perimeter receives input. The center belongs to RDP.
sealed class DragBorder : Form {
    sealed class OwnerWindow : IWin32Window {
        public IntPtr Handle {get;private set;}
        internal OwnerWindow(IntPtr h){Handle=h;}
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { internal int Left,Top,Right,Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    IntPtr host;
    Point grab,origin;
    Rectangle start;
    int thickness;
    bool moving;
    internal bool Moving {get{return moving;}}
    internal DragBorder(){
        Text="DSH 小桌面 · 拖动边框";
        FormBorderStyle=FormBorderStyle.None;
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;
        ShowInTaskbar=false;
        BackColor=Color.Black;
        Cursor=Cursors.SizeAll;
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;return p;}
    }
    internal static int WidthFor(uint dpi){return Math.Max(5,(int)Math.Round(6*dpi/96.0));}
    internal static Region Perimeter(Size size,int width){
        var r=new Region(new Rectangle(Point.Empty,size));
        r.Exclude(new Rectangle(width,width,size.Width-2*width,size.Height-2*width));
        return r;
    }
    internal static Point Constrain(Rectangle proposed,Rectangle work){
        return new Point(Math.Max(work.Left,Math.Min(work.Right-proposed.Width,proposed.X)),
                         Math.Max(work.Top,Math.Min(work.Bottom-proposed.Height,proposed.Y)));
    }
    internal void Follow(IntPtr window,Rectangle desktop){
        if(IsDisposed)return;
        if(window==IntPtr.Zero||!IsWindowVisible(window)||IsIconic(window)||IsZoomed(window)||desktop.Width<100||desktop.Height<80){
            if(moving){moving=false;Capture=false;}
            if(Visible)Hide();
            return;
        }
        if(moving)return;
        host=window;
        int width=WidthFor(GetDpiForWindow(window));
        var outer=Rectangle.Inflate(desktop,width,width);
        bool reshape=thickness!=width||Size!=outer.Size||Region==null;
        if(Bounds!=outer)Bounds=outer;
        if(reshape){thickness=width;Region=Perimeter(outer.Size,width);}
        if(!Visible)Show(new OwnerWindow(host));
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        Rect bounds;
        if(e.Button!=MouseButtons.Left||!GetWindowRect(host,out bounds))return;
        grab=PointToScreen(e.Location);
        origin=new Point(bounds.Left,bounds.Top);
        start=Bounds;
        moving=true;Capture=true;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(!moving||!Capture)return;
        var mouse=PointToScreen(e.Location);
        var target=start;
        target.Offset(mouse.X-grab.X,mouse.Y-grab.Y);
        var dest=Constrain(target,Screen.FromRectangle(target).WorkingArea);
        int dx=dest.X-start.Left,dy=dest.Y-start.Top;
        if(Location==dest)return;
        // NOSIZE | NOZORDER | NOACTIVATE | NOOWNERZORDER
        if(SetWindowPos(host,IntPtr.Zero,origin.X+dx,origin.Y+dy,0,0,0x215))Location=dest;
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button==MouseButtons.Left){moving=false;Capture=false;}
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        if(!Capture)moving=false;
        base.OnMouseCaptureChanged(e);
    }
}
