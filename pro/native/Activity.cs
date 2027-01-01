using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using Map=System.Collections.Generic.Dictionary<string,object>;

// The stream contains tool names and timing only. Child operations add a
// relative target, never document contents or tool results.
sealed class Activity {
    internal string Key,Title,Detail,State="执行中";
    internal DateTime Started=DateTime.Now,Ended;
    internal bool Running {get{return Ended==default(DateTime);}}
    internal string Duration {
        get{
            var elapsed=(Running?DateTime.Now:Ended)-Started;
            return elapsed.TotalSeconds<1?"< 1 秒":(int)elapsed.TotalSeconds+" 秒";
        }
    }
    internal static string Label(string name){
        switch(name){
            case "web_search":return "搜索网页";
            case "web_fetch":return "读取网页";
            case "read":return "读取文件";
            case "read_image":return "查看图片";
            case "write":return "写入文件";
            case "edit":case "apply_patch":case "str_replace_editor":return "编辑文件";
            case "glob":case "grep":return "搜索文件";
            case "pwsh":case "bash":return "执行命令";
            case "document_render":return "预览文档";
            case "document_convert":return "转换文档";
            case "list":return "查看文件夹";
            case "explore":return "打开资源管理器";
            case "mkdir":return "新建文件夹";
            case "office":return "创建 Office 文档";
            case "controls":return "读取窗口控件";
            case "press":return "操作窗口控件";
            default:return name;
        }
    }
}

