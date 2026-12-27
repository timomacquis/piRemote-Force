// πRemote: SSH through the OpenSSH client of Windows. No WSL, no Python. C# 5.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

class TrustNeeded:Exception{public readonly string Host;public TrustNeeded(string host):base("Unknown device key at "+host){Host=host;}}

static class Connection {
    public static int Port=16732;   // replaced by the tests
    const string Info="wget -q -T 3 -O - http://127.0.0.1:6732/info",Folder="/data/mpc-addins/piremote";
    // Device key and service backup. The tests replace both values.
    public static string Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PiRemote");
    public static string Exe;
    static readonly object gate=new object();
    static Process tunnel;static string tunnelHost;static IntPtr job;
    static string AddressFile{get{return Path.Combine(Data,"Force-IP.txt");}}
    // The address is kept with the device key: the program folder can be read-only. An address saved by an older version is still read.
    public static string LoadAddress(string folder){foreach(string f in new[]{AddressFile,Path.Combine(folder,"Force-IP.txt")})try{string t=File.ReadAllText(f).Trim();if(t!="")return t;}catch(IOException){}catch(UnauthorizedAccessException){}return "";}
    public static void SaveAddress(string host){Directory.CreateDirectory(Data);File.WriteAllText(AddressFile,host,new UTF8Encoding(false));}
    static string Known{get{return Path.Combine(Data,"known_hosts");}}
    static string Pending{get{return Path.Combine(Data,"pending_hosts");}}

