using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

// Created only inside the child after the host verifies the worker session.
// Remote Desktop can draw its own cursor client-side, so paint a separate
// click-through marker here. Nothing is recorded or forwarded to the model.
sealed class DeskPointer:Form {
    readonly Timer clock=new Timer{Interval=20};
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]static extern bool GetCursorPos(out Point pt);
    [DllImport("user32.dll")]static extern bool SetCursorPos(int x,int y);
    const int R=48;
    Point last;
    int previous,pulse;
    bool agent,seen;
    DateTime moved;
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{
        get{
            var p=base.CreateParams;
            p.ExStyle|=0x08000000|0x80000|0x80|0x20; // no activation, layered, tool, transparent
            return p;
        }
    }
    internal DeskPointer(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        BackColor=TransparencyKey=Color.FromArgb(1,2,3);
        ClientSize=new Size(R*2,R*2);DoubleBuffered=true;
        clock.Tick+=delegate{RefreshPosition();};clock.Start();
    }
    static int Buttons(){
        return (GetAsyncKeyState(1)<0?1:0)|(GetAsyncKeyState(2)<0?2:0);
    }
    void RefreshPosition(){
        Point p;
        if(!GetCursorPos(out p)){Hide();return;}
        int b=Buttons();
        if((b&~previous)!=0)pulse=17;
        previous=b;
        if(!seen||p!=last||pulse>0||agent){
            seen=true;last=p;moved=DateTime.UtcNow;
            Location=new Point(p.X-R,p.Y-R);
            if(!Visible)Show();
            Invalidate();
            if(pulse>0)pulse--;
        }else if(Visible&&(DateTime.UtcNow-moved).TotalSeconds>1.3)Hide();
    }
    protected override void OnPaint(PaintEventArgs e){
        Draw(e.Graphics,agent,pulse);
    }
    internal static void Draw(Graphics g,bool active,int phase){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var c=active?Color.FromArgb(21,86,225):Color.FromArgb(0,139,124);
        int r=phase>0?42-phase*2:15;
        using(var edge=new Pen(Color.White,8))
        using(var ring=new Pen(phase>0?Color.FromArgb(245,112,26):c,4)){
            g.DrawEllipse(edge,R-r,R-r,r*2,r*2);g.DrawEllipse(ring,R-r,R-r,r*2,r*2);
        }
        if(!active)return;
        var arrow=new[]{new Point(R,R),new Point(R+3,R+36),new Point(R+12,R+27),new Point(R+20,R+43),
            new Point(R+28,R+39),new Point(R+20,R+23),new Point(R+34,R+22)};
        using(var border=new Pen(Color.White,6){LineJoin=LineJoin.Round})
        using(var ink=new SolidBrush(c)){
            g.DrawPolygon(border,arrow);g.FillPolygon(ink,arrow);
        }
    }
    internal static Point Step(Point from,Point to,double t){
        t=Math.Max(0,Math.Min(1,t));t=t*t*(3-2*t);
        return new Point((int)Math.Round(from.X+(to.X-from.X)*t),(int)Math.Round(from.Y+(to.Y-from.Y)*t));
    }
    internal static void Demand(Point expected,Func<bool> allowed){
        Point p;
        if(!allowed()||Buttons()!=0||!GetCursorPos(out p)||Math.Abs(p.X-expected.X)>2||Math.Abs(p.Y-expected.Y)>2)
            throw new InvalidOperationException("鼠标已被移动或授权已暂停，已停止操作。");
    }
    internal async Task MoveTo(Point target,Func<bool> allowed){
        Point from;
        if(!GetCursorPos(out from)||!SystemInformation.VirtualScreen.Contains(target))throw new Exception("目标不在子桌面内。");
        agent=true;pulse=0;
        Point previousPoint=from;
        for(int i=1;i<=25;i++){
            if(IsDisposed)throw new Exception("工作面板已退出。");
            Demand(previousPoint,allowed);
            var p=Step(from,target,i/25.0);
            if(!SetCursorPos(p.X,p.Y))throw new Exception("无法在子桌面定位鼠标。");
            previousPoint=p;RefreshPosition();
            await Task.Delay(17);
        }
        Demand(target,allowed);
        Hide(); // exclude the marker itself from the final UI Automation hit test
    }
    internal void Finish(bool invoked){
        if(IsDisposed)return;
        agent=false;
        if(invoked)pulse=18;
        moved=DateTime.UtcNow;
        RefreshPosition();
    }
    protected override void Dispose(bool disposing){
        if(disposing)clock.Dispose();
        base.Dispose(disposing);
    }
}
