using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;

// The shortcut is optional, single-use and specific to one host window.
// It confers no folder permission and cannot authorize a tool.
sealed class Launch : IDisposable {
    readonly string token=Guid.NewGuid().ToString("N");
    NamedPipeServerStream server;
    internal int BottomInset=48;
    readonly Timer timeout=new Timer{Interval=90000};
    internal static string Preference {
        get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DSH-Desk","auto-panel.enabled");}
    }
    static string Shortcut(string key) {
        string folder=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        if(!Path.IsPathRooted(folder)||!Directory.Exists(folder))throw new IOException("启动目录不可用。");
        return Path.Combine(folder,"DSH Desk "+key+".lnk");
    }
    static dynamic Link(string path){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
        return shell.CreateShortcut(path);
    }
    static void Remove(string key){
        try{
            string path=Shortcut(key);
            if(!File.Exists(path))return;
            dynamic link=Link(path);
            if((string)link.Arguments=="--join "+key&&string.Equals((string)link.TargetPath,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))
                File.Delete(path);
        }catch(Exception){}
    }
    internal static PipeSecurity Access(){
        var acl=new PipeSecurity();
        acl.SetAccessRuleProtection(true,false);
        acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
        acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
        return acl;
    }
    static string Name(string key){return "DSH.Desk.Join."+key;}
    internal void Start(Func<int,bool> accept,Action<bool> finished){
        server=new NamedPipeServerStream(Name(token),PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,Access());
        string path=Shortcut(token);
        if(File.Exists(path))throw new IOException("快捷方式已存在。");
        dynamic link=Link(path);
        link.TargetPath=Application.ExecutablePath;
        link.Arguments="--join "+token;
        link.Description="DSH 桌面 · 临时打开已验证的本机子桌面工作面板";
        link.Save();
        timeout.Tick+=delegate{Dispose();finished(false);};
        timeout.Start();
        Listen(accept,finished);
    }
    async void Listen(Func<int,bool> accept,Action<bool> finished){
        var current=server;
        try {
            await current.WaitForConnectionAsync();
            int child=Pro.Peer(current,true);
            for(int i=0;i<100&&server==current&&!accept(child);i++)await Task.Delay(100);
            if(current!=server||!accept(child)||child!=Pro.Child())throw new IOException();
            current.WriteByte(1);
            var ack=new byte[1];
            if(await current.ReadAsync(ack,0,1)!=1||ack[0]<1||ack[0]>181||server!=current)throw new IOException();
            BottomInset=ack[0]-1;
            timeout.Stop();Remove(token);finished(true);
            // EOF also closes the pointer renderer when the parent goes away.
            await current.ReadAsync(ack,0,1);
        } catch(Exception){}
        if(current==server){Dispose();finished(false);}
    }
    public void Dispose(){
        if(server==null)return;
        timeout.Stop();timeout.Dispose();
        var old=server;server=null;
        if(old!=null){old.Dispose();Remove(token);}
    }
    internal static void Join(string key){
        Guid valid;
        if(!Guid.TryParseExact(key,"N",out valid)||key!=valid.ToString("N"))return;
        using(var c=new NamedPipeClientStream(".",Name(key),PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification)){
            try {
                c.Connect(2500);
                Pro.Peer(c,false);
                var buf=new byte[1];
                var accepted=c.ReadAsync(buf,0,1);
                if(!accepted.Wait(12500)||accepted.Result!=1||buf[0]!=1)return;
                using(var worker=new Worker()){
                    worker.Shown+=async delegate {
                        try{
                            // The reply only carries the bottom inset in 900px desktop units.
                            var monitor=Screen.PrimaryScreen;
                            int inset=(int)Math.Round((monitor.Bounds.Bottom-monitor.WorkingArea.Bottom)*900.0/monitor.Bounds.Height);
                            c.WriteByte((byte)(1+Math.Max(0,Math.Min(180,inset))));
                            worker.Track();
                            await c.ReadAsync(buf,0,1);
                        }catch(Exception){}
                        if(!worker.IsDisposed)worker.Close();
                    };
                    Application.Run(worker);
                }
            } catch(TimeoutException){Remove(key);}
        }
    }
}
