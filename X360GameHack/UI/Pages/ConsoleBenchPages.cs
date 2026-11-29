using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using X360GameHack.Core.Services;
using X360GameHack.Core.Formats;
using System.Threading;

namespace X360GameHack.UI.Pages
{
    public abstract class BenchPage : PageBase
    {
        public override string PageGlyph => Glyph.Game;
        protected TextBox Output;
        protected Card ResultCard(string title = "Results")
        {
            var c = AddCard(title, "Local output; nothing is uploaded.");
            Output = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Height = Theme.S(280), BackColor = Theme.Window, ForeColor = Theme.Text, Font = Theme.Mono };
            c.Add(Output);
            Buttons(c, Btn("Copy output", Glyph.Copy, () => { if (Output.TextLength > 0) Clipboard.SetText(Output.Text); }),
                Btn("Save output", Glyph.Save, () => { var p = PickSave("Save local report", "consolebench-report.txt", "Text (*.txt)|*.txt"); if (p != null) File.WriteAllText(p, Output.Text); }));
            return c;
        }
        protected void Report(string s) { if (!IsDisposed && Output != null && !Output.IsDisposed) Output.Text = s; }
        protected static void Go(Type t) => MainForm.Instance.Navigate(t);
        protected string ToolPath(string name)
        {
            var map = AppSettings.Current.BenchTools;
            if (map == null) AppSettings.Current.BenchTools = map = new Dictionary<string,string>();
            if (map.TryGetValue(name, out var p) && File.Exists(p)) return p;
            if (BenchRequirements.FindOnPath(name) is string detected) { map[name]=detected; AppSettings.Save(); return detected; }
            if (BenchRequirements.HasInstaller(name) && Dlg.Confirm("Missing requirement", name+" can be installed from the Requirements page. Open it now?","Open requirements")) { Go(typeof(BenchRequirementsPage)); return null; }
            p = PickFile("Locate trusted " + name + " executable", "Windows programs (*.exe)|*.exe");
            if (p == null) return null;
            map[name] = p; AppSettings.Save(); return p;
        }
        protected void Tool(Card card, string name, string detail, string url)
        {
            Note(card, name + " — " + detail + " (external; install separately).");
            Buttons(card, Btn("Launch " + name, Glyph.Play, () => {
                var p = ToolPath(name); if (p == null) return;
                Process.Start(new ProcessStartInfo(p) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(p) });
            }), Btn("Project / download", Glyph.Globe, () => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })),
            Btn("Reset path", Glyph.Clear, () => { AppSettings.Current.BenchTools?.Remove(name); AppSettings.Save(); }));
        }
        protected void ExternalBatch(string tool, string title, string filter, Func<string,string[]> arguments, string outputExtension = null, bool outputFolder = false)
        {
            var inputs=PickFiles(title,filter);if(inputs==null||inputs.Length==0)return;
            var exe=ToolPath(tool);if(exe==null)return;
            string root=null;
            if(outputExtension!=null||outputFolder){root=PickFolder("Choose destination parent; a new unique batch folder will be created");if(root==null)return;root=Path.Combine(root,"ConsoleBench-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);}
            var jobs=new List<BenchQueue.Job>();
            for(int i=0;i<inputs.Length;i++){
                var args=arguments(inputs[i]).ToList();string dest=null;
                if(root!=null){string dir=Path.Combine(root,(i+1).ToString("D4"));Directory.CreateDirectory(dir);dest=outputFolder?Path.Combine(dir,"extracted"):Path.Combine(dir,Path.GetFileNameWithoutExtension(inputs[i])+outputExtension);
                    if(tool=="OrbisPkgTool")args.Add(dest);else{args.Add("-o");args.Add(dest);}}
                jobs.Add(new BenchQueue.Job{Label=title+" — "+Path.GetFileName(inputs[i]),Tool=tool,Steps=new[]{args.ToArray()},Expected=dest});
            }
            try{BenchQueue.Add(jobs);Report(jobs.Count+" job(s) added. Start from the conversion queue.");Go(typeof(BenchQueuePage));}catch(Exception e){Dlg.Warn("Queue",e.Message);}
        }
        protected void Tab(string title,string glyph){Into=AddSection(title,glyph);}
        protected void FinishTabs(){Into=null;ResultCard("Operation log");}
        protected void DeviceFiles(string consoleType)
        {
            var card=AddCard("Device files","Select a saved "+consoleType+" device. File transfers use its configured FTP server.");
            var picker=new XCombo{Width=Theme.S(330)};
            Action refresh=()=>{
                picker.Items.Clear();
                foreach(var profile in AppSettings.Current.FtpProfiles.Where(p=>p.ConsoleType==consoleType&&!string.IsNullOrWhiteSpace(p.Host)))picker.Items.Add(profile);
                if(picker.Items.Count>0)picker.SelectedIndex=0;
            };
            card.Add(picker);refresh();
            Buttons(card,Btn("Refresh device list",Glyph.Refresh,refresh),Btn("Manage devices",Glyph.Network,()=>Go(typeof(BenchNetworkPage))),
                Btn("Browse selected device",Glyph.FolderOpen,()=>{
                    if(!(picker.SelectedItem is FtpProfile selected)){Dlg.Info("FTP","Add your device in Network, then refresh this list.");return;}
                    Go(typeof(FtpPage));MainForm.Instance.GetPage<FtpPage>().OpenDevice(selected);
                },BtnKind.Primary));
            Buttons(card,Btn("Remote game inventory",Glyph.Library,()=>{if(!(picker.SelectedItem is FtpProfile selected)){Dlg.Info("Inventory","Select a saved device.");return;}MainForm.Instance.GetPage<BenchRemoteLibraryPage>().SelectDevice(selected);Go(typeof(BenchRemoteLibraryPage));}));
            Links(card);
        }
        protected void Ftp(Card c) => Buttons(c, Btn("Choose network device", Glyph.Network, () => Go(typeof(BenchNetworkPage))), Btn("Open shared FTP browser", Glyph.Globe, () => Go(typeof(FtpPage))));
        protected void Links(Card c) => Buttons(c, Btn("Network / storage diagnostics", Glyph.Bug, () => Go(typeof(BenchDiagnosticsPage))));
    }
    public sealed class BenchDashboardPage : BenchPage
    {
        public override string Title => "ConsoleBench";
        public override string Subtitle => "Development preview — one workshop for your consoles, handhelds and backups.";
        public BenchDashboardPage()
        {
            var c=AddCard("Choose a workspace","Xbox features are retained from X360GameHack. New workspaces are not yet hardware tested.");
            Buttons(c, Btn("Xbox 360 / OG Xbox", Glyph.Game, () => Go(typeof(HomePage))), Btn("PS4", Glyph.Game, () => Go(typeof(BenchPs4Page))),
                Btn("PS3", Glyph.Game, () => Go(typeof(BenchPs3Page))), Btn("PS2 / PSP", Glyph.Disc, () => Go(typeof(BenchPs2Page))),
                Btn("Switch", Glyph.Game, () => Go(typeof(BenchSwitchPage))), Btn("Wii / Wii U", Glyph.Disc, () => Go(typeof(BenchWiiPage))),
                Btn("Android", Glyph.Usb, () => Go(typeof(BenchAndroidPage))), Btn("Retro handhelds", Glyph.Game, () => Go(typeof(BenchRetroPage))),
                Btn("Xbox One / Series", Glyph.Console, () => Go(typeof(BenchXboxPage))));
            var shared=AddCard("Shared tools","Local inventory, checksums, diagnostics and console transfers.");
            Buttons(shared, Btn("Game library", Glyph.Library, () => Go(typeof(BenchLibraryPage))), Btn("Troubleshooting", Glyph.Bug, () => Go(typeof(BenchDiagnosticsPage))), Btn("Device health",Glyph.Info,()=>Go(typeof(BenchHealthPage))), Btn("Network devices", Glyph.Network, () => Go(typeof(BenchNetworkPage))), Btn("FTP", Glyph.Globe, () => Go(typeof(FtpPage))));
            Buttons(shared,Btn("Install / manage requirements",Glyph.Download,()=>Go(typeof(BenchRequirementsPage))),Btn("Conversion queue",Glyph.List,()=>Go(typeof(BenchQueuePage))),Btn("Remote libraries",Glyph.Library,()=>Go(typeof(BenchRemoteLibraryPage))),Btn("Format advisor",Glyph.Disc,()=>Go(typeof(BenchFormatPage))));
            Note(shared,"Read-only inspection by default. Optional tools can be installed from Requirements. Nothing is downloaded until you ask.");
            var guide=AddCard("What are all these Xbox tools?","Everyday tools first; low-level debugging and flashing are advanced.");
            Note(guide,"Neighborhood = network file browser and remote game launching. Requires XBDM plugin on Xbox 360. FTP = ordinary file transfers; no XBDM needed. Console = system info and power; temperatures require JRPC2 in addition to XBDM. X360Packages = saves, updates and DLC packages. Peek Poker = live RAM editor for offline experiments; Debugger = inspect and pause code. Flash Dumps = firmware backup inspection; writes are risky.");
            Buttons(guide,Btn("Neighborhood",Glyph.Network,()=>Go(typeof(NeighborhoodPage))),Btn("Console info",Glyph.Info,()=>Go(typeof(ConsolePage))),Btn("Xbox help",Glyph.Help,()=>Go(typeof(HelpPage))));
        }
    }
    public abstract class BenchInventoryPage : BenchPage
    {
        private List<ConsoleBenchCore.Entry> entries = new List<ConsoleBenchCore.Entry>();
        private ListView library;
        private XTextBox filter;
        private TextBlock summary;
        protected void Inventory(string formats)
        {
            var c = AddCard("Game and file library", "Search, inspect and select your local backups. Original files are not modified.");
            filter=new XTextBox("Filter filename, title ID or format");c.Add(filter);
            library=ListStyle.Create(("File",250),("Format",115),("ID",225),("Size",100),("Details",320),("Path",420));
            library.Height=Theme.S(300);library.MultiSelect=true;c.Add(library);
            summary=Note(c,"No files loaded.");
            filter.TextChanged+=(s,e)=>FillLibrary();
            library.DoubleClick+=(s,e)=>{var item=library.SelectedItems.Cast<ListViewItem>().FirstOrDefault()?.Tag as ConsoleBenchCore.Entry;if(item!=null)Report(item.Path+"\r\n"+item.Format+" | "+item.Id+"\r\n"+item.Detail);};
            Buttons(c,Btn("Open selected file folder",Glyph.FolderOpen,()=>{var item=library.SelectedItems.Cast<ListViewItem>().FirstOrDefault()?.Tag as ConsoleBenchCore.Entry;if(item!=null&&File.Exists(item.Path))Process.Start(new ProcessStartInfo("explorer.exe","/select,"+ConsoleBenchCore.Quote(item.Path)){UseShellExecute=false});}),
                Btn("Hash selected files",Glyph.Check,()=>{var selected=SelectedPaths();if(selected.Length>0)Run(null,"Hashing selection",async()=>Report(await Task.Run(()=>string.Join("\r\n",selected.Select(x=>ConsoleBenchCore.Sha256(x)+"  "+x)))));}));

            Buttons(c, Btn("Inspect files", Glyph.Document, () => {
                var f = PickFiles("Choose game files"); if (f == null) return;
                Run(null, "Inspecting files", async () => {
                    var warnings = new List<string>();
                    var list = await Task.Run(() => { var l=new List<ConsoleBenchCore.Entry>(); foreach(var p in f) try { l.Add(ConsoleBenchCore.Inspect(p)); } catch(Exception e) { warnings.Add(p+": "+e.Message); } return l; });
                    entries=list; ShowEntries(warnings);
                });
            }), Btn("Scan library folder", Glyph.Library, () => {
                var f=PickFolder("Choose library root"); if(f==null)return;
                Run(null,"Scanning library",async()=> { var warnings=new List<string>(); entries=await Task.Run(()=>ConsoleBenchCore.Scan(f,formats,warnings)); ShowEntries(warnings); });
            }), Btn("Export CSV", Glyph.Save, () => {
                if(entries.Count==0) { Dlg.Info("Export","Scan files first."); return; }
                var p=PickSave("Export game inventory","consolebench-library.csv","CSV (*.csv)|*.csv"); if(p==null)return;
                var snapshot=entries.ToArray();
                Run(null,"Exporting CSV",()=>Task.Run(()=> { using(var w=new StreamWriter(p,false,new UTF8Encoding(true))) { w.WriteLine("Path,Format,Bytes,ID,Details"); foreach(var e in snapshot) w.WriteLine(string.Join(",",ConsoleBenchCore.Csv(e.Path),ConsoleBenchCore.Csv(e.Format),e.Bytes.ToString(System.Globalization.CultureInfo.InvariantCulture),ConsoleBenchCore.Csv(e.Id),ConsoleBenchCore.Csv(e.Detail))); } }));
            }), Btn("Find possible duplicates",Glyph.Search,()=> {
                var groups=entries.GroupBy(e=>new { Name=Path.GetFileName(e.Path).ToUpperInvariant(),e.Bytes }).Where(g=>g.Count()>1).ToList();
                Report(groups.Count+" possible duplicate groups (name and size only; confirm with SHA-256)\r\n"+string.Join("\r\n\r\n",groups.Take(500).Select(g=>string.Join("\r\n",g.Select(e=>e.Path)))));
            }));
        }
        protected string[] LoadedPaths()=>entries.Select(x=>x.Path).ToArray();
        protected string[] SelectedPaths()=>library==null?new string[0]:library.SelectedItems.Cast<ListViewItem>().Select(x=>((ConsoleBenchCore.Entry)x.Tag).Path).ToArray();
        private void FillLibrary()
        {
            if(library==null)return;
            string q=filter.Text.Trim();var matches=entries.Where(e=>q.Length==0||(e.Path+" "+e.Format+" "+e.Id+" "+e.Detail).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToList();
            library.BeginUpdate();try{library.Items.Clear();foreach(var e in matches.Take(5000)){var row=new ListViewItem(Path.GetFileName(e.Path)){Tag=e};row.SubItems.Add(e.Format);row.SubItems.Add(e.Id);row.SubItems.Add(FileSniffer.FormatSize(e.Bytes));row.SubItems.Add(e.Detail);row.SubItems.Add(e.Path);library.Items.Add(row);}}finally{library.EndUpdate();}
            summary.Text=matches.Count+" matching / "+entries.Count+" total"+(matches.Count>5000?" (first 5,000 shown; refine filter)":"");
        }
        private void ShowEntries(List<string> warnings)
        {
            FillLibrary();
            Report(entries.Count+" file(s) — "+entries.Sum(e=>(decimal)e.Bytes).ToString("N0")+" bytes\r\n"+
                string.Join("\r\n",entries.Take(2000).Select(e=>e.Format+" | "+e.Id+" | "+e.Bytes.ToString("N0")+" bytes | "+e.Detail+" | "+e.Path))+
                (entries.Count>2000?"\r\nPreview limited to 2,000 files; CSV includes all.":"")+"\r\nWarnings: "+warnings.Count+"\r\n"+string.Join("\r\n",warnings.Take(100)));
        }
    }
    public sealed class BenchLibraryPage : BenchInventoryPage
    {
        public override string Title=>"Game library";
        public override string Subtitle=>"Scan multiple formats and export a local spreadsheet-compatible inventory.";
        public BenchLibraryPage(){ Inventory(ConsoleBenchCore.AllFormats); ResultCard(); }
    }
    public sealed class BenchPs4Page : BenchInventoryPage
    {
        public override string Title=>"PlayStation 4";
        public override string Subtitle=>"PKG header inspection, PARAM.SFO metadata, library inventory and transfer tools.";
        public BenchPs4Page()
        {
            Tab("Library",Glyph.Library); Inventory(".pkg .sfo");
            var match=AddCard("Base / update / add-on matching","Groups by title ID and checks content ID; never automatically chooses a version or installs a package.");
            Buttons(match,Btn("Match loaded PKGs",Glyph.Search,()=>{var files=LoadedPaths().Where(x=>x.EndsWith(".pkg",StringComparison.OrdinalIgnoreCase)).ToArray();if(files.Length>0)Run(null,"Matching packages",async()=>Report(await Task.Run(()=>BenchLibraryServices.MatchPackages(files))));}),Btn("Match selected PKG files",Glyph.Package,()=>{var files=PickFiles("Choose packages to match","PKG (*.pkg)|*.pkg");if(files!=null)Run(null,"Matching packages",async()=>Report(await Task.Run(()=>BenchLibraryServices.MatchPackages(files))));}));
            Tab("Files & console",Glyph.Network); DeviceFiles("PS4");
            var c=AddCard("Console transfers","Enable an FTP server on your compatible console; use its displayed IP and port (often 2121 for GoldHEN).");
            Ftp(c); Links(c); Buttons(c,Btn("Device health",Glyph.Info,()=>Go(typeof(BenchHealthPage))),Btn("Remote PKG installer",Glyph.Send,()=>Go(typeof(BenchPs4RemotePage))));
            Tab("PKG tools",Glyph.Package);
            var engine=AddCard("Package engine — beta","Uses a separately installed OrbisPkgTool CLI. Runs batch inspection, strict structural validation or extraction of your own compatible packages. Exit codes and output are shown; PC validation does not prove console compatibility.");
            Buttons(engine,Btn("Batch detailed info",Glyph.Info,()=>ExternalBatch("OrbisPkgTool","Inspect PS4 packages","PKG (*.pkg)|*.pkg",p=>new[]{"info",p})),
                Btn("Batch validate",Glyph.Search,()=>ExternalBatch("OrbisPkgTool","Validate PS4 packages","PKG (*.pkg)|*.pkg",p=>new[]{"validate",p})),
                Btn("Batch extract",Glyph.Document,()=>ExternalBatch("OrbisPkgTool","Extract PS4 packages","PKG (*.pkg)|*.pkg",p=>new[]{"extract",p},outputFolder:true)),
                Btn("Get OrbisPkgTool",Glyph.Globe,()=>Process.Start(new ProcessStartInfo("https://github.com/pearlxcore/OrbisPkgTool/releases"){UseShellExecute=true})),
                Btn("Reset engine path",Glyph.Clear,()=>{AppSettings.Current.BenchTools?.Remove("OrbisPkgTool");AppSettings.Save();}));
            Buttons(engine,Btn("List package contents",Glyph.List,()=>ExternalBatch("OrbisPkgTool","List PS4 package contents","PKG (*.pkg)|*.pkg",p=>new[]{"list",p})),Btn("Verify hashes",Glyph.Check,()=>ExternalBatch("OrbisPkgTool","Verify PS4 packages","PKG (*.pkg)|*.pkg",p=>new[]{"verify",p})));
            Tab("Build & convert",Glyph.Disc);
            var build=AddCard("Build your own backups — experimental","Uses OrbisPkgTool. PC validation is not proof of real-console compatibility. Use compatible dumps from your own games; keep original packages.");
            Buttons(build,Btn("Build PKG from Image0 folder",Glyph.Package,BuildFromFolder),Btn("Merge base + update",Glyph.Add,Merge),Btn("Repack PKG",Glyph.Refresh,Repack));
            Tab("Advanced / PC",Glyph.Settings);
            var t=AddCard("Advanced package and emulator tools","Optional external package and emulator manager. ConsoleBench also has direct experimental build and remote install actions.");
            Tool(t,"PS4 PKG Tool","Package management, validation and shadPS4 integration","https://github.com/pearlxcore/PS4PKGTool/releases");
            Tool(t,"shadPS4","PC emulator","https://github.com/shadps4-emu/shadPS4");
            FinishTabs();
        }
        private bool packageBusy;
        private string NewOutput(string suggested)
        {
            var root=PickFolder("Choose destination parent; a new job folder will be created");if(root==null)return null;
            var job=Path.Combine(root,"PS4-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(job);return Path.Combine(job,suggested);
        }
        private async Task<bool> Step(string exe,params string[] args)
        {
            string result=await ConsoleBenchCore.Execute(exe,7200000,args);
            Report((Output.TextLength==0?"":Output.Text+"\r\n\r\n")+result);
            return result.StartsWith("Exit code: 0"+Environment.NewLine,StringComparison.Ordinal);
        }
        private void PackageJob(string title,Func<string,Task> work)
        {
            if(packageBusy||Status.IsBusy)return;
            var exe=ToolPath("OrbisPkgTool");if(exe==null)return;
            packageBusy=true;Report("");
            Run(null,title,async()=>{try{await work(exe);}finally{packageBusy=false;}});
        }
        private void BuildFromFolder()
        {
            if(packageBusy||Status.IsBusy)return;
            string src=PickFolder("Choose compatible Image0 folder containing sce_sys/param.sfo");
            if(src==null)return;
            if(!File.Exists(Path.Combine(src,"sce_sys","param.sfo"))){Dlg.Warn("Build","Missing sce_sys/param.sfo. Select the prepared Image0 folder.");return;}
            var output=NewOutput("game.pkg");if(output==null)return;
            if(Path.GetFullPath(output).StartsWith(Path.GetFullPath(src).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)){Dlg.Warn("Build","Choose a destination outside the source folder.");return;}
            PackageJob("Building PS4 package",async exe=>{
                string gp4=Path.Combine(Path.GetDirectoryName(output),"project.gp4");
                if(await Step(exe,"gp4gen",src,"--out",gp4)&&File.Exists(gp4))
                    await Step(exe,"build",gp4,src,"--out",output,"--workers","0","--validate");
                Report(Output.Text+"\r\n"+(File.Exists(output)?"Output exists; check validator and test on your console: ":"No output produced: ")+output);
            });
        }
        private void Merge()
        {
            if(packageBusy||Status.IsBusy)return;
            string b=PickFile("Choose base game package","PKG (*.pkg)|*.pkg");if(b==null)return;
            string u=PickFile("Choose matching update package","PKG (*.pkg)|*.pkg");if(u==null)return;
            if(string.Equals(b,u,StringComparison.OrdinalIgnoreCase)){Dlg.Warn("Merge","Choose two different packages.");return;}
            var output=NewOutput("merged.pkg");if(output==null)return;
            PackageJob("Merging PS4 packages",async exe=>{await Step(exe,"merge",b,u,"--out",output,"--workers","0","--validate");Report(Output.Text+"\r\nOutput: "+output);});
        }
        private void Repack()
        {
            if(packageBusy||Status.IsBusy)return;
            string src=PickFile("Choose original package","PKG (*.pkg)|*.pkg");if(src==null)return;
            var output=NewOutput("rebuilt.pkg");if(output==null)return;
            PackageJob("Repacking PS4 package",async exe=>{await Step(exe,"repack",src,"--out",output,"--validate");Report(Output.Text+"\r\nOutput: "+output);});
        }
    }
    public sealed class BenchPs3Page : BenchInventoryPage
    {
        public override string Title=>"PlayStation 3";
        public override string Subtitle=>"Package family and SFO inspection, FTP and emulator tools.";
        public BenchPs3Page(){Inventory(".pkg .sfo .iso");ResultCard();var c=AddCard("Console and emulator");Ftp(c);Links(c);Tool(c,"RPCS3","Emulator and local game management","https://rpcs3.net/");}
    }
    public sealed class BenchPs2Page : BenchInventoryPage
    {
        public override string Title=>"PlayStation 2 / PSP";
        public override string Subtitle=>"Disc library, compression tools and emulator shortcuts.";
        public BenchPs2Page(){Inventory(".iso .bin .cue .chd .cso .zso .sfo");ResultCard();
            var chd=AddCard("CHD conversion — beta","Select DVD ISO for DVD conversion, or CUE for CD conversion. Uses separately installed MAME chdman. Original images are preserved.");
            Buttons(chd,Btn("DVD ISO to CHD",Glyph.Disc,()=>ExternalBatch("chdman","Compress DVD ISO","ISO (*.iso)|*.iso",p=>new[]{"createdvd","-i",p},".chd")),
                Btn("CD CUE to CHD",Glyph.Disc,()=>ExternalBatch("chdman","Compress CD CUE","CUE (*.cue)|*.cue",p=>new[]{"createcd","-i",p},".chd")),
                Btn("Verify CHDs",Glyph.Search,()=>ExternalBatch("chdman","Verify CHDs","CHD (*.chd)|*.chd",p=>new[]{"verify","-i",p})),
                Btn("DVD CHD to ISO",Glyph.Disc,()=>ExternalBatch("chdman","Extract DVD CHD","CHD (*.chd)|*.chd",p=>new[]{"extractdvd","-i",p},".iso")),
                Btn("Get chdman",Glyph.Globe,()=>Process.Start(new ProcessStartInfo("https://www.mamedev.org/release.html"){UseShellExecute=true})));
            var c=AddCard("External tools");Tool(c,"PCSX2","PS2 emulator","https://pcsx2.net/");Tool(c,"PPSSPP","PSP emulator","https://www.ppsspp.org/");Tool(c,"OPL Manager","PS2 game library and artwork","https://oplmanager.com/");Links(c);}
    }
    public sealed class BenchSwitchPage : BenchInventoryPage
    {
        public override string Title=>"Switch / Switch Lite";
        public override string Subtitle=>"Local backup inventory, homebrew transfer and library tools.";
        public BenchSwitchPage(){Inventory(".nsp .nsz .xci .xcz .nro");ResultCard();var c=AddCard("Advanced library tools","Filename IDs are not cryptographic validation. Use an appropriate tool for package internals.");Tool(c,"Switch Library Manager","Library, updates, DLC and duplicates","https://github.com/giwty/switch-library-manager");Ftp(c);Links(c);}
    }
    public sealed class BenchWiiPage : BenchInventoryPage
    {
        public override string Title=>"Wii / Wii U / GameCube";
        public override string Subtitle=>"Disc inventory, emulator management and transfers.";
        public BenchWiiPage(){Tab("Library",Glyph.Library);Inventory(".iso .wud .wux .wua .wbfs .rvz .gcz .sfo .app .h3 .tik .tmd");
            Tab("Wii U",Glyph.Game);
            var wu=AddCard("Wii U quick start","For your own Wii U: game and save backups are made on the console. FTP requires a compatible server.");
            Note(wu,"Aroma: Dumpling for game dumps, SaveMii for save backups, FTPiiU for network access. Keep console-side homebrew separate from PC programs. Cemu is for PC play, not Wii U installation. Do not format Wii U USB storage in Windows.");
            Buttons(wu,Btn("Game backup guide",Glyph.Help,()=>Process.Start(new ProcessStartInfo("https://consolemods.org/wiki/WiiU:Creating_Game_Backups"){UseShellExecute=true})),Btn("Save backup guide",Glyph.Save,()=>Process.Start(new ProcessStartInfo("https://consolemods.org/wiki/WiiU:Creating_Game_Save_Backups"){UseShellExecute=true})));
            Buttons(wu,Btn("Inspect Wii U game folder",Glyph.Info,()=>{var dir=PickFolder("Choose a Wii U dump or WUP folder");if(dir!=null)Run(null,"Inspecting Wii U folder",async()=>Report(await Task.Run(()=>BenchFolderTools.WiiUReport(dir))));}));
            Tab("Wii / GameCube",Glyph.Disc);
            var native=AddCard("Prepare Wii U / Wii / GameCube storage","Choose a console-ready format rather than emulator-only RVZ. Original files are preserved. No formatting or installation to console NAND.");
            Note(native,"Wii U: keep installable WUP folders separate from Cemu dumps. Wii: USB Loader GX/WiiFlow in vWii uses WBFS files, often split for FAT32. GameCube: Nintendont reads ISO files in games/Title [ID]/game.iso, with disc2.iso for a second disc.");
            Buttons(native,Btn("Prepare GameCube ISO(s)",Glyph.Disc,()=>PrepareNintendo(false)),Btn("Convert Wii ISO to WBFS",Glyph.Disc,()=>PrepareNintendo(true)),
                Btn("Inspect Wii / GC ISO header",Glyph.Info,()=>{var p=PickFile("Choose an uncompressed Wii or GameCube ISO","ISO (*.iso)|*.iso");if(p!=null)Run(null,"Reading disc header",async()=>Report((await Task.Run(()=>NintendoDisc.Read(p))).ToString()));}),
                Btn("Wiimms ISO Tools",Glyph.Globe,()=>Process.Start(new ProcessStartInfo("https://wit.wiimm.de/"){UseShellExecute=true})),Btn("Nintendont guide",Glyph.Help,()=>Process.Start(new ProcessStartInfo("https://wiki.hacks.guide/wiki/Wii:Nintendont"){UseShellExecute=true})),
                Btn("vWii loader guide",Glyph.Help,()=>Process.Start(new ProcessStartInfo("https://wii.hacks.guide/wii-loaders.html"){UseShellExecute=true})));
            Note(native,"Use a PC-readable FAT32 SD/USB drive or stage to a PC folder first. Wii U-formatted USB storage is not a vWii drive. Do not let Windows format it.");
            Tab("Compression",Glyph.Package);
            var rvz=AddCard("Wii / GameCube conversions — beta","Requires DolphinTool.exe, not the Dolphin GUI. RVZ is intended for emulator use. No scrubbing or deletion of source data.");
            Buttons(rvz,Btn("ISO to RVZ",Glyph.Disc,()=>ExternalBatch("DolphinTool","Convert ISO to RVZ","ISO (*.iso)|*.iso",p=>new[]{"convert","-i",p,"-f","rvz","-b","131072","-c","zstd","-l","5"},".rvz")),
                Btn("RVZ to ISO",Glyph.Disc,()=>ExternalBatch("DolphinTool","Convert RVZ to ISO","RVZ (*.rvz)|*.rvz",p=>new[]{"convert","-i",p,"-f","iso"},".iso")),
                Btn("Verify disc images",Glyph.Search,()=>ExternalBatch("DolphinTool","Verify disc images","Images (*.iso;*.rvz;*.gcz;*.wbfs)|*.iso;*.rvz;*.gcz;*.wbfs",p=>new[]{"verify","-i",p})));
            var c=AddCard("External tools");Tool(c,"Dolphin","Wii / GameCube emulator and image conversion UI","https://dolphin-emu.org/");Tool(c,"Cemu","Wii U emulator and game management","https://cemu.info/");
            Tab("Files & console",Glyph.Network);DeviceFiles("Wii U");FinishTabs();}
        private bool preparing;
        private void PrepareNintendo(bool wii)
        {
            if(preparing)return;
            var files=PickFiles("Select original "+(wii?"Wii":"GameCube")+" ISO files","ISO (*.iso)|*.iso");if(files==null||files.Length==0)return;
            string wit=wii?ToolPath("wit"):null;if(wii&&wit==null)return;
            var root=PickFolder("Choose staging folder or FAT32 SD/USB root");if(root==null)return;
            preparing=true;
            Run(null,"Preparing console-ready images",async()=>{
                var log=new StringBuilder();
                try{
                    foreach(var path in files){
                        try{
                            var d=await Task.Run(()=>NintendoDisc.Read(path));
                            if(d.IsWii!=wii)throw new InvalidDataException("Disc family does not match selected operation.");
                            var dest=NintendoDisc.Destination(root,d);
                            if(!wii){await Task.Run(()=>NintendoDisc.CopyNew(path,dest));log.AppendLine("Copied: "+dest);}
                            else{
                                if(Directory.Exists(Path.GetDirectoryName(dest)))throw new IOException("Destination game folder already exists; choose a fresh staging root.");
                                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                                string output=await ConsoleBenchCore.Execute(wit,7200000,"copy","--wbfs","--split","--split-size","4000m",path,dest);
                                log.AppendLine(d.ToString()).AppendLine(output);
                                if(!File.Exists(dest))log.AppendLine("Expected WBFS output missing; check log. Source unchanged.");
                            }
                        }catch(Exception ex){log.AppendLine(path+": "+ex.Message);}
                        Report(log.ToString());
                    }
                }finally{preparing=false;}
            });
        }
    }
    public sealed class BenchRetroPage : BenchInventoryPage
    {
        public override string Title=>"TrimUI Brick / Brick Hammer";
        public override string Subtitle=>"ROM inventory for SD cards, Trimui and other handhelds.";
        public BenchRetroPage(){Tab("Library",Glyph.Library);Inventory(ConsoleBenchCore.AllFormats);
            Tab("SD & backups",Glyph.Save);
            var brick=AddCard("Two Brick Hammers","Scan each SD card separately and export an inventory. Firmware layouts vary; choose the source and destination manually.");
            Note(brick,"Back up ROMs, saves, BIOS and settings before firmware changes. Never assume save states are compatible across cores or firmware versions. Automatic save synchronization is not implemented.");
            Buttons(brick,Btn("Back up a selected folder",Glyph.Save,()=>{var src=PickFolder("Select the ROM, save or settings folder on your Brick SD card");if(src==null)return;var dst=PickFolder("Select PC backup parent folder");if(dst==null)return;Run(null,"Backing up folder",async()=>Report(await Task.Run(()=>BenchRequirements.BackupFolder(src,dst))));}),Btn("NextUI documentation",Glyph.Help,()=>Process.Start(new ProcessStartInfo("https://nextui.loveretro.games/docs/"){UseShellExecute=true})));
            Buttons(brick,Btn("Compare two ROM folders",Glyph.Search,()=>CompareFolders(false)),Btn("Copy missing ROMs (no overwrite)",Glyph.Copy,()=>CompareFolders(true)));
            Tab("Conversion",Glyph.Disc);
            var c=AddCard("External tools");Buttons(c,Btn("CHD conversion and verification",Glyph.Disc,()=>Go(typeof(BenchPs2Page))));Tool(c,"RetroArch","Emulator frontend","https://www.retroarch.com/");
            Tab("Files & console",Glyph.Network);DeviceFiles("TrimUI Brick Hammer");FinishTabs();}
        private void CompareFolders(bool copy){if(Status.IsBusy)return;var a=PickFolder("Source ROM folder");if(a==null)return;var b=PickFolder("Other Brick ROM folder / destination");if(b==null)return;if(copy&&!Dlg.Confirm("Copy missing ROMs","Copy only files that do not exist at the same relative path? Existing files are untouched.","Copy"))return;Run(null,"Comparing folders",async()=>Report(await Task.Run(()=>BenchFolderTools.Compare(a,b,copy))));}
    }
    public sealed class BenchXboxPage : BenchInventoryPage
    {
        public override string Title=>"Xbox One / Series";
        public override string Subtitle=>"Retail and Dev Mode diagnostics; not a retail game installer.";
        public BenchXboxPage(){Inventory(".zip .7z .appx .appxbundle .msix .msixbundle");ResultCard();var c=AddCard("Dev Mode","Use the authenticated Device Portal on your own console. Retail game backups are not supported by this workspace.");Buttons(c,Btn("Device Portal documentation",Glyph.Globe,()=>Process.Start(new ProcessStartInfo("https://learn.microsoft.com/windows/uwp/xbox-apps/device-portal-xbox") {UseShellExecute=true})));Links(c);}
    }
    public sealed class BenchAndroidPage : BenchInventoryPage
    {
        public override string Title=>"Android";
        public override string Subtitle=>"ADB over authorized USB or wireless debugging; Retroid and other Android devices.";
        private readonly XTextBox serial = new XTextBox("ADB serial (from List devices)") {Width=Theme.S(250)};
        private bool busy;
        public BenchAndroidPage()
        {
            Tab("Device & health",Glyph.Console);
            var c=AddCard("ADB device tools","Install official platform-tools, enable debugging, authorize this PC and enter the exact device serial. No root required.");
            c.Add(serial);
            Buttons(c,Btn("List devices",Glyph.Usb,()=>Adb(false,10000,"devices","-l")),Btn("Device info",Glyph.Info,()=>Adb(true,15000,"shell","getprop")),
                Btn("Battery",Glyph.Info,()=>Adb(true,15000,"shell","dumpsys","battery")),Btn("Thermal sensors",Glyph.Info,()=>Adb(true,20000,"shell","dumpsys","thermalservice")),Btn("Storage",Glyph.Hdd,()=>Adb(true,15000,"shell","df","-h")),
                Btn("Installed apps",Glyph.Package,()=>Adb(true,15000,"shell","pm","list","packages","-3")),Btn("Recent logcat",Glyph.Bug,()=>Adb(true,20000,"logcat","-d","-t","500")));
            Buttons(c,Btn("Connect wireless ADB",Glyph.Network,()=>Wireless(false)),Btn("Pair wireless ADB",Glyph.Link,()=>Wireless(true)));
            Tab("Apps & backups",Glyph.Package); c=AddCard("APK and shared storage","Device serial selected on Device & health tab applies here.");
            Buttons(c,Btn("Install APK",Glyph.Package,()=>{var p=PickFile("Select APK you trust","APK (*.apk)|*.apk");if(p!=null&&Dlg.Confirm("Install APK","Install "+Path.GetFileName(p)+" on the selected Android device?","Install"))Adb(true,300000,"install",p);}),
                Btn("Back up shared ROM folder",Glyph.Save,()=> {var remote=Dlg.Input("Android ROM folder","Enter the absolute shared-storage directory on your device, e.g. /sdcard/ROMs","/sdcard/ROMs"); if(string.IsNullOrWhiteSpace(remote))return; if(!remote.StartsWith("/sdcard/",StringComparison.Ordinal)&&!remote.StartsWith("/storage/",StringComparison.Ordinal)){Dlg.Warn("Backup","Only shared storage paths are supported.");return;} var p=PickFolder("Choose local backup destination");if(p!=null){var dest=Path.Combine(p,"Android-backup-"+Guid.NewGuid().ToString("N"));Adb(true,1800000,"pull",remote,dest);} }),
                Btn("ADB download",Glyph.Globe,()=>Process.Start(new ProcessStartInfo("https://developer.android.com/tools/releases/platform-tools"){UseShellExecute=true})),
                Btn("Reset ADB path",Glyph.Clear,()=>{AppSettings.Current.BenchTools?.Remove("ADB");AppSettings.Save();}));
            Note(c,"Logcat and device reports may contain private information. App-private saves are not accessible on most stock Android devices.");
            Tab("Library",Glyph.Library);Inventory(".apk .apks "+ConsoleBenchCore.AllFormats);
            Tab("Files & console",Glyph.Network);DeviceFiles("Retroid / Android");
            var t=AddCard("Screen and emulator tools");Tool(t,"scrcpy","Mirror/control an authorized Android device","https://github.com/Genymobile/scrcpy");
            Buttons(t,Btn("Mirror selected device",Glyph.Play,()=>{string s=serial.Text.Trim();if(!Regex.IsMatch(s,@"^[A-Za-z0-9_.:\-\[\]]+$")){Dlg.Warn("scrcpy","Enter a device serial.");return;}var exe=ToolPath("scrcpy");if(exe!=null)Process.Start(new ProcessStartInfo(exe,"-s "+ConsoleBenchCore.Quote(s)){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)});}));
            Buttons(t,Btn("Device health dashboard",Glyph.Info,()=>Go(typeof(BenchHealthPage)))); Links(t);FinishTabs();
        }
        private void Wireless(bool pair){var endpoint=Dlg.Input(pair?"Wireless pairing":"Wireless connection","Enter the IP:port displayed by Android wireless debugging (pairing and connection ports differ).","");if(endpoint==null||!Regex.IsMatch(endpoint,@"^[0-9.]+:[0-9]{1,5}$"))return;if(pair){var code=Dlg.Input("Pairing code","Enter the six-digit code shown on the device.","");if(code!=null&&Regex.IsMatch(code,@"^\d{6}$"))Adb(false,20000,"pair",endpoint,code);}else Adb(false,20000,"connect",endpoint);}
        private void Adb(bool target,int timeout,params string[] args)
        {
            if(busy)return;
            if(target && !Regex.IsMatch(serial.Text.Trim(),@"^[A-Za-z0-9_.:\-\[\]]+$")){Dlg.Warn("ADB","List devices and enter exactly one authorized serial.");return;}
            var p=ToolPath("ADB");if(p==null)return;
            if(target)args=new[]{"-s",serial.Text.Trim()}.Concat(args).ToArray();
            busy=true;
            Run(null,"ADB operation",async()=>{try{Report(await ConsoleBenchCore.Execute(p,timeout,args));}finally{busy=false;}});
        }
    }
    public sealed class BenchDiagnosticsPage : BenchPage
    {
        public override string Title=>"Troubleshooting";
        public override string Subtitle=>"Read-only network, storage and file-integrity checks.";
        private readonly XTextBox host=new XTextBox("Console IP / hostname"){Width=Theme.S(230)};
        private readonly XTextBox port=new XTextBox("TCP port"){Width=Theme.S(100),Text="21"};
        public BenchDiagnosticsPage()
        {
            var c=AddCard("Network checks","Test a known device, not an entire network. Ping can be blocked even if the console is online.");
            c.Add(host);c.Add(port);
            Buttons(c,Btn("Ping",Glyph.Network,()=>{string h=host.Text.Trim();if(h.Length==0)return;Run(null,"Ping",async()=>{using(var p=new Ping()){var r=await p.SendPingAsync(h,3000);Report(r.Status+" | "+r.RoundtripTime+" ms");}});}),
                Btn("Test TCP port",Glyph.Link,()=>{string h=host.Text.Trim();if(h.Length==0||!int.TryParse(port.Text,out int n)||n<1||n>65535){Dlg.Warn("TCP","Enter a host and port from 1–65535.");return;}Run(null,"TCP connection",async()=>{using(var tcp=new TcpClient()){var task=tcp.ConnectAsync(h,n);if(await Task.WhenAny(task,Task.Delay(4000))!=task){Report("Timed out; check IP, port, service and firewall.");return;}await task;Report("TCP connected to "+h+":"+n+" (not protocol/authentication verified).");}});}));
            var d=AddCard("Storage and integrity","No formatting, repair, raw writes or firmware operations.");
            Buttons(d,Btn("List Windows drives",Glyph.Hdd,()=>Run(null,"Enumerating drives",async()=>Report(await Task.Run(()=>string.Join("\r\n",DriveInfo.GetDrives().Select(x=>{try{return x.Name+" | "+x.DriveType+(x.IsReady?" | "+x.DriveFormat+" | "+x.AvailableFreeSpace.ToString("N0")+" bytes free":" | not ready");}catch(Exception e){return x.Name+" | "+e.Message;}})))))),
                Btn("SHA-256 files",Glyph.Document,()=>{var f=PickFiles("Choose files to hash");if(f==null)return;Run(null,"Hashing files",async()=>Report(await Task.Run(()=>string.Join("\r\n",f.Select(x=>{try{return ConsoleBenchCore.Sha256(x)+"  "+x;}catch(Exception e){return x+": "+e.Message;}})))));}),
                Btn("Verify SHA-256",Glyph.Info,()=>{var p=PickFile("Choose file");if(p==null)return;var expected=Dlg.Input("Expected SHA-256","Paste the trusted 64-character SHA-256 hash.","");if(expected==null||!Regex.IsMatch(expected.Trim(),@"^[0-9a-fA-F]{64}$"))return;Run(null,"Verifying file",async()=>{string hash=await Task.Run(()=>ConsoleBenchCore.Sha256(p));Report((string.Equals(hash,expected.Trim(),StringComparison.OrdinalIgnoreCase)?"MATCH":"MISMATCH")+"\r\n"+hash+"\r\n"+p);});}));
            ResultCard();
            var h=AddCard("Hardware troubleshooting reference");
            Note(h,"No power: verify wall power and known-good supply; inspect ports and connectors with power disconnected. No video: known-good display/cable, correct input, inspect HDMI port. Disc read failure: try known-good media; do not replace married optical-drive boards blindly. Overheating: check vents/fans and temperature readings; do not disable thermal protection. USB/SD: check free space, supported filesystem and cable; back up before repairs. Network: verify console IP, same LAN, active service and port.");
        }
    }
}
