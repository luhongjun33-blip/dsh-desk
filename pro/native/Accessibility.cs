using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Automation;
using System.Windows.Forms;
using Map=System.Collections.Generic.Dictionary<string,object>;

// The user chooses one window inside the new desktop. No coordinates, handles
// or program names supplied by the model are accepted as a target.
sealed class WindowAccess {
    sealed class Item {
        internal AutomationElement Node;
        internal string Label;
        internal int Pid;
        public override string ToString(){return Label;}
    }
    Item chosen;
    readonly Dictionary<string,Item> buttons=new Dictionary<string,Item>();
    static bool Supported(int pid){
        try{
            using(var process=Process.GetProcessById(pid)){
                if(process.SessionId!=Pro.Session)return false;
                string exe=process.MainModule.FileName;
                if(String.Equals(exe,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),StringComparison.OrdinalIgnoreCase))return true;
                foreach(var folder in new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}){
                    string office=Path.Combine(Environment.GetFolderPath(folder),@"Microsoft Office\root\Office16");
                    foreach(string name in new[]{"WINWORD.EXE","EXCEL.EXE","POWERPNT.EXE"})
                        if(string.Equals(exe,Path.Combine(office,name),StringComparison.OrdinalIgnoreCase))return true;
                }
            }
        }catch(Exception){}
        return false;
    }
    internal void Clear(){buttons.Clear();chosen=null;}
    internal string Pick(Form owner){
        Clear();
        using(var dialog=new Form {Text="仅授权此窗口的可访问控件",Font=owner.Font,ClientSize=new Size(570,300),StartPosition=FormStartPosition.CenterParent}){
            var list=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true};
            var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=56,Padding=new Padding(5)};
            var confirm=PanelWindow.Make("授权选中窗口",()=>dialog.DialogResult=DialogResult.OK,155);
            footer.Controls.Add(confirm);footer.Controls.Add(PanelWindow.Make("取消授权",()=>dialog.DialogResult=DialogResult.Cancel,120));
            dialog.Controls.Add(list);dialog.Controls.Add(footer);
            foreach(AutomationElement win in AutomationElement.RootElement.FindAll(TreeScope.Children,Condition.TrueCondition)){
                try{
                    var w=win.Current;
                    if(w.IsOffscreen||w.IsPassword||!w.IsEnabled||w.ControlType!=ControlType.Window||!Supported(w.ProcessId))continue;
                    if(w.ClassName!="CabinetWClass"&&w.ClassName!="OpusApp"&&w.ClassName!="XLMAIN"&&w.ClassName!="PPTFrameClass")continue;
                    list.Items.Add(new Item{Node=win,Label=w.Name,Pid=w.ProcessId});
                }catch(ElementNotAvailableException){}
            }
            if(list.Items.Count==0)return "请先在此子桌面打开资源管理器或 Office 文档。";
            list.SelectedIndex=0;
            if(dialog.ShowDialog(owner)!=DialogResult.OK)return "已取消窗口授权。";
            chosen=(Item)list.SelectedItem;
            return "已授权窗口 · "+chosen.Label;
        }
    }
    void Validate(Item current){
        if(current==null||!ReferenceEquals(current,chosen)||!Supported(current.Pid)||
           current.Node.Current.ProcessId!=current.Pid||current.Node.Current.IsOffscreen||
           current.Node.Current.Name!=current.Label||!current.Node.Current.IsEnabled)
            throw new Exception("请在子桌面工作面板中重新选择并授权一个可见窗口。");
    }
    static bool Accessible(AutomationElement e,int pid){
        var a=e.Current;
        return a.ProcessId==pid&&!a.IsPassword&&a.IsEnabled&&!a.IsOffscreen&&!string.IsNullOrWhiteSpace(a.Name)
            && (a.ControlType==ControlType.TabItem||a.ControlType==ControlType.Button||a.ControlType==ControlType.MenuItem);
    }
    internal object Snapshot(){
        var current=chosen;Validate(current);buttons.Clear();
        var names=new List<object>();
        var walker=TreeWalker.ControlViewWalker;
        var q=new Queue<AutomationElement>();q.Enqueue(current.Node);
        int seen=0;
        while(q.Count>0&&seen<600&&names.Count<80){
            var parent=q.Dequeue();
            for(var e=walker.GetFirstChild(parent);e!=null&&seen<600&&names.Count<80;e=walker.GetNextSibling(e)){
                seen++;
                if(e.Current.ProcessId!=current.Pid||e.Current.IsPassword)continue;
                if(e.Current.ControlType!=ControlType.Document&&e.Current.ControlType!=ControlType.DataGrid)q.Enqueue(e);
                if(!Accessible(e,current.Pid)||e.Current.Name.Length>100)continue;
                string id=Guid.NewGuid().ToString("N").Substring(0,12);
                buttons.Add(id,new Item{Node=e,Label=e.Current.Name,Pid=current.Pid});
                names.Add(new{id,label=e.Current.Name,role=e.Current.ControlType.ProgrammaticName});
            }
        }
        return new{window=current.Label,controls=names};
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr window);
    static bool Beneath(AutomationElement node,AutomationElement ancestor){
        for(int depth=0;node!=null&&depth<48;depth++){
            if(Automation.Compare(node,ancestor))return true;
            node=TreeWalker.RawViewWalker.GetParent(node);
        }
        return false;
    }
    void Check(Item current,Item target){
        Validate(current);
        var e=target.Node;
        if(!Accessible(e,current.Pid)||e.Current.Name!=target.Label||!Beneath(e,current.Node))
            throw new Exception("控件已变化或已离开授权窗口。请重新读取。");
    }
    internal async System.Threading.Tasks.Task<object> Press(string id,bool moveOnly,Form owner,DeskPointer pointer,Func<bool> allowed){
        Item target,current=chosen;Validate(current);
        if(!buttons.TryGetValue(id,out target))throw new Exception("控件列表已失效，请重新读取。");
        buttons.Clear();
        if(!allowed())throw new Exception("已暂停。");
        if(owner.WindowState==FormWindowState.Minimized)owner.WindowState=FormWindowState.Normal;
        owner.Activate();
        var confirmation=MessageBox.Show(owner,(moveOnly?"只移动鼠标到这个控件？":"移动鼠标并操作一次这个控件？")+"\r\n\r\n"+current.Label+"\r\n控件 · "+target.Label,
            "子桌面操作确认",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2);
        if(confirmation!=DialogResult.Yes||!allowed())throw new Exception("操作未获授权。");
        Check(current,target);
        SetForegroundWindow(new IntPtr(current.Node.Current.NativeWindowHandle));
        owner.WindowState=FormWindowState.Minimized;
        await System.Threading.Tasks.Task.Delay(280);
        Check(current,target);
        var e=target.Node;
        System.Windows.Point hit;
        if(!e.TryGetClickablePoint(out hit)||!e.Current.BoundingRectangle.Contains(hit))throw new Exception("请先让目标控件完整可见。");
        var point=new Point(checked((int)Math.Round(hit.X)),checked((int)Math.Round(hit.Y)));
        bool activated=false;
        try{
            await pointer.MoveTo(point,allowed);
            Check(current,target);
            var pos=new System.Windows.Point(point.X,point.Y);
            if(!e.Current.BoundingRectangle.Contains(pos)||!Beneath(AutomationElement.FromPoint(pos),e))
                throw new Exception("目标已移动或被遮挡，未点击。");
            if(moveOnly){DeskPointer.Demand(point,allowed);return new{moved=target.Label};}
            object pattern;
            Action invoke;
            if(e.TryGetCurrentPattern(SelectionItemPattern.Pattern,out pattern))invoke=((SelectionItemPattern)pattern).Select;
            else if(e.TryGetCurrentPattern(InvokePattern.Pattern,out pattern))invoke=((InvokePattern)pattern).Invoke;
            else if(e.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out pattern))invoke=((ExpandCollapsePattern)pattern).Expand;
            else throw new Exception("此控件没有受支持的操作。请手动接管。");
            DeskPointer.Demand(point,allowed);
            invoke();
            activated=true;
            return new{invoked=target.Label};
        }finally{pointer.Finish(activated);}
    }
}
