using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;

static class Resume {
    [DllImport("wtsapi32.dll",CharSet=CharSet.Unicode)]
    static extern bool WTSQuerySessionInformation(IntPtr server,int id,int kind,out IntPtr buffer,out int size);
    [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr buffer);
    static string FileName {get{return Path.Combine(Path.GetDirectoryName(Launch.Preference),"last-desktop.txt");}}
    // WTSINFOW on x64. Tie the session numbers to both actual Windows logons;
    // session numbers alone can be reused after sign-out.
    static long Stamp(int id,bool disconnected){
        IntPtr data;int n;
        if(!WTSQuerySessionInformation(IntPtr.Zero,id,5,out data,out n))return 0;
        try{
            if(!string.Equals(Marshal.PtrToStringUni(data),Environment.UserName,StringComparison.OrdinalIgnoreCase))return 0;
        } finally{WTSFreeMemory(data);}
        if(!WTSQuerySessionInformation(IntPtr.Zero,id,24,out data,out n))return 0;
        try{
            if(n!=216||Marshal.ReadInt32(data,4)!=id||Marshal.ReadInt32(data)!=(disconnected?4:0))return 0;
            return Marshal.ReadInt64(data,n-16);
        }finally{WTSFreeMemory(data);}
    }
    internal static string Key(int parent,long start,int child,long login){
        if(parent<=0||child<=0||child==parent||start<=0||login<=0)return null;
        return parent+" "+start+" "+child+" "+login;
    }
    static string Identity(int id,bool disconnected){
        if(id<=0||id!=Pro.Child())return null;
        return Key(Pro.Session,Stamp(Pro.Session,false),id,Stamp(id,disconnected));
    }
    internal static bool Known(int id,bool disconnected){
        try{
            var key=Identity(id,disconnected);
            return key!=null&&File.ReadAllText(FileName,Pro.Utf8).Trim()==key;
        }catch(Exception){return false;}
    }
    internal static void Save(int id){
        try{
            var key=Identity(id,false);
            if(key==null)return;
            Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            File.WriteAllText(FileName,key,Pro.Utf8);
        }catch(Exception){}
    }
    // A viewer opened before DSH's next user turn waits for the ordinary
    // plugin bridge. Only another instance of this binary in the parent
    // session is allowed to attach. No tool permissions are inherited.
    static string Pipe {get{return "DSH.Desk.Restore."+Pro.Session;}}
    internal static NamedPipeServerStream Waiter(){
        return new NamedPipeServerStream(Pipe,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,Launch.Access());
    }
    internal static bool Forward(){
        using(var link=new NamedPipeClientStream(".",Pipe,PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification)){
            try{link.Connect(350);}catch(TimeoutException){return false;}catch(IOException){return false;}
            Pro.Peer(link,false,true);
            var forward=Task.Run(()=>Console.OpenStandardInput().CopyToAsync(link));
            var back=Task.Run(()=>link.CopyToAsync(Console.OpenStandardOutput()));
            Task.WaitAny(forward,back);
            return true;
        }
    }
}
