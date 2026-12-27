// Stands in for ssh.exe: same command line, a simulated Force, no network beyond 127.0.0.1.
using System;using System.IO;using System.Linq;using System.Net;using System.Net.Sockets;using System.Text;using System.Text.RegularExpressions;
static class FakeSsh{
 const string Key="ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIAABAgMEBQYHCAkKCwwNDg8QERITFBUWFxgZGhscHR4f";
 static int Main(string[] a){
  string here=AppDomain.CurrentDomain.BaseDirectory,mode=File.ReadAllText(Path.Combine(here,"mode.txt")).Trim();File.AppendAllText(Path.Combine(here,"calls.txt"),string.Join("|",a)+"\n");
  string cfg=File.ReadAllText(a[Array.IndexOf(a,"-F")+1]),known=Regex.Match(cfg,"UserKnownHostsFile \"(.*)\"").Groups[1].Value;
  if(!cfg.Contains("User root")||!cfg.Contains("BatchMode yes")||!cfg.Contains("HostKeyAlias trusted-device"))return 90;
  if(mode=="offline"){Console.Error.WriteLine("ssh: connect to host 192.0.2.70 port 22: Connection timed out");return 255;}
  bool trusted=File.Exists(known)&&File.ReadAllText(known).Contains(Key);
  if(!trusted){if(cfg.Contains("StrictHostKeyChecking accept-new"))File.AppendAllText(known,"trusted-device "+Key+"\n");else{Console.Error.WriteLine("No ED25519 host key is known for trusted-device and you have requested strict checking.\nHost key verification failed.");return 255;}}
  if(a.Contains("-N")){
   if(!a.Contains("ExitOnForwardFailure=yes"))return 91;
   var l=new TcpListener(IPAddress.Loopback,int.Parse(a[Array.IndexOf(a,"-L")+1].Split(':')[1]));
   try{l.Start();}catch(SocketException){Console.Error.WriteLine("bind [127.0.0.1]:16732: Address already in use\nCould not request local forwarding.");return 255;}
   for(;;)using(var c=l.AcceptTcpClient())using(var s=c.GetStream()){
    var b=new byte[4096];int n=s.Read(b,0,b.Length);string q=Encoding.ASCII.GetString(b,0,n);File.AppendAllText(Path.Combine(here,"http.txt"),q.Split('\r')[0]+"\n");
    string body=q.StartsWith("GET /info")?"{\"t\":\"hello\",\"product\":\"piremote\",\"protocol\":1,\"ready\":true}":q.StartsWith("GET /state")?"{\"t\":\"transport\",\"playing\":false,\"recording\":false,\"source\":\"\"}":"{\"ok\":true}";
    var o=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: "+body.Length+"\r\nConnection: close\r\n\r\n"+body);s.Write(o,0,o.Length);}
  }
  string cmd=a[a.Length-1];
  if(cmd.StartsWith("wget")){if(mode!="ready")return 1;Console.Write("{\"t\":\"hello\",\"product\":\"piremote\",\"protocol\":1,\"ready\":true}");return 0;}
  if(cmd.StartsWith("test -f"))return mode=="missing"?1:0;
  return cmd=="true"?0:92;
 }
}
