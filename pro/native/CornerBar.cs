using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// An owned window above the ActiveX surface. Only its small footprint
// intercepts the mouse; the surrounding black perimeter remains draggable.
sealed class CornerBar:Form {
    sealed class Host:IWin32Window {
        public IntPtr Handle {get;private set;}
        internal Host(IntPtr window){Handle=window;}
    }
    [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")]static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr window);
    readonly ToolTip hints=new ToolTip{InitialDelay=320,ReshowDelay=100,ShowAlways=true};
    readonly Action<string> run;
    readonly Button fold,path,history,pin,access,size,disconnect,park;
    bool compact;
    string layout="";
    static readonly Color Ink=Color.FromArgb(24,30,42);
    static readonly Color Blue=Color.FromArgb(44,102,225);
    static readonly Color Red=Color.FromArgb(190,55,48);
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams {
        get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;return p;}
    }
    internal CornerBar(Action<string> action){
        run=action;
        Text="DSH 小桌面 · 右下角工具栏";
        AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
        BackColor=Ink;DoubleBuffered=true;
        fold=Add(0);path=Add(1);history=Add(2);pin=Add(3);access=Add(4);size=Add(5);disconnect=Add(6);park=Add(7);
        fold.Click+=delegate{compact=!compact;layout="";};
    }
    Button Add(int icon){
        var b=new Button{FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false,
            TabStop=false,Cursor=Cursors.Hand,BackColor=Ink,ForeColor=Color.White,
            AccessibleRole=AccessibleRole.PushButton};
        b.FlatAppearance.BorderSize=0;
        b.FlatAppearance.MouseOverBackColor=Color.FromArgb(64,78,103);
        b.FlatAppearance.MouseDownBackColor=Color.FromArgb(47,62,83);
        b.Paint+=(sender,e)=>PaintButton(b,icon,e.Graphics);
        if(icon!=0)b.Click+=delegate{if(b.Enabled&&b.Visible)run(b.AccessibleName);};
        Controls.Add(b);
        return b;
    }
    void PaintButton(Button b,int icon,Graphics g){
        int h=b.ClientSize.Height;
        if(h<4)return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var ink=b.Enabled?Color.White:Color.FromArgb(152,164,187);
        if(icon==4||icon==5){
            using(var font=new Font("Microsoft YaHei UI",h*.43f,FontStyle.Bold,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,b.AccessibleName,font,b.ClientRectangle,ink,
                    TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            return;
        }
        var state=g.Save();
        g.TranslateTransform((b.Width-h)/2f,0);g.ScaleTransform(h/28f,h/28f);
        using(var pen=new Pen(ink,1.6f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
            if(icon==6){
                g.DrawArc(pen,6,6,16,16,-54,288);g.DrawLine(pen,14,5,14,14);
            }else if(icon==7){g.DrawLine(pen,7,16,21,16);}
            else if(icon==0){
                if(compact){for(int x=8;x<=20;x+=6)g.FillEllipse(Brushes.White,x-1.5f,12.5f,3,3);}
                else g.DrawLines(pen,new[]{new Point(12,9),new Point(17,14),new Point(12,19)});
            }else if(icon==1){
                g.DrawPolygon(pen,new[]{new Point(6,8),new Point(12,8),new Point(14,10),new Point(22,10),new Point(22,20),new Point(6,20)});
                g.DrawLine(pen,6,12,22,12);
            }else if(icon==2){
                g.DrawArc(pen,6,6,16,16,208,305);g.DrawLines(pen,new[]{new Point(6,7),new Point(6,12),new Point(11,12)});
                g.DrawLines(pen,new[]{new Point(14,10),new Point(14,14),new Point(17,16)});
            }else{
                g.TranslateTransform(14,14);g.RotateTransform(36);g.TranslateTransform(-14,-14);
                var head=new[]{new Point(9,6),new Point(19,6),new Point(17,8),new Point(17,13),new Point(20,16),new Point(8,16),new Point(11,13),new Point(11,8)};
                if(b.AccessibleName=="取消置顶")g.FillPolygon(Brushes.LightSkyBlue,head);
                g.DrawPolygon(pen,head);g.DrawLine(pen,14,16,14,23);
            }
        }
        g.Restore(state);
    }
    static Region Round(Size s,int diameter){
        using(var p=new GraphicsPath()){
            int d=Math.Min(diameter,Math.Min(s.Width,s.Height));
            p.AddArc(0,0,d,d,180,90);p.AddArc(s.Width-d,0,d,d,270,90);
            p.AddArc(s.Width-d,s.Height-d,d,d,0,90);p.AddArc(0,s.Height-d,d,d,90,90);p.CloseFigure();
            return new Region(p);
        }
    }
    static int Px(int n,int dpi){return (int)Math.Round(n*dpi/96.0);}
    internal static Rectangle Place(Rectangle area,Size size,int dpi){
        int inset=Px(8,dpi);
        return new Rectangle(area.Right-inset-size.Width,area.Bottom-inset-size.Height,size.Width,size.Height);
    }
    void Put(Button b,string label,int w,int dpi,ref int left,Color color,bool show){
        if(!show){b.Visible=false;return;}
        int padding=Px(4,dpi),height=Px(28,dpi);
        b.AccessibleName=label;hints.SetToolTip(b,label);
        b.SetBounds(left,padding,Px(w,dpi),height);
        b.BackColor=color;b.Region=Round(b.Size,Px(10,dpi));
        b.Visible=true;b.Invalidate();
        left+=b.Width+Px(2,dpi);
    }
    internal void Follow(IntPtr host,Rectangle area,bool mini,bool pinned,bool enabled,bool granted){
        if(IsDisposed)return;
        if(host==IntPtr.Zero||area.Width<150||area.Height<80||IsIconic(host)||!IsWindowVisible(host)||!IsWindowEnabled(host)){
            if(Visible)Hide();
            return;
        }
        int dpi=Math.Max(96,(int)GetDpiForWindow(host));
        bool small=compact||area.Width<Px(346,dpi);
        string key=dpi+"-"+small+mini+pinned+enabled+granted;
        if(key!=layout){
            layout=key;
            int x=Px(4,dpi);
            Put(fold,small?"展开工具栏":"收起工具栏",28,dpi,ref x,Ink,true);
            Put(disconnect,"断开桌面",28,dpi,ref x,Ink,!small);
            Put(park,"最小化并保留连接",28,dpi,ref x,Ink,!small);
            Put(path,"面板路径",30,dpi,ref x,Ink,!small);
            Put(history,"操作记录",30,dpi,ref x,Ink,!small);
            Put(pin,pinned?"取消置顶":"置顶",30,dpi,ref x,Ink,!small);
            access.Enabled=enabled||granted;
            Put(access,granted?"立即接管":"交给 AI",granted?72:62,dpi,ref x,granted?Red:Ink,granted||!small);
            Put(size,mini?"放大":"小窗",50,dpi,ref x,Blue,!small);
            ClientSize=new Size(x+Px(4,dpi)-Px(2,dpi),Px(28,dpi)+2*Px(4,dpi));
            Region=Round(ClientSize,Px(17,dpi));
        }
        var at=Place(area,Size,dpi);
        if(Bounds!=at)Bounds=at;
        if(!Visible)Show(new Host(host));
    }
    protected override void Dispose(bool disposing){if(disposing)hints.Dispose();base.Dispose(disposing);}
}