sealed class ActivityBoard:Control {
    readonly List<Activity> items=new List<Activity>();
    internal Activity Current {get{return items.FirstOrDefault(i=>i.Running&&!i.Key.StartsWith("tool-"))??items.FirstOrDefault(i=>i.Running)??items.FirstOrDefault();}}
    internal int ActiveCount {get{return items.Count(i=>i.Running);}}
    internal ActivityBoard(){
        DoubleBuffered=true;ResizeRedraw=true;Dock=DockStyle.Fill;
        AccessibleName="当前对话的工具活动";
    }
    internal void Start(string key,string title,string detail){
        items.Insert(0,new Activity{Key=key,Title=title,Detail=detail});
        if(items.Count>32){
            int n=items.FindLastIndex(i=>!i.Running);
            items.RemoveAt(n<0?items.Count-1:n);
        }
        Invalidate();
    }
    internal void Step(string key,string stage){
        var item=items.Find(i=>i.Running&&i.Key==key);
        if(item!=null){item.Title=stage;Invalidate();}
    }
    internal void Finish(string key,string state){
        var item=items.Find(i=>i.Running&&i.Key==key);
        if(item==null)return;
        item.Ended=DateTime.Now;item.State=state;
        items.Remove(item);items.Insert(0,item);Invalidate();
    }
    internal bool InTurn {get;private set;}
    internal void ClearConversation(){
        InTurn=false;items.Clear();Invalidate();
    }
    internal void Observe(Map m){
        string key="tool-"+m.S("token"),tool=m.S("tool");
        switch(m.S("phase")){
            case "turn":case "idle":
                InTurn=m.S("phase")=="turn";Invalidate();break;
            case "start":Start(key,Activity.Label(tool),tool);break;
            case "done":Finish(key,"已完成");break;
            case "failed":Finish(key,"失败");break;
            case "cancelled":Finish(key,"已取消");break;
        }
    }
    static readonly Color Ink=Color.FromArgb(21,42,79),Muted=Color.FromArgb(80,102,140),
        Blue=Color.FromArgb(39,93,218),Green=Color.FromArgb(0,120,98);
    static Color Tone(Activity item){
        return item.Running?Blue:item.State=="已完成"?Green:Color.FromArgb(175,76,34);
    }
    static void Card(Graphics g,RectangleF box,float r,Color c){
        using(var p=new GraphicsPath())using(var b=new SolidBrush(c)){
            float d=2*r;
            p.AddArc(box.X,box.Y,d,d,180,90);p.AddArc(box.Right-d,box.Y,d,d,270,90);
            p.AddArc(box.Right-d,box.Bottom-d,d,d,0,90);p.AddArc(box.X,box.Bottom-d,d,d,90,90);
            p.CloseFigure();g.FillPath(b,p);
        }
    }
    static void Line(Graphics g,string s,float x,float y,float w,float size,Color color,bool bold=false,bool right=false){
        using(var f=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(color))
        using(var fmt=new StringFormat{FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter,
            Alignment=right?StringAlignment.Far:StringAlignment.Near,LineAlignment=StringAlignment.Center}){
            g.DrawString(s,f,brush,new RectangleF(x,y,w,26),fmt);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        if(Width<1||Height<1)return;
        Graphics g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using(var bg=new LinearGradientBrush(ClientRectangle,Color.FromArgb(211,231,255),Color.FromArgb(169,193,255),35f))
            g.FillRectangle(bg,ClientRectangle);
        float scale=Math.Min(Width/500f,Height/276f);
        g.ScaleTransform(scale,scale);
        float w=Width/scale,h=Height/scale;
        using(var wave=new SolidBrush(Color.FromArgb(110,255,255,255)))
            g.FillEllipse(wave,w*.45f,-h*.6f,w,h*1.35f);
        using(var wave=new SolidBrush(Color.FromArgb(74,53,107,240)))
            g.FillEllipse(wave,w*-.51f,h*.69f,w*1.45f,h*1.3f);
        float x=(w-464)/2,y=(h-242)/2;
        g.TranslateTransform(x,y);
        Card(g,new RectangleF(0,4,464,242),16,Color.FromArgb(25,40,60,128));
        Card(g,new RectangleF(0,0,464,242),16,Color.FromArgb(245,250,252,255));
        var current=Current;
        var tone=current==null?Blue:Tone(current);
        Card(g,new RectangleF(20,20,44,44),12,tone);
        using(var p=new Pen(Color.White,3){StartCap=LineCap.Round,EndCap=LineCap.Round}){
            for(int i=-2;i<=2;i++){
                float dy=i==0?11:Math.Abs(i)==1?7:3;
                g.DrawLine(p,42+i*6,42-dy,42+i*6,42+dy);
            }
        }
        Line(g,current==null?(InTurn?"DSH 正在处理":"等待 DSH 操作"):current.Title,76,15,270,19,Ink,true);
        Line(g,current==null?(InTurn?"使用工具时，进度会自动显示在这里":"在当前对话发送任务，工具活动会显示在这里"):current.Detail,76,42,current==null?368:268,13,Muted);
        Line(g,current==null?(InTurn?"进行中":"已就绪"):current.State,337,14,107,14,tone,true,true);
        if(current!=null)Line(g,current.Duration,352,41,92,13,Muted,false,true);
        using(var p=new Pen(Color.FromArgb(220,230,247)))g.DrawLine(p,20,81,444,81);
        Line(g,"最近操作",20,90,160,13,Muted,true);
        Line(g,ActiveCount>0?ActiveCount+" 项进行中":"仅当前对话",260,90,184,13,Muted,false,true);
        int row=0;
        foreach(var item in items.Where(i=>i!=current).OrderByDescending(i=>i.Running).Take(3)){
            int top=123+row++*36;
            Line(g,item.Started.ToString("HH:mm:ss"),20,top,75,13,Muted);
            Line(g,item.Title+(item.Detail==item.Title?"":"  ·  "+item.Detail),100,top,254,14,Ink);
            Line(g,item.State,357,top,87,13,Tone(item),false,true);
        }
        if(row==0){
            Line(g,current==null?"暂无操作记录":"后续操作会依次显示在这里",20,143,424,15,Ink);
            Line(g,"普通工具仅显示名称和状态，不显示输入和返回内容。",20,174,424,13,Muted);
        }
    }
}
