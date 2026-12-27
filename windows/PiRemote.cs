using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8",FrameworkDisplayName=".NET Framework 4.8")]
[assembly:System.Reflection.AssemblyTitle("πRemote")]
[assembly:System.Reflection.AssemblyProduct("πRemote")]
[assembly:System.Reflection.AssemblyVersion("0.2.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("0.2.0.0")]

sealed class PiRemote : PlateForm {
    readonly Label state=new Label(),hint=new Label();
    readonly List<PiButton> buttons=new List<PiButton>();
    readonly PiButton[] tracks=new PiButton[8];
    readonly ToolTip tips=new ToolTip();
    readonly CancellationTokenSource closing=new CancellationTokenSource();
    readonly SemaphoreSlim sendLock=new SemaphoreSlim(1,1);
    readonly JavaScriptSerializer json=new JavaScriptSerializer(){MaxJsonLength=16*1024*1024};
    readonly TextBox hostBox=new TextBox();
    PiButton connectButton,findButton,pinButton,bankOne,bankTwo;
    bool finding;
    CancellationTokenSource session;
    Task sessionTask;
    bool activationOffered,allowActivation=true,activating,autoTrust;
    string fixtureEndpoint;
    PiButton shiftButton,editButton,pluginButton,previousButton,nextButton,playButton,recordButton;
    bool ready,busy,shift,edit,preview,wanted,disconnecting,allowClose;
    int slot=-1,bank;
    public PiRemote(bool previewMode) {
        SuspendLayout();preview=previewMode;Text="πRemote";Width96=304;ClientSize=new Size(304,476);
        Plates=new[]{new Rectangle(8,8,288,50),new Rectangle(8,64,288,134),new Rectangle(8,204,288,176),new Rectangle(8,386,288,50)};Screen96=new Rectangle(15,17,112,31);
        FormBorderStyle=FormBorderStyle.FixedToolWindow;ShowInTaskbar=true;MaximizeBox=false;StartPosition=FormStartPosition.Manual;
        string iconPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"piRemote.ico");if(File.Exists(iconPath))Icon=new Icon(iconPath);
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;Font=Theme.Text(9f);
        state.Text="Disconnected";
        pinButton=new PiButton(){Text="PIN",Role=Theme.Role.Green,Bounds=new Rectangle(249,444,40,26),Font=Theme.Bold(8f)};pinButton.Click+=delegate{TopMost=!TopMost;pinButton.Lit=TopMost;pinButton.Invalidate();};Controls.Add(pinButton);tips.SetToolTip(pinButton,"Keep πRemote above the other windows");
        hostBox.Font=Theme.Text(10f);hostBox.SetBounds(22,23,98,20);hostBox.BackColor=Theme.ScreenFill;hostBox.ForeColor=Theme.Ink;hostBox.BorderStyle=BorderStyle.None;tips.SetToolTip(hostBox,"Force IP address · saved when connecting");
        hostBox.Text=preview?"":Connection.LoadAddress(AppDomain.CurrentDomain.BaseDirectory);Controls.Add(hostBox);
        connectButton=new PiButton(){Text="CONNECT",Role=Theme.Role.Green,Bounds=new Rectangle(189,15,100,36)};connectButton.Click+=async delegate{if(wanted)await Disconnect();else await BeginConnect();};Controls.Add(connectButton);
        findButton=new PiButton(){Text="FIND",Role=Theme.Role.Grey,Bounds=new Rectangle(133,15,50,36)};findButton.Click+=async delegate{await FindDevice();};Controls.Add(findButton);tips.SetToolTip(findButton,"Find MPC/Force devices on this PC’s local network. Does not connect or restart MPC.");
        string[] transport={"PLAY","STOP","REC","CONTINUE"},signs={"play","stop","rec",""};string[] commands={"play","stop","record","continue"};
        for(int i=0;i<4;i++){string cmd=commands[i];PiButton b=Add(transport[i],15+i*70,71,64,async delegate{await Transport(cmd);});b.Glyph=signs[i];b.Role=Theme.Role.Grey;if(i==0){playButton=b;b.Role=Theme.Role.Green;}if(i==2){recordButton=b;b.Role=Theme.Role.Red;}if(i==3)b.Font=Theme.Bold(8f);}
        tips.SetToolTip(playButton,"Green follows PLAY/STOP button events. This is not audio-engine telemetry.");
        tips.SetToolTip(recordButton,"Red follows the Force REC button (record arm). Press PLAY to start if stopped.");
        string[] views={"MATRIX","MIXER","CLIP","STEP SEQ","MENU","NAVIGATE"};int[] notes={3,11,9,117,2,0};
        for(int i=0;i<6;i++){int note=notes[i];Add(views[i],15+(i%4)*70,i<4?113:155,64,async delegate{await Press(note,false);});}
        shiftButton=Add("SHIFT",155,155,64,delegate{shift=!shift;RefreshButtons();});shiftButton.Role=Theme.Role.Green;
        editButton=Add("EDIT",225,155,64,delegate{edit=!edit;RefreshButtons();});editButton.Role=Theme.Role.Green;
        pluginButton=Add("EDIT PLUGIN",85,337,134,async delegate{if(slot>=0)await Choose(slot,true);});
        tips.SetToolTip(shiftButton,"SHIFT applies to the next press, then releases.");tips.SetToolTip(editButton,"EDIT + a track opens its editor.");
        bankOne=Add("TRACKS 01 – 08",15,211,134,async delegate{await SwitchBank(0);});bankTwo=Add("TRACKS 09 – 16",155,211,134,async delegate{await SwitchBank(1);});
        tips.SetToolTip(bankOne,"Opens Matrix and shifts the bank of eight tracks. Verify the visible bank after navigating on the Force.");tips.SetToolTip(bankTwo,tips.GetToolTip(bankOne));
        for(int i=0;i<8;i++){int n=i;tracks[i]=Add((i+1).ToString("00"),15+(i%4)*70,253+(i/4)*42,64,async delegate{await Choose(n,false);});}
        previousButton=Add("TRACK",15,337,64,async delegate{if(slot>0)await Choose(slot-1,false);else if(slot==0&&bank==1){await SwitchBank(0);if(bank==0)await Choose(7,false);}});
        nextButton=Add("TRACK",225,337,64,async delegate{if(slot>=0&&slot<7)await Choose(slot+1,false);else if(slot==7&&bank==0){await SwitchBank(1);if(bank==1)await Choose(0,false);}});
        previousButton.Glyph="left";previousButton.AccessibleName="Previous track";nextButton.Glyph="right";nextButton.AccessibleName="Next track";
        string[] arrows={"up","down","left","right"};for(int i=0;i<4;i++){int note=112+i;PiButton b=Add("",15+i*70,393,64,async delegate{await Press(note,false);});b.Glyph=arrows[i];b.AccessibleName="Cursor "+arrows[i];}
        hint.SetBounds(12,440,232,34);hint.UseCompatibleTextRendering=true;hint.TextAlign=ContentAlignment.MiddleLeft;hint.Font=Theme.Text(8.5f);hint.ForeColor=Theme.Ink;hint.BackColor=Theme.Back;hint.Text="Enter the Force IP, then Connect.";Controls.Add(hint);
        tips.SetToolTip(previousButton,"Follows the last track selected here. After selecting on the Force, select its number here again.");tips.SetToolTip(nextButton,tips.GetToolTip(previousButton));
        RefreshButtons();
        ResumeLayout(false);
        Shown+=delegate{Rectangle work=Screen.FromControl(this).WorkingArea;Location=new Point(work.Left+8,work.Top+8);};
        FormClosing+=async delegate(object sender,FormClosingEventArgs e){if(preview||allowClose)return;e.Cancel=true;if(disconnecting||activating)return;await Disconnect();allowClose=true;Close();};
        FormClosed+=delegate{closing.Cancel();tips.Dispose();};
    }
    PiButton Add(string text,int x,int y,int width,EventHandler handler) {
        PiButton b=new PiButton(){Text=text};b.SetBounds(x,y,width,36);b.Click+=handler;buttons.Add(b);Controls.Add(b);return b;
    }
    void RefreshButtons() {
        if(IsDisposed)return;
        hostBox.Enabled=!wanted&&!disconnecting&&!finding;findButton.Enabled=!wanted&&!disconnecting&&!finding;findButton.Text=finding?"…":"FIND";connectButton.Enabled=!disconnecting&&!activating&&!finding;connectButton.Text=wanted?(ready?"DISCONNECT":"CANCEL"):"CONNECT";
        connectButton.Lit=ready;connectButton.Invalidate();
        foreach(PiButton b in buttons)b.Enabled=ready&&!busy;
        previousButton.Enabled=ready&&!busy&&slot>=0&&(slot>0||bank>0);nextButton.Enabled=ready&&!busy&&slot>=0&&(slot<7||bank<1);pluginButton.Enabled=ready&&!busy&&slot>=0;
        shiftButton.Lit=shift;editButton.Lit=edit;
        bankOne.Lit=bank==0;bankTwo.Lit=bank==1;
        for(int i=0;i<8;i++){tracks[i].Lit=i==slot;tracks[i].Text=(bank*8+i+1).ToString("00");}
        foreach(PiButton b in buttons)b.Invalidate();findButton.Invalidate();
    }
    public static string Surface(IEnumerable<int> notes,int velocity) {
        List<int> bytes=new List<int>();foreach(int n in notes){bytes.Add(144);bytes.Add(n);bytes.Add(velocity);}
        return "{\"t\":\"surface\",\"bytes\":["+string.Join(",",bytes)+"]}";
    }
    async Task Send(string data) {
        CancellationToken token=session==null?closing.Token:session.Token;
        await sendLock.WaitAsync(token);
        try {if(!ready)throw new IOException("Connection interrupted");string reply=await Request("/command",data,token);var result=json.DeserializeObject(reply) as Dictionary<string,object>;if(result==null||!result.ContainsKey("ok")||!Convert.ToBoolean(result["ok"]))throw new IOException("Command rejected");}
        finally{sendLock.Release();}
    }
    async Task<string> Request(string path,string body,CancellationToken token){
        HttpWebRequest request=(HttpWebRequest)WebRequest.Create((fixtureEndpoint??"http://127.0.0.1:"+Connection.Port)+path);
        request.Proxy=null;request.KeepAlive=false;request.ServicePoint.Expect100Continue=false;request.Timeout=3000;request.ReadWriteTimeout=3000;
        using(token.Register(delegate{request.Abort();})){
            try{
                if(body!=null){request.Method="POST";request.ContentType="application/json";byte[] b=Encoding.UTF8.GetBytes(body);request.ContentLength=b.Length;using(Stream output=await request.GetRequestStreamAsync()){await output.WriteAsync(b,0,b.Length,token);}}
                using(WebResponse response=await request.GetResponseAsync())using(StreamReader input=new StreamReader(response.GetResponseStream()))return await input.ReadToEndAsync();
            }catch(WebException){token.ThrowIfCancellationRequested();throw;}
        }
    }
    async Task Transport(string cmd) {
        try{await Send("{\"t\":\"transport\",\"cmd\":\""+cmd+"\"}");TransportColor(cmd);hint.Text="Command sent: "+cmd.ToUpperInvariant();}
        catch(Exception e){if(!IsDisposed)hint.Text=e.Message;}
    }
    void TransportColor(string cmd){if(cmd=="play"||cmd=="continue")playButton.Lit=true;if(cmd=="record")recordButton.Lit=!recordButton.Lit;if(cmd=="stop"){playButton.Lit=false;recordButton.Lit=false;}playButton.Invalidate();recordButton.Invalidate();}
    async Task<bool> Press(int note,bool forceEdit) {
        if(!ready||busy)return false;busy=true;RefreshButtons();List<int> held=new List<int>();bool success=false;
        try {
            List<int> mods=new List<int>();if(shift)mods.Add(49);if(edit||forceEdit)mods.Add(37);
            if(mods.Count>0){await Send(Surface(mods,127));held.AddRange(mods);await Task.Delay(70,closing.Token);}
            await Send(Surface(new[]{note},127));held.Add(note);await Task.Delay(120,closing.Token);hint.Text="Command sent to Force";success=true;
        }catch(Exception e){if(!IsDisposed)hint.Text=e.Message;}
        {
            held.Reverse();if(held.Count>0&&ready&&!closing.IsCancellationRequested){try{await Send(Surface(held,0));}catch{}}
            shift=edit=false;busy=false;RefreshButtons();
        }
        return success;
    }
    async Task Choose(int n,bool forceEdit) {if(await Press(96+n,forceEdit)){slot=n;hint.Text="Track selected here: "+(bank*8+n+1).ToString("00")+" · check Force bank";RefreshButtons();}}
    async Task SwitchBank(int target) {
        if(target==bank||!ready||busy)return;
        shift=edit=false;
        if(!await Press(3,false))return;
        shift=true;if(!await Press(target>bank?115:114,false))return;
        bank=target;slot=-1;hint.Text="Bank "+(bank==0?"01–08":"09–16")+" requested · check on Force";RefreshButtons();
    }
    static List<string> NetworkCandidates() {
        var addresses=new HashSet<string>();int networks=0;
        foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()) {
            if(nic.OperationalStatus!=OperationalStatus.Up||(nic.NetworkInterfaceType!=NetworkInterfaceType.Ethernet&&nic.NetworkInterfaceType!=NetworkInterfaceType.Wireless80211))continue;
            var props=nic.GetIPProperties();if(!props.GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetwork&&!g.Address.Equals(IPAddress.Any)))continue;
            foreach(var u in props.UnicastAddresses) {
                if(u.Address.AddressFamily!=AddressFamily.InterNetwork||IPAddress.IsLoopback(u.Address))continue;
                byte[] ip=u.Address.GetAddressBytes(),mask=u.IPv4Mask.GetAddressBytes();if(ip[0]==169&&ip[1]==254)continue;
                if(++networks>4)break;
                for(int i=1;i<255;i++){byte[] candidate={ip[0],ip[1],ip[2],(byte)i};bool same=true;for(int k=0;k<4;k++)if((candidate[k]&mask[k])!=(ip[k]&mask[k]))same=false;if(same&&i!=ip[3])addresses.Add(new IPAddress(candidate).ToString());}
            }
        }
        return addresses.ToList();
    }
    static List<string> OpenSshHosts(List<string> hosts,CancellationToken token) {
        var found=new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(hosts,new ParallelOptions(){MaxDegreeOfParallelism=48,CancellationToken=token},host=>{
            try{using(var client=new TcpClient()){var task=client.ConnectAsync(host,22);if(task.Wait(400)&&client.Connected)found.Add(host);}}catch(AggregateException){}catch(SocketException){}
        });return found.OrderBy(x=>x).Take(128).ToList();
    }
    async Task FindDevice() {
        if(wanted||finding||disconnecting)return;finding=true;hint.Text="Searching the local network…";RefreshButtons();
        try {
            var hosts=NetworkCandidates();if(hosts.Count==0)throw new IOException("No active local IPv4 network found.");
            var candidates=await Task.Run(()=>OpenSshHosts(hosts,closing.Token));closing.Token.ThrowIfCancellationRequested();
            if(candidates.Count==0){hint.Text="No SSH device found · check Wi-Fi/Ethernet.";return;}
            var found=await Task.Run(()=>Connection.Discover(candidates,closing.Token));closing.Token.ThrowIfCancellationRequested();
            var list=found.Where(d=>d.Trusted).ToList();string selected=null;bool known=list.Count>0;if(!known)list=found;
            if(list.Count==0){hint.Text="No MPC found · check SSH on the Force.";return;}
            if(list.Count==1)selected=list[0].Host;
            else using(var picker=new PlateForm(){Text="πRemote · Select device",Width96=320}) {
                int rows=Math.Min(list.Count,8);picker.SuspendLayout();picker.ClientSize=new Size(320,24+rows*42);picker.Plates=new[]{new Rectangle(8,8,304,8+rows*42)};picker.FormBorderStyle=FormBorderStyle.FixedToolWindow;picker.StartPosition=FormStartPosition.CenterParent;picker.AutoScaleDimensions=new SizeF(96,96);picker.AutoScaleMode=AutoScaleMode.Dpi;
                for(int i=0;i<rows;i++){string ip=list[i].Host;var use=new PiButton(){Text=list[i].Name+" · "+ip,Bounds=new Rectangle(15,15+i*42,290,36)};use.Click+=delegate{selected=ip;picker.DialogResult=DialogResult.OK;};picker.Controls.Add(use);}
                picker.ResumeLayout(false);picker.ShowDialog(this);
            }
            if(selected!=null){hostBox.Text=selected;hint.Text=known?"Device found · press CONNECT.":"New device · press CONNECT to check its key.";}
        }catch(OperationCanceledException){}catch(Exception e){if(!IsDisposed)hint.Text=e.Message;}
        finally{finding=false;if(!IsDisposed)RefreshButtons();}
    }
    async Task BeginConnect() {
        if(wanted||disconnecting||finding)return;
        string host=hostBox.Text.Trim();System.Net.IPAddress ip;
        if(!System.Net.IPAddress.TryParse(host,out ip)||ip.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork){hint.Text="Invalid IPv4 address.";return;}
        try{if(fixtureEndpoint==null)Connection.SaveAddress(host);}catch(Exception e){hint.Text=e.Message;return;}
        wanted=true;activationOffered=false;session=CancellationTokenSource.CreateLinkedTokenSource(closing.Token);RefreshButtons();sessionTask=ConnectLoop(host,session.Token);await Task.Yield();
    }
    async Task Disconnect() {
        if(disconnecting||activating)return;disconnecting=true;wanted=false;RefreshButtons();state.Text="Disconnecting…";
        if(ready){try{await Send("{\"t\":\"release\"}");}catch{}}ready=false;
        if(session!=null)session.Cancel();
        if(sessionTask!=null){try{await sessionTask;}catch{}}
        try{if(fixtureEndpoint==null)await Task.Run(()=>Connection.Stop());}catch(Exception e){tips.SetToolTip(connectButton,e.Message);}
        if(session!=null){session.Dispose();session=null;}sessionTask=null;busy=shift=edit=false;playButton.Lit=recordButton.Lit=false;slot=-1;disconnecting=false;state.Text="● Disconnected";hint.Text="IP saved · disconnected.";RefreshButtons();
    }
    async Task ConnectLoop(string host,CancellationToken token) {
        state.Text="Connecting to Force…";
        while(!token.IsCancellationRequested) {
            Exception failure=null;
            try {
                if(fixtureEndpoint==null)await Task.Run(()=>Connection.Connect(host));token.ThrowIfCancellationRequested();
                Receive(await Request("/info",null,token));
                while(!token.IsCancellationRequested) {
                    Receive(await Request("/state",null,token));await Task.Delay(750,token);
                }
            }catch(OperationCanceledException){break;}catch(Exception e){failure=e;if(!IsDisposed){state.Text="Connection lost";hint.Text=e.Message.Contains("PIREMOTE_NOT_INSTALLED")?"Install the Force addin ZIP first.":failure is TrustNeeded?"New device":e.Message+" Retrying…";tips.SetToolTip(connectButton,e.Message);}}
            finally{ready=false;slot=-1;shift=edit=false;RefreshButtons();}
            if(failure is TrustNeeded&&!token.IsCancellationRequested) {
                var keys=new List<string>();Exception keyError=null;hint.Text="Reading the device key…";
                try{keys=await Task.Run(()=>Connection.ReadKeys(host));}catch(Exception e){keyError=e;}
                if(token.IsCancellationRequested)break;
                if(keys.Count>0) {
                    if(autoTrust||PiDialog.Ask(this,"πRemote · New device","Unknown device key at "+host+"\n\n"+string.Join("\n",keys.Select(Connection.Fingerprint))+"\n\nCompare it with the fingerprint of your Force. If it was already trusted here and nothing was reinstalled, answer NO.\n\nTrust this device?","TRUST","NO",290)) {
                        if(token.IsCancellationRequested)break;
                        Connection.Trust(keys);hint.Text="Device trusted · connecting…";continue;
                    }
                    wanted=false;state.Text="Disconnected";hint.Text="Device not trusted.";RefreshButtons();return;
                }
                if(keyError!=null)tips.SetToolTip(connectButton,keyError.Message);
            }
            if(failure!=null&&failure.Message.Contains("ACTIVATION_REQUIRED")&&allowActivation&&!activationOffered&&!token.IsCancellationRequested){
                activationOffered=true;
                if(PiDialog.Ask(this,"πRemote · Activate Force addin","πRemote is installed on the Force but is not active.\n\nActivate it and restart MPC now?\nSave your project first: unsaved changes will be lost.","ACTIVATE","NO",190)&&!token.IsCancellationRequested){
                    activating=true;RefreshButtons();hint.Text="Activating addin · restarting MPC…";Exception error=null;
                    try{await Task.Run(()=>Connection.Activate(host,true));}catch(Exception e){error=e;}
                    activating=false;RefreshButtons();
                    if(error==null)continue;hint.Text="Activation failed · hover CONNECT for details";tips.SetToolTip(connectButton,error.Message);
                }
            }
            try{await Task.Delay(4000,token);}catch(OperationCanceledException){break;}
        }
    }
    void Receive(string raw) {
        Dictionary<string,object> m=json.DeserializeObject(raw) as Dictionary<string,object>;if(m==null||!m.ContainsKey("t"))return;
        string type=Convert.ToString(m["t"]);
        if(type=="hello") {
            if(!m.ContainsKey("product")||Convert.ToString(m["product"])!="piremote")throw new IOException("This is not a πRemote addin.");
            if(!m.ContainsKey("protocol")||Convert.ToInt32(m["protocol"])!=1)throw new IOException("Unsupported πRemote protocol.");
            if(!m.ContainsKey("ready")||!Convert.ToBoolean(m["ready"]))throw new IOException("The Force control surface is not ready yet.");
            ready=true;state.Text="● Connected";hint.Text="Select a track · EDIT opens its plugin";RefreshButtons();
        }
        if(type=="error")hint.Text=m.ContainsKey("msg")?Convert.ToString(m["msg"]):"Command rejected";
        if(type=="transport") {
            bool playing=m.ContainsKey("playing")&&Convert.ToBoolean(m["playing"]),recording=m.ContainsKey("recording")&&Convert.ToBoolean(m["recording"]);
            if(m.ContainsKey("source")&&Convert.ToString(m["source"])!=""){playButton.Lit=playing;recordButton.Lit=recording;playButton.Invalidate();recordButton.Invalidate();}
            if(m.ContainsKey("source")&&Convert.ToString(m["source"])!="")state.Text=recording?"● FORCE · recording":playing?"● FORCE · playing":"● FORCE · stopped";
        }
    }
    public void Preview(string path) {hostBox.Text="192.0.2.70";ready=wanted=true;slot=1;shift=true;playButton.Lit=recordButton.Lit=true;state.Text="● Connected";hint.Text="Track selected here: 02 · bank 01–08";RefreshButtons();Show();Application.DoEvents();using(Bitmap image=new Bitmap(Width,Height)){DrawToBitmap(image,new Rectangle(0,0,Width,Height));image.Save(path);}Close();}
    public void CheckLayout() {
        foreach(PiButton b in buttons){if(b.Height!=buttons[0].Height||b.Left<0||b.Top<0||b.Right>ClientSize.Width||b.Bottom>ClientSize.Height)throw new Exception("Invalid layout "+b.Text);}
        if(Surface(new[]{37,96},0)!="{\"t\":\"surface\",\"bytes\":[144,37,0,144,96,0]}")throw new Exception("Invalid protocol");
        if(!Theme.FontsReady)throw new Exception("Titillium fonts missing");
        using(Graphics g=CreateGraphics())foreach(PiButton b in buttons.Concat(new[]{connectButton,findButton,pinButton}))foreach(string text in b==connectButton?new[]{"CONNECT","CANCEL","DISCONNECT"}:new[]{b.Text})if(text!=""&&g.MeasureString(text,b.Font,PointF.Empty,StringFormat.GenericTypographic).Width+(b.Glyph==""?0:12*g.DpiX/96)>b.Width-6*g.DpiX/96)throw new Exception("Text too wide: "+text);
        string line=Connection.Arguments("192.0.2.70","true",6,false),forward=Connection.TunnelArguments("192.0.2.70");
        if(!line.EndsWith(" 192.0.2.70 \"true\"")||!forward.EndsWith("-o ExitOnForwardFailure=yes -L 127.0.0.1:16732:127.0.0.1:6732 192.0.2.70"))throw new Exception("Invalid SSH arguments");
        foreach(string bad in new[]{"-oProxyCommand=x","1.2.3.4 x","1.2.3","host",""}){bool refused=false;try{Connection.CheckHost(bad);}catch(IOException){refused=true;}if(!refused)throw new Exception("Address accepted: "+bad);}
        bool rejected=false;try{Connection.Activate("192.0.2.70",false);}catch(InvalidOperationException){rejected=true;}if(!rejected)throw new Exception("Missing activation confirmation guard");
        TransportColor("play");if(!playButton.Lit)throw new Exception("PLAY indicator");
        TransportColor("record");if(!recordButton.Lit||!playButton.Lit)throw new Exception("REC indicator");
        Receive("{\"t\":\"transport\",\"playing\":false,\"recording\":false,\"source\":\"\"}");if(!recordButton.Lit)throw new Exception("Empty state should not clear indicators");
        Receive("{\"t\":\"transport\",\"playing\":false,\"recording\":false,\"source\":\"mmc\"}");if(recordButton.Lit||playButton.Lit)throw new Exception("Live state override");
        TransportColor("continue");TransportColor("stop");if(recordButton.Lit||playButton.Lit)throw new Exception("STOP indicator");
    }
    public void ConnectionTest(string path,string endpoint) {
        allowActivation=false; // endpoint: a local HTTP address, or a simulated ssh.exe
        if(endpoint!=null&&!endpoint.StartsWith("http")){Connection.Exe=endpoint;Connection.Data=Path.Combine(Path.GetDirectoryName(path),"data π test");Connection.Port=16733;autoTrust=true;hostBox.Text="192.0.2.70";}
        else if(endpoint!=null){Uri uri=new Uri(endpoint);if(uri.Scheme!="http"||!uri.IsLoopback)throw new Exception("Test endpoint must be local HTTP");fixtureEndpoint=endpoint.TrimEnd('/');hostBox.Text="127.0.0.1";}
        Shown+=async delegate{
            await BeginConnect();for(int i=0;i<200&&!ready;i++)await Task.Delay(100);
            bool connected=ready;await Disconnect();bool disconnected=!ready&&!wanted&&session==null;
            await BeginConnect();for(int i=0;i<200&&!ready;i++)await Task.Delay(100);
            bool reconnected=ready;await Disconnect();
            File.WriteAllText(path,"{\"connected\":"+(connected?"true":"false")+",\"disconnected\":"+(disconnected?"true":"false")+",\"reconnected\":"+(reconnected?"true":"false")+",\"transport_or_navigation_commands_sent\":0}");allowClose=true;Close();
        };
    }
}
static class Program {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string title);
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int n);
    [STAThread]static int Main(string[] args) {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length>0&&args[0]=="--selftest"){using(PiRemote f=new PiRemote(true)){f.CheckLayout();}return 0;}
        if(args.Length==2&&args[0]=="--preview"){using(PiRemote f=new PiRemote(true)){f.CheckLayout();f.Preview(args[1]);}return 0;}
        if((args.Length==2||args.Length==3)&&args[0]=="--connection-test"){using(PiRemote f=new PiRemote(false)){f.ConnectionTest(args[1],args.Length==3?args[2]:null);Application.Run(f);}return 0;}
        if(args.Length==3&&args[0]=="--activate"){try{Connection.Activate(args[1],args[2]=="--project-saved");return 0;}catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}}
        bool created;using(Mutex one=new Mutex(true,"Local\\PiRemoteStandalone",out created)){if(!created){IntPtr h=FindWindow(null,"πRemote");if(h!=IntPtr.Zero){ShowWindow(h,9);SetForegroundWindow(h);}return 0;}Application.Run(new PiRemote(false));}return 0;
    }
}
