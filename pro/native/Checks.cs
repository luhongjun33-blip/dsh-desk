using System;
using System.IO;
using System.IO.Compression;
using Map=System.Collections.Generic.Dictionary<string,object>;

static class Checks {
    static int count;
    static void Require(bool ok,string msg){if(!ok)throw new Exception(msg);count++;}
    static void Deny(Action a){try{a();}catch{count++;return;}throw new Exception("Unexpectedly accepted");}
    static void Fixture(string file,string part,string xml){
        using(var zip=ZipFile.Open(file,ZipArchiveMode.Create))
        using(var w=new StreamWriter(zip.CreateEntry(part).Open(),Pro.Utf8))w.Write(xml);
    }
    internal static void Run(){
        using(var board=new ActivityBoard()){
            board.Observe(new Map{{"phase","turn"}});
            Require(board.InTurn&&board.ActiveCount==0,"turn starts without a tool");
            var event1=new Map{{"tool","read"},{"token","1"},{"phase","start"},{"text","secret"}};
            board.Observe(event1);
            Require(board.Current.Detail=="read"&&board.Current.Title=="读取文件","activity privacy");
            board.Start("2","并行操作","测试");
            Require(board.ActiveCount==2,"parallel activities");
            board.Step("2","保存文档");
            Require(board.Current.Title=="保存文档","live Office stage");
            board.Finish("2","失败");
            Require(board.ActiveCount==1&&board.Current.Running,"pending activity");
            event1["phase"]="done";board.Observe(event1);
            Require(board.ActiveCount==0&&board.Current.State=="已完成","activity complete");
            board.Observe(new Map{{"phase","idle"}});
            Require(!board.InTurn&&board.Current!=null,"idle retains last activity");
            board.ClearConversation();
            Require(!board.InTurn&&board.Current==null,"clear on conversation change");
        }
        var start=new System.Drawing.Point(1400,880);var end=new System.Drawing.Point(0,0);
        Require(DeskPointer.Step(start,end,-1)==start&&DeskPointer.Step(start,end,1.2)==end,"pointer clamp");
        Require(DeskPointer.Step(start,end,0.5)==new System.Drawing.Point(700,440),"pointer midpoint");
        Deny(()=>DeskPointer.Demand(end,()=>false));
        using(var bmp=new System.Drawing.Bitmap(96,96))using(var g=System.Drawing.Graphics.FromImage(bmp)){
            DeskPointer.Draw(g,true,0);Require(bmp.GetPixel(56,66).B>200,"arrow");
            g.Clear(System.Drawing.Color.Transparent);DeskPointer.Draw(g,false,6);Require(bmp.GetPixel(78,48).R>220,"click");
        }
        var area=new System.Drawing.Rectangle(1284,649,768,480);
        var clip=DeskFrame.Crop(area,48);
        Require(clip.Height==454&&clip.Width==768&&clip.Location==area.Location,"mini crop");
        Require(DeskFrame.Crop(area,0)==area,"no taskbar");
        Require(DeskFrame.AtEdge(clip,clip.Location)&&DeskFrame.AtEdge(clip,new System.Drawing.Point(1300,clip.Bottom-1)),"reveal edges");
        Require(!DeskFrame.AtEdge(clip,new System.Drawing.Point(1320,800))&&!DeskFrame.AtEdge(clip,new System.Drawing.Point(1320,clip.Bottom)),"ignore interior and outside");
        using(var frame=new DeskFrame()){
            Require(!frame.RevealAt(0,true,false)&&frame.RevealAt(180,true,false),"hover debounce");
            Require(frame.RevealAt(1500,false,true)&&frame.RevealAt(2600,false,false)&&!frame.RevealAt(3500,false,false),"hold controls then hide");
        }
        Require(Resume.Key(27,100,28,200)=="27 100 28 200","resume identity");
        Require(Resume.Key(27,100,28,201)!=Resume.Key(27,100,28,200),"reused session");
        Require(Resume.Key(27,100,27,200)==null&&Resume.Key(27,100,28,0)==null,"invalid resume");
        Require(DragBorder.WidthFor(96)==6&&DragBorder.WidthFor(144)==9,"drag DPI");
        using(var ring=DragBorder.Perimeter(new System.Drawing.Size(786,472),9)){
            Require(ring.IsVisible(0,225)&&ring.IsVisible(785,225)&&ring.IsVisible(370,0)&&ring.IsVisible(370,471),"drag all sides");
            Require(!ring.IsVisible(9,9)&&!ring.IsVisible(776,462)&&!ring.IsVisible(384,227),"desktop hit testing");
        }
        Require(DragBorder.Constrain(new System.Drawing.Rectangle(-1900,900,786,472),new System.Drawing.Rectangle(-1920,0,1920,1080))==new System.Drawing.Point(-1900,608),"keep border reachable");
        var bar=CornerBar.Place(clip,new System.Drawing.Size(384,54),144);
        Require(bar.Right==clip.Right-12&&bar.Bottom==clip.Bottom-12&&clip.Contains(bar),"corner toolbar at 150 percent");
        var negative=CornerBar.Place(new System.Drawing.Rectangle(-1920,-100,900,450),new System.Drawing.Size(255,36),96);
        Require(negative.Right==-1028&&negative.Bottom==342,"toolbar negative coordinates");
        Require(PanelWindow.KeepOpen(28,false,System.Windows.Forms.CloseReason.UserClosing),"close parks live viewer");
        Require(!PanelWindow.KeepOpen(28,true,System.Windows.Forms.CloseReason.UserClosing),"explicit disconnect");
        Require(!PanelWindow.KeepOpen(-1,false,System.Windows.Forms.CloseReason.UserClosing),"disconnected window can close");
        Require(!PanelWindow.KeepOpen(28,false,System.Windows.Forms.CloseReason.WindowsShutDown),"shutdown allowed");
        var gate=new Gate();
        Deny(()=>gate.Enable());gate.Child=15;Deny(()=>gate.Enable());gate.Paired=true;gate.Enable();
        int original=gate.Generation;
        Require(gate.Allows(original,15)&&!gate.Allows(original,16),"wrong child");
        gate.Pause();gate.Enable();Require(!gate.Allows(original,15),"stale request");
        gate.Last=DateTime.UtcNow.AddMinutes(-15);Require(!gate.Allows(gate.Generation,15),"timeout");
        gate.Detach();Require(!gate.Granted&&!gate.Paired,"detach");
        var location=Path.Combine(Environment.CurrentDirectory,"dsh-pro-check-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(location);
        try{
            bool active=true;
            var w=new Workspace(location,()=>active);
            foreach(string bad in new[]{@"..\x",@".\x",@"C:\other",@"\\server\share",@"a:b","NUL.txt","CON","a.","foo/../bar",""})Deny(()=>w.Resolve(bad,true));
            w.Execute(new Map{{"action","mkdir"},{"path","成果"}});
            var write=new Map{{"action","write"},{"path","成果/整理.txt"},{"text","报告 🐳"}};
            w.Execute(write);Deny(()=>w.Execute(write));
            Require(Workspace.ReadData(w.Resolve("成果/整理.txt",false))=="报告 🐳","UTF-8");
            var doc=Path.Combine(location,"样例.docx");
            Fixture(doc,"word/document.xml","<document><p><t>说明</t></p></document>");
            Require(Workspace.ReadData(doc).Contains("说明"),"Word");
            var xls=Path.Combine(location,"样例.xlsx");
            Fixture(xls,"xl/worksheets/sheet1.xml","<sheet><row><c r='A1'><v>82</v></c></row></sheet>");
            Require(Workspace.ReadData(xls).Contains("A1=82"),"Excel");
            var ppt=Path.Combine(location,"样例.pptx");
            Fixture(ppt,"ppt/slides/slide1.xml","<slide><p><t>季度</t></p></slide>");
            Require(Workspace.ReadData(ppt).Contains("季度"),"PowerPoint");
            Require(Workspace.Rows("品类\t数量\n书\t12")[1][1]=="12","TSV");
            Require(Workspace.Slides("标题一\n内容\n---\n标题二").Length==2,"slides");
            Deny(()=>w.Execute(new Map{{"action","write"},{"path","a.cmd"}}));
            Deny(()=>w.Execute(new Map{{"action","delete"},{"path","样例.docx"}}));
            active=false;Deny(()=>w.Execute(new Map{{"action","list"}}));
            Pro.Report(new{passed=count,liveOffice=false,connected=false});
        } finally {
            // Remove only the synthetic files this test created, never recursively.
            foreach(string name in new[]{@"成果\整理.txt","样例.docx","样例.xlsx","样例.pptx"}) {
                string file=Path.Combine(location,name);
                if(File.Exists(file))File.Delete(file);
            }
            var sub=Path.Combine(location,"成果");if(Directory.Exists(sub))Directory.Delete(sub);
            Directory.Delete(location);
        }
    }
}
