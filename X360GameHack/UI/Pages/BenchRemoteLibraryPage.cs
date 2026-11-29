using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using X360GameHack.Core.Services;

namespace X360GameHack.UI.Pages
{
    public sealed class BenchRemoteLibraryPage:BenchPage
    {
        public override string Title=>"Remote game libraries";
        public override string Subtitle=>"Read-only FTP inventories by saved device; no automatic deletion or installation.";
        private readonly XCombo picker=new XCombo{Width=Theme.S(350)};
        private readonly ListView list=ListStyle.Create(("Device",130),("Remote path",420),("Bytes",110),("Kind",90));
        private readonly XTextBox filter=new XTextBox("Filter path or device");
        private readonly List<BenchLibraryServices.RemoteRow> rows=new List<BenchLibraryServices.RemoteRow>();
        private FtpProfile preferred;
        private bool busy;
        public BenchRemoteLibraryPage()
        {
            var c=AddCard("Scan saved devices","Set a specific Games path in Network first. Scans up to four folder levels; reports files and top-level folders, not guaranteed installed titles.");
            c.Add(picker);Buttons(c,Btn("Refresh devices",Glyph.Refresh,Refresh),Btn("Scan selected",Glyph.Search,()=>Scan(false)),Btn("Scan all configured",Glyph.Library,()=>Scan(true)),Btn("Network settings",Glyph.Network,()=>Go(typeof(BenchNetworkPage))));
            c.Add(filter);list.Height=Theme.S(350);c.Add(list);filter.TextChanged+=(s,e)=>Fill();
            Buttons(c,Btn("Export CSV",Glyph.Save,Export));ResultCard("Scan notes");Refresh();
        }
        public void SelectDevice(FtpProfile p){preferred=p;Refresh();}
        public override void OnActivated()=>Refresh();
        private void Refresh(){if(busy)return;var old=preferred??picker.SelectedItem as FtpProfile;picker.Items.Clear();foreach(var p in AppSettings.Current.FtpProfiles.Where(p=>!string.IsNullOrWhiteSpace(p.Host)))picker.Items.Add(p);if(old!=null)picker.SelectedItem=old;if(picker.SelectedIndex<0&&picker.Items.Count>0)picker.SelectedIndex=0;preferred=null;}
        private void Scan(bool all)
        {
            if(busy||Status.IsBusy)return;
            var devices=all?picker.Items.Cast<FtpProfile>().Where(p=>!string.IsNullOrWhiteSpace(p.GamesPath)).ToArray():picker.SelectedItem is FtpProfile p2?new[]{p2}:new FtpProfile[0];
            if(devices.Length==0){Dlg.Info("Scan","Select a device with a configured Games path.");return;}
            busy=true;Run(null,"Scanning remote libraries",async()=>{
                var notes=new List<string>();
                try{using(var ct=new CancellationTokenSource()){
                    using(Status.Begin("Remote FTP inventory",ct)){
                        foreach(var p in devices){ct.Token.ThrowIfCancellationRequested();try{var result=await BenchLibraryServices.RemoteInventory(p,ct.Token,notes);rows.RemoveAll(x=>x.Device==p.Name);rows.AddRange(result);notes.Add(p.Name+": "+result.Count+" entries");}catch(OperationCanceledException){throw;}catch(Exception ex){notes.Add(p.Name+": "+ex.Message);}}
                    }
                }}finally{busy=false;Fill();Report(string.Join("\r\n",notes.Take(300)));}
            });
        }
        private void Fill(){string q=filter.Text.Trim();list.BeginUpdate();try{list.Items.Clear();foreach(var r in rows.Where(x=>(x.Device+" "+x.Path).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).Take(5000)){var item=new ListViewItem(r.Device);item.SubItems.Add(r.Path);item.SubItems.Add(r.Directory?"":r.Bytes.ToString());item.SubItems.Add(r.Directory?"Folder":"File");list.Items.Add(item);}}finally{list.EndUpdate();}}
        private void Export(){if(rows.Count==0)return;var p=PickSave("Export remote library","remote-library.csv","CSV (*.csv)|*.csv");if(p==null)return;using(var w=new StreamWriter(p)){w.WriteLine("Device,Type,Path,Bytes,Directory");foreach(var r in rows)w.WriteLine(string.Join(",",ConsoleBenchCore.Csv(r.Device),ConsoleBenchCore.Csv(r.Type),ConsoleBenchCore.Csv(r.Path),r.Bytes.ToString(),r.Directory.ToString()));}}
    }
    public sealed class BenchFormatPage:BenchPage
    {
        public override string Title=>"Format advisor";
        public override string Subtitle=>"Choose destination console and a local file; get a compatible workflow, not an automatic conversion.";
        public BenchFormatPage()
        {
            var c=AddCard("What should I convert this to?");var targets=new XCombo{Width=Theme.S(300)};
            targets.Items.AddRange(new object[]{"PS4","Xbox 360","Wii U (native)","Wii (vWii)","GameCube (Nintendont)","Retroid / Android","TrimUI Brick Hammer","Switch"});targets.SelectedIndex=0;
            c.Add(targets);Buttons(c,Btn("Choose file and recommend",Glyph.Disc,()=>{var p=PickFile("Choose local backup");if(p!=null)Report(Path.GetFileName(p)+"\r\n"+BenchLibraryServices.Recommend((string)targets.SelectedItem,p));}),
                Btn("Open PS4",Glyph.Game,()=>Go(typeof(BenchPs4Page))),Btn("Xbox ISO tools",Glyph.Disc,()=>Go(typeof(IsoPage))),Btn("Wii U / GC",Glyph.Disc,()=>Go(typeof(BenchWiiPage))),Btn("CHD tools",Glyph.Disc,()=>Go(typeof(BenchPs2Page))));
            ResultCard("Recommendation");
        }
    }
}
