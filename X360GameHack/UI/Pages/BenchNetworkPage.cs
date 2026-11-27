using System;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using X360GameHack.Core.Net;
using X360GameHack.Core.Services;

namespace X360GameHack.UI.Pages
{
    public sealed class BenchNetworkPage : BenchPage
    {
        public override string Title=>"Network devices";
        public override string Subtitle=>"One saved IP per device, with its console type and optional FTP credentials.";
        public override string PageGlyph=>Glyph.Network;
        private readonly XCombo devices=new XCombo{Width=Theme.S(300)};
        private readonly XCombo type=new XCombo{Width=Theme.S(250)};
        private readonly XTextBox name=new XTextBox("Device nickname");
        private readonly XTextBox host=new XTextBox("IP or hostname");
        private readonly XTextBox port=new XTextBox("FTP port");
        private readonly XTextBox user=new XTextBox("FTP username");
        private readonly XTextBox pass=new XTextBox("FTP password");
        private readonly XTextBox games=new XTextBox("Optional FTP games directory");
        private readonly XTextBox saves=new XTextBox("Optional FTP saves directory");
        private readonly XCheck passive=new XCheck("Passive FTP",true);
        private readonly TextBlock hint=new TextBlock("",Theme.Small,Theme.TextDim);
        private bool loading, busy;
        private FtpProfile editing;
        public BenchNetworkPage()
        {
            var c=AddCard("Saved devices","Choose an existing device or add another. No automatic scanning or console modification.");
            c.Add(devices);
            Buttons(c,Btn("Add device",Glyph.Add,New),Btn("Refresh devices",Glyph.Refresh,()=>Reload(editing)),Btn("Remove device",Glyph.Delete,Remove));
            var e=AddCard("Device connection","IP and console type are required. FTP credentials/port depend on your device's running server.");
            type.Items.AddRange(new object[]{"Xbox 360","PS4","Retroid / Android","Wii U","TrimUI Brick Hammer","Switch","Original Xbox","PS3","Other"});
            type.DropDownStyle=ComboBoxStyle.DropDownList;
            pass.Box.UseSystemPasswordChar=true;
            Field(e,"Name",name);Field(e,"Console type",type);Field(e,"IP / hostname",host);Field(e,"FTP port",port);
            Field(e,"FTP username",user);Field(e,"FTP password",pass);Field(e,"Games path",games);Field(e,"Saves path",saves);e.Add(passive);e.Add(hint);
            Buttons(e,Btn("Save device",Glyph.Save,()=>Save(),BtnKind.Primary),Btn("Test FTP login",Glyph.Link,Test),Btn("Browse files / games",Glyph.FolderOpen,Browse));
            Buttons(e,Btn("Connect Xbox (XBDM)",Glyph.Console,Xbox),Btn("Open device health",Glyph.Info,()=>Go(typeof(BenchHealthPage))));
            Note(e,"FTP is a file transfer, not a universal installer. Some devices require a homebrew FTP server. Only enter credentials on your trusted LAN; plain FTP is not encrypted in transit. Passwords are protected by Windows DPAPI when stored.");
            devices.SelectedIndexChanged+=(s,a)=>{if(!loading&&devices.SelectedItem is FtpProfile p)Load(p);};
            type.SelectedIndexChanged+=(s,a)=>{if(!loading)Defaults();};
            ResultCard("Connection results");
            Reload(null);
        }
        public override void OnActivated(){if(!busy)Reload(editing);}
        private void Reload(FtpProfile keep)
        {
            loading=true;
            try{
                var list=AppSettings.Current.FtpProfiles;
                devices.Items.Clear();
                foreach(var p in list)devices.Items.Add(p);
                int index=keep==null?-1:list.IndexOf(keep);
                if(index<0&&list.Count>0)index=Math.Max(0,Math.Min(AppSettings.Current.SelectedFtpProfile,list.Count-1));
                devices.SelectedIndex=index;
            }finally{loading=false;}
            if(devices.SelectedItem is FtpProfile selected)Load(selected);else New();
        }
        private void New()
        {
            if(busy||Status.IsBusy)return;
            loading=true;
            try{
                editing=null;devices.SelectedIndex=-1;name.Text="";host.Text="";games.Text="";saves.Text="";
                type.SelectedIndex=0;passive.Checked=true;Defaults();
            }finally{loading=false;}
        }
        private void Load(FtpProfile p)
        {
            if(busy)return;
            editing=p;loading=true;
            try{
                name.Text=p.Name;host.Text=p.Host;
                string t=p.ConsoleType;
                // Old profiles had no type; infer only the original default label.
                if(t=="Other"&&p.Name=="Xbox 360")t="Xbox 360";
                type.SelectedItem=t; if(type.SelectedIndex<0)type.SelectedItem="Other";
                port.Text=p.Port.ToString();user.Text=p.User??"";pass.Text=p.Password??"";
                games.Text=p.GamesPath??"";saves.Text=p.SavesPath??"";passive.Checked=p.Passive;
                Hint();
            }finally{loading=false;}
        }
        private string TypeName=>type.SelectedItem as string??"Other";
        private void Defaults()
        {
            string t=TypeName;
            port.Text=t=="PS4"?"2121":t=="Retroid / Android"?"2121":"21";
            user.Text=t=="Xbox 360"?"xboxftp":"anonymous";
            pass.Text=t=="Xbox 360"?"xboxftp":"";
            games.Text=t=="Xbox 360"?"/Hdd1/Games":"";
            saves.Text="";
            if(string.IsNullOrWhiteSpace(name.Text))name.Text=t;
            Hint();
        }
        private void Hint()
        {
            string t=TypeName;
            hint.Text=t=="Xbox 360"?"Aurora FTP usually port 21. XBDM port 730 is separate; JRPC2 is needed for temperatures.":t=="PS4"?"GoldHEN FTP commonly uses 2121. Use the port shown on the PS4.":t=="Wii U"?"Start a compatible FTPiiU server; use its displayed port. Wii U, vWii and SD paths differ.":t=="Retroid / Android"?"Start an Android FTP server app; 2121 is only an example. ADB is separate.":t=="TrimUI Brick Hammer"?"Start an FTP server if your firmware supports one. Otherwise use SD-card backups. Give each Brick a unique name.":"Start a compatible FTP server and use its displayed port and credentials.";
        }
        public static bool ValidHost(string value)
        {
            if(string.IsNullOrWhiteSpace(value)||value.Any(char.IsWhiteSpace)||value.IndexOfAny(new[]{'/','\\','@','?','#',':'})>=0)return false;
            // Shared FTP client expects IPv4 or DNS hostname, not raw IPv6.
            return Uri.CheckHostName(value)==UriHostNameType.IPv4||Uri.CheckHostName(value)==UriHostNameType.Dns;
        }
        private static bool ValidRemote(string p)=>string.IsNullOrEmpty(p)||(p.StartsWith("/")&&!p.Contains("\\")&&!p.Split('/').Any(x=>x==".."||x==".")&&!p.Any(char.IsControl));
        private FtpProfile Read()
        {
            string n=name.Text.Trim(),h=host.Text.Trim(),g=games.Text.Trim(),s=saves.Text.Trim();
            if(n.Length==0||!ValidHost(h)||!int.TryParse(port.Text,out int number)||number<1||number>65535||!ValidRemote(g)||!ValidRemote(s))
            {Dlg.Warn("Device","Enter a name, IPv4/hostname, valid FTP port and optional absolute remote paths beginning with /.");return null;}
            return new FtpProfile{Name=n,ConsoleType=TypeName,Host=h,Port=number,User=user.Text,Password=pass.Text,Passive=passive.Checked,GamesPath=g,SavesPath=s};
        }
        private FtpProfile Save()
        {
            if(busy||Status.IsBusy){Dlg.Info("Network","Finish the current operation first.");return null;}
            var p=Read();if(p==null)return null;
            var list=AppSettings.Current.FtpProfiles;
            int i=editing==null?-1:list.IndexOf(editing);
            if(list.Any(x=>!ReferenceEquals(x,editing)&&string.Equals(x.Name,p.Name,StringComparison.OrdinalIgnoreCase))){Dlg.Warn("Device","Choose a unique nickname.");return null;}
            if(i<0){if(list.Count>=50){Dlg.Warn("Device","Maximum 50 saved devices.");return null;}list.Add(p);i=list.Count-1;}else list[i]=p;
            AppSettings.Current.SelectedFtpProfile=i;AppSettings.Save();Reload(p);Report("Saved "+p.Name+" ("+p.ConsoleType+") at "+p.Host+":"+p.Port+".");
            return p;
        }
        private void Remove()
        {
            if(busy||Status.IsBusy||editing==null)return;
            var list=AppSettings.Current.FtpProfiles;
            if(!Dlg.Confirm("Remove device","Forget "+editing.Name+" from ConsoleBench? No console files are removed.","Remove",true))return;
            list.Remove(editing);AppSettings.Current.SelectedFtpProfile=0;AppSettings.Save();Reload(null);
        }
        private void Test()
        {
            if(busy||Status.IsBusy)return;var p=Read();if(p==null)return;
            busy=true;
            Run(null,"Testing FTP login",async()=>{
                try{using(var c=new CancellationTokenSource(20000)){var items=await new FtpService(p).ListAsync("/",c.Token);Report(p.Name+": FTP login and root listing succeeded ("+items.Count+" entries).");}}
                catch(Exception ex){Report(p.Name+": FTP test failed.\r\n"+ex.Message);}
                finally{busy=false;}
            });
        }
        private void Browse()
        {
            var p=Save();if(p==null)return;
            Go(typeof(FtpPage));MainForm.Instance.GetPage<FtpPage>().OpenDevice(p);
        }
        private void Xbox()
        {
            if(TypeName!="Xbox 360"){Dlg.Info("XBDM","XBDM is an Xbox 360-only connection.");return;}
            var p=Save();if(p==null)return;busy=true;
            Run(null,"Connecting Xbox 360 over XBDM",async()=>{
                try{
                    if(await ConsoleService.ConnectAsync(p.Host)){Report("Connected over XBDM.");Go(typeof(NeighborhoodPage));}
                    else Report("XBDM connection failed: "+ConsoleService.LastConnectProblem);
                }finally{busy=false;}
            });
        }
    }
}
