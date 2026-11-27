using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using X360GameHack.Core.Services;

namespace X360GameHack.UI.Pages
{
    public sealed class BenchRequirementsPage : BenchPage
    {
        public override string Title=>"Requirements";
        public override string Subtitle=>"Install only what you need. Official, pinned Windows x64 downloads; SHA-256 checked before extraction.";
        private readonly Dictionary<string,TextBlock> labels=new Dictionary<string,TextBlock>();
        private bool busy;
        private Dictionary<string,string> Map
        {
            get {return AppSettings.Current.BenchTools??(AppSettings.Current.BenchTools=new Dictionary<string,string>());}
        }
        public BenchRequirementsPage()
        {
            var intro=AddCard("Recommended setup","PS4 and Retroid G2 are the only devices that need these optional Windows engines. Xbox tools, shared FTP, basic inspection, library and diagnostics are native or inherited.");
            Buttons(intro,Btn("Install missing recommended tools",Glyph.Download,()=>InstallPackages(BenchRequirements.Packages.Where(p=>p.Programs.Keys.Any(k=>!Ready(k))).ToArray())),
                Btn("Refresh status",Glyph.Refresh,RefreshStatus));
            foreach(var package in BenchRequirements.Packages)
            {
                var p=package;
                var c=AddCard(p.Name,p.Version+" | "+(p.Size/1024d/1024).ToString("0.0")+" MiB | portable x64 release");
                foreach(var key in p.Programs.Keys)
                {
                    labels[key]=Note(c,key);
                    string name=key;
                    Buttons(c,Btn("Locate "+name,Glyph.Document,()=>Locate(name)),Btn("Forget path",Glyph.Clear,()=>{if(!busy){Map.Remove(name);AppSettings.Save();RefreshStatus();}}));
                }
                Buttons(c,Btn("Install / repair bundle",Glyph.Download,()=>InstallPackages(new[]{p})),Btn("Official download",Glyph.Globe,()=>Process.Start(new ProcessStartInfo(p.Url){UseShellExecute=true})));
            }
            var extras=AddCard("Optional tools — not installed automatically","Choose only if you need PC emulation or format conversion. Locate existing executables below; no emulator or firmware is required to manage your consoles.");
            foreach(var name in new[]{"wit","chdman","DolphinTool","Dolphin","Cemu","RetroArch","shadPS4","Switch Library Manager","RPCS3","PCSX2","PPSSPP","OPL Manager"})
            {
                string n=name;labels[n]=Note(extras,n);Buttons(extras,Btn("Locate "+n,Glyph.Document,()=>Locate(n)));
            }
            var help=AddCard("Console-side requirements");
            Note(help,"Xbox 360: XBDM plugin for Neighborhood and Peek Poker; JRPC2 for temperatures; Aurora FTP for ordinary transfers. PS4: supported console-side FTP server for transfers. Android: enable USB or wireless debugging and authorize the PC. Wii U: compatible homebrew for game/save dumps or FTP. Brick Hammer: SD card reader or supported network file server. None of these console-side requirements are installed by the PC setup.");
            ResultCard("Install log");RefreshStatus();
        }
        public override void OnActivated()=>RefreshStatus();
        private bool Ready(string key)=>Map.TryGetValue(key,out string p)&&File.Exists(p);
        private void RefreshStatus()
        {
            foreach(var item in labels)
                item.Value.Text=item.Key+": "+(Ready(item.Key)?"Configured — "+Map[item.Key]:"Not configured");
        }
        private void Locate(string key)
        {
            if(busy)return;
            var p=PickFile("Locate trusted "+key+" executable","Programs (*.exe)|*.exe");if(p==null)return;
            Map[key]=p;AppSettings.Save();RefreshStatus();
        }
        private void InstallPackages(BenchRequirements.Package[] packages)
        {
            if(busy)return;
            if(packages.Length==0){Report("All recommended tools are configured.");return;}
            if(!Dlg.Confirm("Install optional tools","Download "+string.Join(", ",packages.Select(p=>p.Name))+" ("+(packages.Sum(p=>p.Size)/1024d/1024).ToString("0.0")+" MiB) from their official releases? Files are verified and extracted under your local ConsoleBench folder. Nothing is launched.","Install"))return;
            busy=true;
            Run(null,"Installing optional requirements",async()=>{
                var log=new List<string>();
                try {
                    foreach(var package in packages)
                    {
                        try {
                            Status.Say("Downloading and checking "+package.Name);
                            var found=await BenchRequirements.Install(package);
                            foreach(var item in found)Map[item.Key]=item.Value;
                            AppSettings.Save();log.Add(package.Name+": installed and configured.");
                        } catch(Exception ex){log.Add(package.Name+": FAILED — "+ex.Message);}
                        Report(string.Join("\r\n",log));RefreshStatus();
                    }
                } finally {busy=false;}
            });
        }
    }
}
