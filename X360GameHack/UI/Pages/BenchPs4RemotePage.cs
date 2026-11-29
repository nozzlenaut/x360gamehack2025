using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Windows.Forms;
using X360GameHack.Core.Services;

namespace X360GameHack.UI.Pages
{
    public sealed class BenchPs4RemotePage:BenchPage
    {
        public override string Title=>"PS4 remote installer";
        public override string Subtitle=>"Experimental: send one compatible, owned PKG over your trusted LAN. Requires a running Remote Package Installer on PS4.";
        private readonly XCombo device=new XCombo{Width=Theme.S(320)};
        private readonly XCombo local=new XCombo{Width=Theme.S(200)};
        private readonly TextBlock state=new TextBlock("Not serving",Theme.Small,Theme.TextDim);
        private BenchPs4Remote server;
        private IPAddress active;
        private int task=-1;
        private bool busy;
        public bool Serving=>server!=null;
        public BenchPs4RemotePage()
        {
            var c=AddCard("Install from PC","Start the compatible PS4 app first. Select the PS4 and the PC network interface reachable by it. Windows may request firewall permission for private networks.");
            Field(c,"PS4 device",device);Field(c,"PC LAN address",local);c.Add(state);
            Buttons(c,Btn("Refresh devices / adapters",Glyph.Refresh,Refresh),Btn("Network settings",Glyph.Network,()=>Go(typeof(BenchNetworkPage))),
                Btn("Choose PKG and send",Glyph.Send,Send,BtnKind.Primary),Btn("Check task progress",Glyph.Info,Progress),Btn("Stop serving package",Glyph.Cancel,Stop));
            Note(c,"A successful request is not a completed install. Leave ConsoleBench open until the PS4 finishes. Stop serving only after completion or cancellation on the PS4. Single non-split PKG only; no uninstall or payload injection.");
            ResultCard("Installer response");Refresh();
            Disposed+=(s,e)=>server?.Dispose();
        }
        public override void OnActivated()=>Refresh();
        private void Refresh()
        {
            if(busy||Serving)return;var p=device.SelectedItem as FtpProfile;device.Items.Clear();
            foreach(var d in AppSettings.Current.FtpProfiles.Where(x=>x.ConsoleType=="PS4"&&IPAddress.TryParse(x.Host,out var a)&&BenchPs4Remote.PrivateIp(a)))device.Items.Add(d);
            if(p!=null)device.SelectedItem=p;if(device.SelectedIndex<0&&device.Items.Count>0)device.SelectedIndex=0;
            var previous=local.SelectedItem as string;local.Items.Clear();
            foreach(var a in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up).SelectMany(n=>n.GetIPProperties().UnicastAddresses).Select(x=>x.Address).Where(BenchPs4Remote.PrivateIp).Distinct())local.Items.Add(a.ToString());
            if(previous!=null)local.SelectedItem=previous;if(local.SelectedIndex<0&&local.Items.Count>0)local.SelectedIndex=0;
        }
        private void Send()
        {
            if(busy||Serving)return;
            if(!(device.SelectedItem is FtpProfile p)||!(local.SelectedItem is string l)){Dlg.Info("Install","Configure a PS4 IPv4 address in Network and choose the PC LAN adapter.");return;}
            var file=PickFile("Choose your compatible single-file PS4 package","PKG (*.pkg)|*.pkg");if(file==null)return;
            BenchLibraryServices.PackageInfo info;try{info=BenchLibraryServices.Package(file);}catch(Exception e){Dlg.Warn("PKG",e.Message);return;}
            if(!Dlg.Confirm("Send package","Send "+Path.GetFileName(file)+"\r\n"+info.TitleId+" | "+info.Category+"\r\nto "+p.Name+" at "+p.Host+"?\r\nThe PS4 may install or update existing content. Verify compatibility and back up first.","Send"))return;
            busy=true;Run(null,"Submitting PS4 install",async()=>{
                try{
                    active=IPAddress.Parse(p.Host);server=new BenchPs4Remote(IPAddress.Parse(l),active,file);task=-1;
                    state.Text="Serving "+Path.GetFileName(file)+" to "+p.Name+" only";
                    var reply=await BenchPs4Remote.Api(active,"install",new{type="direct",packages=new[]{server.Url}});
                    task=(int?)reply["task_id"]??-1;
                    Report(reply.ToString()+"\r\nRequest submitted; check the PS4 and task progress. Server stays on until stopped.");
                    if(string.Equals((string)reply["status"],"fail",StringComparison.OrdinalIgnoreCase))Report(reply+"\r\nRequest failed; check PS4 before stopping server.");
                }catch(Exception e){Report("Submission uncertain or failed: "+e.Message+"\r\nIf serving, check the console before stopping.");}
                finally{busy=false;}
            });
        }
        private void Progress(){if(busy||!Serving||task<0){Dlg.Info("Progress","No task ID returned. Check the PS4 download screen.");return;}busy=true;Run(null,"Reading PS4 progress",async()=>{try{Report((await BenchPs4Remote.Api(active,"get_task_progress",new{task_id=task})).ToString());}finally{busy=false;}});}
        private void Stop(){if(busy||!Serving)return;if(!Dlg.Confirm("Stop serving","Stop the local package server? An active PS4 download may fail or need resuming.","Stop"))return;server.Dispose();server=null;task=-1;state.Text="Not serving";Refresh();}
    }
}