    static string FindSsh() {
        if(Exe!=null)return Exe;
        string w=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        foreach(string p in new[]{Path.Combine(w,@"System32\OpenSSH\ssh.exe"),Path.Combine(w,@"Sysnative\OpenSSH\ssh.exe")})if(File.Exists(p))return p;
        foreach(string dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(';'))try{string p=Path.Combine(dir.Trim(),"ssh.exe");if(File.Exists(p))return p;}catch(ArgumentException){}
        throw new IOException("OpenSSH Client missing · Windows Settings › Optional features › OpenSSH Client.");
    }
    public static string CheckHost(string host) {
        IPAddress ip;if(!Regex.IsMatch(host??"",@"^\d{1,3}(\.\d{1,3}){3}$")||!IPAddress.TryParse(host,out ip)||ip.ToString()!=host)throw new IOException("Invalid IPv4 address.");
        return host;
    }
    // One fixed alias: the Force keeps its identity when its IP address changes.
    public static void Prepare() {
        Directory.CreateDirectory(Data);if(!File.Exists(Known))File.WriteAllText(Known,"");
        foreach(bool probe in new[]{false,true})File.WriteAllText(Config(probe),"Host *\n User root\n BatchMode yes\n HostKeyAlias trusted-device\n UpdateHostKeys no\n LogLevel ERROR\n ServerAliveInterval 15\n ServerAliveCountMax 2\n"+
            " StrictHostKeyChecking "+(probe?"accept-new":"yes")+"\n UserKnownHostsFile \""+(probe?Pending:Known).Replace('\\','/')+"\"\n",new UTF8Encoding(false));
    }
    static string Config(bool probe){return Path.Combine(Data,probe?"ssh_probe_config":"ssh_config");}
    public static string Arguments(string host,string command,int connectTimeout,bool probe) {
        if(command.Contains("\""))throw new InvalidOperationException("Quote in SSH command");
        return "-F \""+Config(probe)+"\" -T -o ConnectTimeout="+connectTimeout+" "+CheckHost(host)+" \""+command+"\"";
    }
    public static string TunnelArguments(string host) {
        return "-F \""+Config(false)+"\" -N -T -o ConnectTimeout=6 -o ExitOnForwardFailure=yes -L 127.0.0.1:"+Port+":127.0.0.1:6732 "+CheckHost(host);
    }
    static ProcessStartInfo Start(string arguments) {
        return new ProcessStartInfo(FindSsh(),arguments){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Data,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
    }
    static Exception Failure(string host,string error) {
        if(Regex.IsMatch(error,"Host key verification failed|IDENTIFICATION HAS CHANGED|No .* host key",RegexOptions.IgnoreCase))return new TrustNeeded(host);
        if(Regex.IsMatch(error,"Permission denied",RegexOptions.IgnoreCase))return new IOException("SSH login refused on "+host+".");
        if(Regex.IsMatch(error,"Address already in use|cannot listen to port|Could not request local forwarding",RegexOptions.IgnoreCase))return Busy();
        if(error.Length==0||Regex.IsMatch(error,"timed out|refused|unreachable|No route|closed by|reset",RegexOptions.IgnoreCase))return new IOException("The Force could not be reached over SSH.");
        return new IOException(error);
    }
    static IOException Busy(){return new IOException("Port "+Port+" is in use · close the other πRemote.");}
    // Runs one remote command. Returns its exit code; an SSH failure throws.
    static int Run(string host,string command,int seconds,out string output,int connectTimeout=6,bool probe=false) {
        using(Process p=Process.Start(Start(Arguments(host,command,connectTimeout,probe)))) {
            p.StandardInput.Close();
            Task<string> o=p.StandardOutput.ReadToEndAsync(),e=p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(seconds*1000)){try{p.Kill();}catch(InvalidOperationException){}throw new IOException("The Force did not answer in "+seconds+" s.");}
            Task.WaitAll(o,e);output=o.Result;
            if(p.ExitCode==255&&!probe)throw Failure(host,e.Result.Trim());
            return p.ExitCode;
        }
    }
    static bool IsAddin(string raw){return Regex.IsMatch(raw??"","\"product\"\\s*:\\s*\"piremote\"");}
    static bool Answers() {
        try {
            var r=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+Port+"/info");r.Proxy=null;r.KeepAlive=false;r.Timeout=r.ReadWriteTimeout=3000;
            using(var a=r.GetResponse())using(var s=new StreamReader(a.GetResponseStream()))return IsAddin(s.ReadToEnd());
        }catch(WebException){return false;}catch(IOException){return false;}
    }
    public static void Connect(string host) {
        lock(gate) {
            CheckHost(host);Prepare();
            if(tunnel!=null&&!tunnel.HasExited&&tunnelHost==host&&Answers())return;
            Stop();string raw;
            if(Run(host,Info,12,out raw)!=0) {
                if(Run(host,"test -f "+Folder+"/install.sh",12,out raw)!=0)throw new IOException("PIREMOTE_NOT_INSTALLED: install the Force ZIP first.");
                throw new IOException("ACTIVATION_REQUIRED: piRemote is installed but inactive.");
            }
            if(!IsAddin(raw))throw new IOException("Unexpected service at the piRemote port.");
            Open(host);
        }
    }
    static void Open(string host) {
        var probe=new TcpListener(IPAddress.Loopback,Port){ExclusiveAddressUse=true};
        try{probe.Start();}catch(SocketException){throw Busy();}finally{probe.Stop();}
        Process p=Process.Start(Start(TunnelArguments(host)));var error=new StringBuilder();
        try {
            Guard(p);p.StandardInput.Close();
            p.ErrorDataReceived+=delegate(object s,DataReceivedEventArgs e){if(e.Data!=null)lock(error)error.AppendLine(e.Data);};p.BeginErrorReadLine();p.BeginOutputReadLine();
            var limit=Stopwatch.StartNew();
            while(limit.ElapsedMilliseconds<12000) {
                if(p.HasExited){p.WaitForExit();lock(error)throw Failure(host,error.ToString().Trim());}
                if(Answers()){tunnel=p;tunnelHost=host;p=null;return;}
                Thread.Sleep(150);
            }
            throw new IOException("Connection timed out.");
        }finally{if(p!=null)End(p);}
    }
    static void End(Process p){try{if(!p.HasExited){p.Kill();p.WaitForExit(3000);}}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}p.Dispose();}
    public static void Stop(){lock(gate){if(tunnel!=null)End(tunnel);tunnel=null;tunnelHost=null;}}

    // Re-registers the installed addin and restarts MPC. Only after the user confirmed the project is saved.
    public static void Activate(string host,bool projectSaved) {
        if(!projectSaved)throw new InvalidOperationException("Activation requires saved-project confirmation");
        lock(gate) {
            CheckHost(host);Prepare();Stop();string raw;
            if(Run(host,"systemctl cat acvs",12,out raw)!=0)throw new IOException("The MPC service could not be read; nothing was changed.");
            File.WriteAllText(Path.Combine(Data,"service-before-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".txt"),raw,new UTF8Encoding(false));
            if(Run(host,"sh "+Folder+"/install.sh -y -n -t "+Folder+" && systemctl restart acvs",45,out raw)!=0)throw new IOException("Activation failed. Use the recovery steps in INSTALL.md.");
            for(int i=0;i<12;i++){Thread.Sleep(1000);if(Run(host,Info,10,out raw)==0&&IsAddin(raw))return;}
            throw new IOException("Activation did not start piRemote. Use the recovery steps in INSTALL.md.");
        }
    }
    // Reads the device key without trusting it.
    public static List<string> ReadKeys(string host) {
        Prepare();File.WriteAllText(Pending,"");string raw;
        try{Run(host,"true",15,out raw,6,true);}catch(IOException){}
        return File.ReadAllLines(Pending).Where(l=>l.Trim().Length>0&&!l.StartsWith("#")).ToList();
    }
    public static string Fingerprint(string line) {
        string[] f=line.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
        using(var h=SHA256.Create())return f[1].Replace("ssh-","").ToUpperInvariant()+"\nSHA256:"+Convert.ToBase64String(h.ComputeHash(Convert.FromBase64String(f[2]))).TrimEnd('=');
    }
    public static void Trust(List<string> lines){Prepare();File.AppendAllText(Known,string.Join("\n",lines)+"\n");}

    public sealed class Found{public string Host,Name;public bool Trusted;}
    // Read-only: a trusted device answers with its name, an unknown one is only listed.
    public static List<Found> Discover(List<string> hosts,CancellationToken token) {
        if(hosts.Count>128)throw new IOException("Too many SSH devices on this network.");
        foreach(string h in hosts)CheckHost(h);Prepare();
        var list=new System.Collections.Concurrent.ConcurrentBag<Found>();
        Parallel.ForEach(hosts,new ParallelOptions(){MaxDegreeOfParallelism=8,CancellationToken=token},host=>{
            string name;
            try{if(Run(host,"test -x /usr/bin/MPC && hostname",8,out name,2)==0){name=name.Trim();list.Add(new Found(){Host=host,Name=name.Length>100?name.Substring(0,100):name,Trusted=true});}}
            catch(TrustNeeded){list.Add(new Found(){Host=host,Name="Unknown device"});}catch(IOException){}
        });
        return list.OrderBy(x=>x.Host).ToList();
    }

    // Windows closes the tunnel with πRemote, even after a crash.
    [StructLayout(LayoutKind.Sequential)]struct Basic{public long ProcessTime,JobTime;public uint Flags;public UIntPtr Min,Max;public uint Active;public UIntPtr Affinity;public uint Priority,Scheduling;}
    [StructLayout(LayoutKind.Sequential)]struct Extended{public Basic Info;public ulong R,W,O,Rb,Wb,Ob;public UIntPtr ProcessMemory,JobMemory,PeakProcess,PeakJob;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateJobObject(IntPtr a,string n);
    [DllImport("kernel32.dll")]static extern bool SetInformationJobObject(IntPtr j,int c,ref Extended i,int l);
    [DllImport("kernel32.dll")]static extern bool AssignProcessToJobObject(IntPtr j,IntPtr p);
    static void Guard(Process p) {
        if(job==IntPtr.Zero){job=CreateJobObject(IntPtr.Zero,null);var i=new Extended();i.Info.Flags=0x2000;SetInformationJobObject(job,9,ref i,Marshal.SizeOf(typeof(Extended)));}
        AssignProcessToJobObject(job,p.Handle);
    }
}
