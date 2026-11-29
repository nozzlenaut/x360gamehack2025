using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using Newtonsoft.Json.Linq;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using X360GameHack.Core.Net;
using X360GameHack.Core.Services;

namespace X360GameHack.UI.Pages
{
    public sealed class BenchHealthPage : BenchPage
    {
        public override string Title=>"Device health";
        public override string Subtitle=>"Read-only temperatures and maintenance history — no fan changes or automated writes to consoles.";
        private readonly XTextBox serial=new XTextBox("Android ADB serial"){Width=Theme.S(260)};
        private readonly List<string> samples=new List<string>();
        private readonly Timer timer=new Timer{Interval=15000};
        private bool reading;
        private static string History=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ConsoleBench","health.csv");
        public BenchHealthPage()
        {
            var x=AddCard("Xbox 360","CPU, GPU, EDRAM and motherboard sensors require XBDM plus JRPC2.xex. Plain XBDM alone cannot read temperatures.");
            Buttons(x,Btn("Connect Xbox",Glyph.Network,()=>Go(typeof(NeighborhoodPage))),Btn("Read temperatures",Glyph.Info,()=>Xbox(true)),Btn("Start 15-second watch",Glyph.Play,()=>{if(!ConsoleService.IsConnected){Dlg.Info("Xbox","Connect through Neighborhood first.");return;}timer.Start();Xbox(true);}),Btn("Stop watch",Glyph.Cancel,()=>timer.Stop()));
            timer.Tick+=(s,e)=>{if(!Visible||!ConsoleService.IsConnected){timer.Stop();Report("Watch stopped; Xbox disconnected or page hidden.");}else Xbox(false);};
            var a=AddCard("Retroid G2 / Android","Battery temperature and sensor information depend on Android's exposed thermal service. Device serial must be explicitly selected.");
            a.Add(serial);
            Buttons(a,Btn("List ADB devices",Glyph.Usb,()=>Adb(false)),Btn("Read battery and thermal sensors",Glyph.Info,()=>Adb(true)));
            var ps=AddCard("PS4 sensors (optional WebRTE)","Only use an already-running compatible sensor service. WebRTE documents support up to firmware 13.00; newer versions are unverified. ConsoleBench never sends a payload or modifies fan settings.");
            var psDevices=new XCombo{Width=Theme.S(300)};ps.Add(psDevices);Action refreshPs=()=>{psDevices.Items.Clear();foreach(var p in AppSettings.Current.FtpProfiles.Where(x=>x.ConsoleType=="PS4"))psDevices.Items.Add(p);if(psDevices.Items.Count>0)psDevices.SelectedIndex=0;};refreshPs();
            Buttons(ps,Btn("Refresh PS4 devices",Glyph.Refresh,refreshPs),Btn("Read sensors",Glyph.Info,()=>{if(reading||!(psDevices.SelectedItem is FtpProfile p)||!IPAddress.TryParse(p.Host,out var ip))return;reading=true;Run(null,"Reading PS4 sensors",async()=>{try{var json=await BenchPs4Remote.Sensors(ip);Report(p.Name+" — "+DateTime.Now.ToString("T")+"\r\n"+json.ToString()+"\r\nRead-only sensor response; values depend on the console service.");}finally{reading=false;}});}));
            var m=AddCard("Other consoles / handhelds","Wii U and Brick Hammer temperatures are not reliably exposed by the shared FTP protocol. PS4 requires a separate compatible sensor service. Manual readings are labeled as such; no invented live sensor values.");
            Buttons(m,Btn("Log a manual temperature",Glyph.Edit,()=>Manual()),Btn("Connection / storage checks",Glyph.Bug,()=>Go(typeof(BenchDiagnosticsPage))),Btn("FTP",Glyph.Globe,()=>Go(typeof(FtpPage))));
            var h=AddCard("Maintenance history","Saved only on this PC. Use identical workload and ambient conditions to compare readings over time.");
            Buttons(h,Btn("View recent readings",Glyph.Library,()=>{Report(File.Exists(History)?string.Join("\r\n",File.ReadLines(History).Reverse().Take(200).Reverse()):"No readings yet.");}),Btn("Export history CSV",Glyph.Save,()=>{if(!File.Exists(History)){Dlg.Info("History","No readings yet.");return;}var p=PickSave("Export maintenance history","consolebench-health.csv","CSV (*.csv)|*.csv");if(p!=null)File.Copy(History,p,true);}));
            ResultCard();
            Disposed+=(s,e)=>timer.Dispose();
        }
        private void Record(string device,string sensor,double value,string source)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(History));
            string line=string.Join(",",ConsoleBenchCore.Csv(DateTimeOffset.Now.ToString("o")),ConsoleBenchCore.Csv(device),ConsoleBenchCore.Csv(sensor),value.ToString(CultureInfo.InvariantCulture),ConsoleBenchCore.Csv(source));
            if(!File.Exists(History))File.WriteAllText(History,"Timestamp,Device,Sensor,Celsius,Source\r\n");
            File.AppendAllText(History,line+"\r\n");
        }
        private async void Xbox(bool notify)
        {
            if(reading)return;
            if(!ConsoleService.IsConnected){if(notify)Dlg.Info("Xbox","Connect through Neighborhood first.");timer.Stop();return;}
            reading=true;
            try{
                string ip=ConsoleService.Ip;
                var values=await ConsoleService.RunAsync(c=>Enum.GetValues(typeof(JrpcSensor)).Cast<JrpcSensor>().ToDictionary(s=>s,s=>ConsoleExtras.Temperature(c,s)));
                foreach(var v in values)Record("Xbox 360 "+ip,v.Key.ToString(),v.Value,"JRPC2");
                Report(DateTime.Now.ToString("T")+" — Xbox 360 "+ip+"\r\n"+string.Join("\r\n",values.Select(v=>v.Key+": "+v.Value+" °C"))+"\r\nWatch: "+(timer.Enabled?"on":"off")+"\r\nTemperatures vary with console model and workload.");
            }catch(Exception e){timer.Stop();Report("Xbox sensor read failed; check JRPC2 and connection.\r\n"+e.Message);}
            finally{reading=false;}
        }
        private void Adb(bool target)
        {
            if(reading)return;
            string id=serial.Text.Trim();
            if(target&&!Regex.IsMatch(id,@"^[A-Za-z0-9_.:\-\[\]]+$")){Dlg.Warn("ADB","List devices and enter one authorized serial.");return;}
            var exe=ToolPath("ADB");if(exe==null)return;
            reading=true;
            Run(null,"Reading Android health",async()=>{
                try{
                    if(!target){Report(await ConsoleBenchCore.Execute(exe,10000,"devices","-l"));return;}
                    string battery=await ConsoleBenchCore.Execute(exe,15000,"-s",id,"shell","dumpsys","battery");
                    string thermal=await ConsoleBenchCore.Execute(exe,20000,"-s",id,"shell","dumpsys","thermalservice");
                    var match=Regex.Match(battery,@"(?m)^\s*temperature:\s*(-?\d+)\s*$");
                    if(battery.StartsWith("Exit code: 0\r\n")&&match.Success&&double.TryParse(match.Groups[1].Value,NumberStyles.Integer,CultureInfo.InvariantCulture,out double raw))
                        Record("Android "+id,"Battery",raw/10,"ADB battery");
                    Report(battery+"\r\n--- Android thermal service (device-dependent) ---\r\n"+thermal);
                }finally{reading=false;}
            });
        }
        private void Manual()
        {
            var dev=Dlg.Input("Device","Device name (e.g. PS4 Slim or Brick 1)","");if(string.IsNullOrWhiteSpace(dev))return;
            var sensor=Dlg.Input("Sensor","Where was it measured? (e.g. external case)","");if(string.IsNullOrWhiteSpace(sensor))return;
            var temp=Dlg.Input("Temperature","Enter degrees Celsius, measured rather than guessed.","");
            if(!double.TryParse(temp,NumberStyles.Float,CultureInfo.CurrentCulture,out double v)||double.IsNaN(v)||double.IsInfinity(v)||v< -50||v>150){Dlg.Warn("Temperature","Enter a valid measured value in °C.");return;}
            Record(dev,sensor,v,"Manual");Report("Saved manual reading: "+dev+" — "+sensor+" "+v+" °C.");
        }
        public override void OnDeactivated()=>timer.Stop();
    }
}
