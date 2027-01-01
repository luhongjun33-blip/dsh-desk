using System;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;
using Map=System.Collections.Generic.Dictionary<string,object>;

sealed class Gate {
    internal int Child=-1,Generation;
    internal bool Paired,Granted;
    internal DateTime Last;
    internal void Pause(){Generation++;Granted=false;}
    internal void Detach(){Pause();Paired=false;}
    internal void Enable(){if(Child<=0||!Paired)throw new Exception("请先在子桌面选择工作目录。");Generation++;Granted=true;Last=DateTime.UtcNow;}
    internal bool Allows(int generation,int actual) {
        return actual>0&&Child==actual&&Paired&&Granted&&generation==Generation&&DateTime.UtcNow-Last<TimeSpan.FromMinutes(10);
    }
}

sealed class PanelWindow:Form {
    readonly Gate gate=new Gate();
    readonly Panel body=new Panel {BackColor=Color.FromArgb(23,38,66)};
    readonly ActivityBoard board=new ActivityBoard();
    readonly Label stage=Caption(),tip=Caption(),progress=Caption();
    readonly Button connect,grant,path,resize,pin,history;
    bool mini=true,folded;
    float scale=1;
    static Label Caption(){return new Label{UseMnemonic=false,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};}
    int Px(int n){return (int)Math.Round(n*scale);}
    void LayoutPanel(){
        if(history==null)return;
        int w=ClientSize.Width,h=ClientSize.Height;
        stage.SetBounds(Px(14),0,Math.Max(0,w-Px(270)),Px(48));
        history.SetBounds(w-Px(249),Px(8),Px(88),Px(32));
        pin.SetBounds(w-Px(155),Px(8),Px(74),Px(32));
        resize.SetBounds(w-Px(75),Px(8),Px(64),Px(32));
        body.SetBounds(0,Px(48),w,Math.Max(1,h-Px(144)));
        if(screen!=null){
            int sw=Math.Min(body.Width,body.Height*8/5),sh=sw*5/8;
            screen.SetBounds((body.Width-sw)/2,(body.Height-sh)/2,sw,sh);
        }
        progress.SetBounds(Px(14),folded?Px(48):h-Px(91),Math.Max(1,w-Px(path.Visible?256:151)),Px(42));
        connect.SetBounds(w-Px(127),folded?Px(51):h-Px(88),Px(115),Px(36));
        grant.Bounds=connect.Bounds;
        path.SetBounds(w-Px(236),h-Px(88),Px(103),Px(36));
        tip.SetBounds(Px(14),h-Px(51),Math.Max(1,w-Px(28)),Px(47));
    }
    void FitMinimum(){MinimumSize=new Size(Px(472),Px(folded?138:415));}
    void Mode(bool small,bool strip=false){
        mini=small;folded=strip&&screen==null;
        body.Visible=tip.Visible=!folded;
        FitMinimum();
        WindowState=FormWindowState.Normal;
        var area=Screen.FromControl(this).WorkingArea;
        int margin=Px(16);
        var target=SizeFromClientSize(small?new Size(Px(512),Px(folded?98:464)):new Size(Px(1088),Px(824)));
        int w=Math.Min(area.Width,target.Width),h=Math.Min(area.Height,target.Height);
        SetBounds(small?Math.Max(area.X,area.Right-w-margin):area.X+(area.Width-w)/2,
            small?Math.Max(area.Y,area.Bottom-h-margin):area.Y+(area.Height-h)/2,w,h);
        TopMost=small;UpdateState();
    }
    void RefreshActivity(){
        var a=board.Current;
        if(board.ActiveCount>0)board.Invalidate();
        if(screen==null&&!folded){
            progress.Text=board.InTurn?"●  DSH 正在处理当前任务":"Windows 子桌面  ·  未连接";
            return;
        }
        if(board.InTurn&&board.ActiveCount==0){progress.Text="●  DSH 正在处理当前任务";return;}
        progress.Text=a==null?"当前对话  ·  工具活动":a.State+"  ·  "+a.Title+"  "+a.Duration;
        if(screen!=null&&a!=null&&a.Detail.Length>0&&a.Detail!=a.Title)
            progress.Text+="  ·  "+a.Detail;
    }
    readonly Timer timer=new Timer{Interval=1000};
    NamedPipeServerStream channel;
    StreamReader input;
    StreamWriter output;
    DesktopView screen;
    bool disposed,busy,connecting,offline;
    DateTime started;
    internal static Button Make(string text,Action click,int width) {
        var b=new Button {Text=text,Width=width,Height=36,Cursor=Cursors.Hand,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(41,91,209),ForeColor=Color.White};
        b.FlatAppearance.BorderSize=0;b.Click+=delegate{click();};return b;
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    Button Light(string text,Action click){
        var b=Make(text,click,80);b.BackColor=Color.FromArgb(238,243,253);b.ForeColor=Color.FromArgb(43,78,143);return b;
    }
    internal PanelWindow(){
        Text="DSH 小桌面";ShowIcon=false;Font=new Font("Microsoft YaHei UI",9.5f);BackColor=Color.White;ForeColor=Color.FromArgb(24,45,78);
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
        using(var g=CreateGraphics())scale=g.DpiX/96f;
        FitMinimum();
        stage.Font=new Font(Font,FontStyle.Bold);
        tip.ForeColor=Color.FromArgb(77,97,129);
        connect=Make("连接本机",Connect,115);connect.Enabled=false;
        grant=Make("交给 AI",Toggle,115);
        path=Light("面板路径",PathHint);
        pin=Light("置顶",()=>{TopMost=!TopMost;UpdateState();});
        resize=Light("放大",()=>Mode(!mini));
        history=Light("操作记录",()=>{
            if(screen==null){Mode(true,!folded);return;}
            if(body.Controls.GetChildIndex(board)==0)screen.BringToFront();else board.BringToFront();
            UpdateState();
        });
        body.Controls.Add(board);
        Controls.AddRange(new Control[]{stage,history,pin,resize,body,tip,progress,connect,path,grant});
        ClientSizeChanged+=delegate{LayoutPanel();};
        DpiChanged+=(sender,args)=>{scale=args.DeviceDpiNew/96f;FitMinimum();LayoutPanel();};
        Mode(true);RefreshActivity();
        timer.Tick+=delegate{
            RefreshActivity();
            if(connecting && DateTime.UtcNow-started>TimeSpan.FromSeconds(65)){Stop("连接超时，未授予 AI 权限。");return;}
            if(gate.Child<=0)return;
            try {
                if(!Live()){Stop("子桌面状态发生变化，已断开。");return;}
                if(gate.Granted&&!gate.Allows(gate.Generation,gate.Child))Pause();
            }catch(Exception e){Stop(e.Message);}
        };
        Shown+=delegate{
            try{
                bool enabled=Pro.Enabled();
                connect.Enabled=enabled && Pro.Child()==-1;
                tip.Text=!enabled?"Windows 子会话开关未启用，本插件不修改系统设置。":connect.Enabled?
                   "连接本机可查看 Windows 子桌面。子桌面共用本机磁盘，操作会写入真实文件。":"已有其他子桌面，拒绝接入。请先在原程序内保存并注销子桌面。";
            }catch(Exception e){connect.Enabled=false;tip.Text=e.Message;}
            UpdateState();timer.Start();Pro.Report(new{ready=true});Listen();
        };
        FormClosing+=(s,e)=>{
            if(gate.Child>0 && e.CloseReason==CloseReason.UserClosing) {
                Pause();
                if(MessageBox.Show(this,"关闭窗口只断开连接，不会注销。建议先在子桌面保存工作并从开始菜单注销，以便下次新建。仍要断开吗？",
                  Pro.Title,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){e.Cancel=true;return;}
            }
            disposed=true;timer.Stop();timer.Dispose();Stop("已断开");
        };
    }
    void PathHint(){
        Pause();
        using(var f=new Form{Text="在子桌面内启动工作面板",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(640,190),Font=Font}){
            var l=new Label{Text="在子桌面的资源管理器地址栏打开以下文件。可用共享磁盘定位，不能在主桌面启动它。\\n\\n在工作面板中选择文件夹后，回来点击「交给 AI」。".Replace("\\n","\r\n"),Dock=DockStyle.Top,Height=105,Padding=new Padding(14)};
            var path=new TextBox{Text=Application.ExecutablePath,Multiline=true,ReadOnly=true,Dock=DockStyle.Bottom,Height=74};
            f.Controls.Add(l);f.Controls.Add(path);f.ShowDialog(this);
        }
    }
    void UpdateState(){
        stage.Text=offline?"DSH 已断开":connecting?"连接 Windows…":gate.Granted?(busy?"●  AI 操作中":"●  AI 已授权"):gate.Paired?"●  手动控制":gate.Child>0?"●  等待配对":"DSH  ·  小桌面";
        stage.ForeColor=gate.Granted?Color.FromArgb(0,120,98):ForeColor;
        resize.Text=mini?"放大":"小窗";
        pin.Text=TopMost?"取消置顶":"置顶";
        history.Text=screen==null?(folded?"展开":"收起"):body.Controls.GetChildIndex(board)==0?"返回桌面":"操作记录";
        connect.Visible=gate.Child<=0;
        grant.Visible=path.Visible=gate.Child>0;
        grant.Enabled=!offline&&gate.Paired;
        grant.Text=gate.Granted?"立即接管":"交给 AI";
        grant.BackColor=gate.Granted?Color.FromArgb(187,59,50):Color.FromArgb(15,109,97);
        LayoutPanel();RefreshActivity();
    }
    bool Live(){return gate.Child>0 && screen!=null && screen.Connected && screen.IsLocal && Pro.Child()==gate.Child && Pro.Session!=gate.Child;}
    void Pause(){gate.Pause();UpdateState();if(gate.Child<=0)return;tip.Text="已接管。不会再派发任务，已经提交的文件操作可能仍会完成。";}
    void Toggle(){
        if(gate.Granted){Pause();return;}
        try{
            if(!Live()||channel==null||!channel.IsConnected||offline)throw new Exception("请重新连接工作面板。");
            gate.Enable();UpdateState();tip.Text="AI 可以读取选定目录并创建文件。需要手动操作时先点击「立即接管」。";
        }catch(Exception e){Pause();tip.Text=e.Message;}
    }
    void Connect(){
        if(connecting||gate.Child>0||offline)return;
        if(mini)Mode(false);
        connect.Enabled=false;connecting=true;started=DateTime.UtcNow;UpdateState();
        try{
            var view=screen=new DesktopView();
            view.Dock=DockStyle.None;body.Controls.Add(view);view.BringToFront();UpdateState();view.CreateControl();view.Configure();
            view.LoginComplete+=delegate{if(!disposed)BeginInvoke((Action)(()=>LoggedIn(view)));};
            view.Lost+=delegate(int reason){if(!disposed)BeginInvoke((Action)(()=>{if(screen==view)Stop("Windows 断开了连接，代码 "+reason+"。请确认系统版本和本机策略支持子会话。");}));};
            tip.Text="仅连接本机子会话。请在 Windows 自己的界面内完成登录。";view.Open();
        }catch(Exception e){Stop(e.GetBaseException().Message);}
    }
    async void LoggedIn(DesktopView view){
        if(screen!=view||!connecting)return;
        try{
            int id=Pro.Child();
            if(id<=0||id==Pro.Session||!view.Connected||!view.IsLocal)throw new Exception("无法验证新建子桌面，已停止。");
            gate.Child=id;connecting=false;UpdateState();
            tip.Text="已登录。点击「面板路径」，按提示在子桌面内打开 DesktopPro.exe。";
            while(screen==view && !disposed&&!offline){
                var acl=new PipeSecurity();
                acl.SetAccessRuleProtection(true,false);
                acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
                acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
                var pipe=channel=new NamedPipeServerStream(Pro.PipeName(id),PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,acl);
                try{
                    await pipe.WaitForConnectionAsync();
                    if(screen!=view||!Live()||Pro.Peer(pipe,true)!=id) throw new Exception("面板所在的桌面无法验证。");
                    input=new StreamReader(pipe,Pro.Utf8);output=new StreamWriter(pipe,Pro.Utf8){AutoFlush=true};
                    if(await input.ReadLineAsync()!="WORKSPACE/1"||!Live()||pipe!=channel)throw new Exception("工作面板未就绪。");
                    gate.Paired=true;UpdateState();tip.Text="已配对，手动控制中。点击「交给 AI」以允许当前 DSH 对话操作选定文件夹。";
                    // Replies and closure are read here, even while the model is idle.
                    while(pipe==channel){
                        var line=await input.ReadLineAsync();
                        if(line==null)break;
                        if(line.StartsWith("STAGE ",StringComparison.Ordinal)){
                            if(pending!=null&&gate.Allows(requestGeneration,id)&&line.Length<=64){
                                board.Step(requestId,line.Substring(6));RefreshActivity();
                            }
                        }else if(line=="CONFIRM"){
                            bool ok=pending!=null && gate.Allows(requestGeneration,id) && Live();
                            await output.WriteLineAsync(ok?"OK":"STOP");
                        } else if(pending!=null)pending.TrySetResult(line);
                    }
                } finally {
                    pipe.Dispose();
                    if(pipe==channel){
                        channel=null;gate.Detach();UpdateState();
                        if(pending!=null)pending.TrySetException(new IOException("工作面板已关闭。"));
                        tip.Text="工作面板已关闭。可以在此子桌面内重新打开。";
                    }
                }
            }
        }catch(Exception e){if(screen==view&&!disposed&&!offline){gate.Detach();UpdateState();tip.Text=e.GetBaseException().Message;}}
    }
    void Stop(string message){
        gate.Detach();gate.Child=-1;connecting=false;
        if(channel!=null){channel.Dispose();channel=null;}
        if(pending!=null)pending.TrySetException(new IOException("会话已中止。"));
        var prev=screen;screen=null;
        if(prev!=null){prev.Release();prev.Dispose();}
        if(!disposed){board.BringToFront();tip.Text=message;connect.Enabled=!offline;UpdateState();}
    }
    TaskCompletionSource<string> pending;
    int requestGeneration;
    string requestId;
    async void ProcessRequest(Map m) {
        var id=m.S("id");
        try{
            string op=m.S("action");
            if(op=="pause")Pause();
            if(op=="follow"){
                bool followed=!offline&&!disposed&&!busy&&!connecting&&screen==null&&gate.Child<=0
                    &&!gate.Paired&&!gate.Granted&&channel==null&&board.ActiveCount==0;
                if(followed){
                    board.ClearConversation();
                    RefreshActivity();
                }
                Pro.Report(new{id,result=new{followed}});return;
            }
            if(op=="activity"){board.Observe(m);RefreshActivity();return;}
            if(op=="mini"||op=="expand")Mode(op=="mini");
            if(op=="show"&&folded)Mode(true);
            if(op=="show"||op=="mini"||op=="expand"){
                if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
                Show();Activate();
            }
            if(op=="pause"||op=="status"||op=="show"||op=="mini"||op=="expand"){
                Pro.Report(new{id,result=new{connected=Live(),paired=gate.Paired,control=gate.Granted?"agent":"user",busy,mini,activeTools=board.ActiveCount}});return;
            }
            if(busy)throw new Exception("请等待当前文件操作完成。");
            int ticket=gate.Generation;
            if(!Live()||!gate.Allows(ticket,gate.Child)||channel==null||!channel.IsConnected)
                throw new Exception("请先在专用 Windows 子桌面打开工作面板、选择文件夹并点击「交给 AI」。");
            busy=true;
            var detail=m.S("path");
            string outcome="失败";
            board.Start(id,Activity.Label(op),detail.Length>0?detail:"Windows 子桌面");
            if(op=="press")screen.BringToFront();
            UpdateState();
            try {
                requestGeneration=ticket;requestId=id;
                pending=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                gate.Last=DateTime.UtcNow;
                tip.Text=op=="press"?"请在子桌面内确认控件操作。":"正在"+Activity.Label(op)+"  "+detail+"。点击「立即接管」可停止后续子桌面任务。";
                await output.WriteLineAsync(Pro.Json.Serialize(m));
                if(await Task.WhenAny(pending.Task,Task.Delay(55000))!=pending.Task){
                    outcome="超时";Pause();channel.Dispose();throw new Exception("任务超时，请在桌面核查已有输出，不要重复提交。");
                }
                string reply=await pending.Task;
                if(!Live()||!gate.Allows(ticket,gate.Child)){outcome="已接管";throw new Exception("已接管，本次结果不再返回。请在子桌面核查文件。");}
                var result=Pro.Json.Deserialize<Map>(reply);
                if(result.S("id")!=id)throw new Exception("响应编号不匹配。");
                Pro.Report(result);
                if(!result.ContainsKey("error"))outcome="已完成";
                tip.Text=result.ContainsKey("error")?result.S("error"):"已完成 · "+Activity.Label(op)+"  "+detail;
            }catch(Exception e){
                if(!disposed)tip.Text=e.GetBaseException().Message;
                throw;
            }finally{
                busy=false;pending=null;
                if(!disposed){
                    board.Step(id,Activity.Label(op));board.Finish(id,outcome);UpdateState();
                }
            }
        }catch(Exception e){Pro.Report(new{id,error=e.GetBaseException().Message});}
    }
    async void Listen(){
        try{
            using(var reader=new StreamReader(Console.OpenStandardInput(),Pro.Utf8)){
                while(!disposed){
                    var line=await Task.Run(()=>reader.ReadLine());
                    if(line==null)break;
                    if(line.Length>400000)break;
                    ProcessRequest(Pro.Json.Deserialize<Map>(line));
                }
            }
        }catch(Exception e){Pro.Report(new{fatal=true,error=e.Message});}
        if(!disposed){
            offline=true;Pause();connect.Enabled=false;
            if(channel!=null)channel.Dispose();
            if(gate.Child<=0)Close();else tip.Text="DSH 已退出，已交还手动控制。请先保存文件，再在子桌面内注销。";
        }
    }
}
