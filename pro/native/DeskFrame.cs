using System;
using System.Drawing;
using System.Runtime.InteropServices;

// Clip the top-level window in physical pixels. The RDP surface never moves
// or changes scale, even while revealing the toolbar or Windows taskbar.
sealed class DeskFrame : IDisposable {
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { internal int Left,Top,Right,Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Rect bounds);
    [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr window,IntPtr region,bool redraw);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l,int t,int r,int b);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window,uint flags);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent,IntPtr child);
    DragBorder border;
    IntPtr owner;
    Rectangle applied;
    bool updating;
    long until,edgeSince=-1;
    readonly System.Diagnostics.Stopwatch time=System.Diagnostics.Stopwatch.StartNew();
    internal static Rectangle Crop(Rectangle desktop,int bottom){
        int cut=(int)Math.Ceiling(desktop.Height*Math.Max(0,Math.Min(180,bottom))/900.0);
        return new Rectangle(desktop.X,desktop.Y,desktop.Width,desktop.Height-cut);
    }
    internal static bool AtEdge(Rectangle area,Point p){
        int pad=Math.Max(5,Math.Min(14,area.Width/70));
        return area.Contains(p)&&(p.Y<area.Top+pad||p.Y>=area.Bottom-pad);
    }
    internal bool RevealAt(long now,bool edge,bool inTools){
        if(edge){
            if(edgeSince<0)edgeSince=now;
            if(now-edgeSince>=160)until=now+1800;
        }else edgeSince=-1;
        if(inTools&&now<until)until=now+1800;
        return now<until;
    }
    internal void Reveal(){
        until=time.ElapsedMilliseconds+3500;
        Restore();
    }
    void Restore(){
        if(border!=null&&!border.IsDisposed)border.Follow(IntPtr.Zero,Rectangle.Empty);
        if(owner!=IntPtr.Zero&&SetWindowRgn(owner,IntPtr.Zero,true)!=0)owner=IntPtr.Zero;
    }
    internal void Update(IntPtr host,IntPtr view,bool enabled,int bottom){
        if(updating)return;
        updating=true;
        try {
            Rect window,rdp;
            if(owner!=host)owner=IntPtr.Zero;
            if(!enabled||!IsChild(host,view)||!IsWindowVisible(view)||IsIconic(host)||IsZoomed(host)||
               !GetWindowRect(host,out window)||!GetWindowRect(view,out rdp)){
                Restore();edgeSince=-1;return;
            }
            var clip=Crop(Rectangle.FromLTRB(rdp.Left,rdp.Top,rdp.Right,rdp.Bottom),bottom);
            if(clip.Width<200||clip.Height<100||clip.Left<window.Left||clip.Top<window.Top||
               clip.Right>window.Right||clip.Bottom>window.Bottom){Restore();return;}
            Point p;
            bool inside=GetCursorPos(out p)&&Rectangle.FromLTRB(window.Left,window.Top,window.Right,window.Bottom).Contains(p)
                &&GetAncestor(WindowFromPoint(p),2)==host;
            if(border!=null&&border.Moving){edgeSince=-1;return;}
            if(RevealAt(time.ElapsedMilliseconds,inside&&AtEdge(clip,p),inside&&!clip.Contains(p))){
                Restore();return;
            }
            var surface=clip;
            clip.Offset(-window.Left,-window.Top);
            if(owner==host&&clip==applied){border.Follow(host,surface);return;}
            IntPtr region=CreateRectRgn(clip.Left,clip.Top,clip.Right,clip.Bottom);
            if(region==IntPtr.Zero)return;
            if(SetWindowRgn(host,region,true)==0){DeleteObject(region);return;}
            if(border==null||border.IsDisposed)border=new DragBorder();
            owner=host;applied=clip;
            border.Follow(host,surface);
        }finally{updating=false;}
    }
    public void Dispose(){Restore();if(border!=null){border.Dispose();border=null;}}
}
