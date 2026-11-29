using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using X360GameHack.Core.Net;

namespace X360GameHack.Core.Services
{
    public static class BenchLibraryServices
    {
        public sealed class PackageInfo
        {
            public string Path, ContentId, TitleId, Category;
        }
        private static uint BE(byte[] b,int i)=>(uint)b[i]<<24|(uint)b[i+1]<<16|(uint)b[i+2]<<8|b[i+3];
        public static PackageInfo Package(string path)
        {
            var b=new byte[0x7c];using(var s=File.OpenRead(path)){int at=0,n;while(at<b.Length&&(n=s.Read(b,at,b.Length-at))>0)at+=n;if(at!=b.Length)throw new InvalidDataException("Truncated package header.");}
            if(BE(b,0)!=0x7f434e54)throw new InvalidDataException("Not a PS4 package.");
            string id=Encoding.ASCII.GetString(b,0x40,0x24).TrimEnd('\0',' ');
            var match=Regex.Match(id,@"^[A-Z]{2}\d{4}-([A-Z]{4}\d{5})_\d{2}-[A-Z0-9_]{16}$");
            if(!match.Success)throw new InvalidDataException("Invalid content ID.");
            uint type=BE(b,0x74),flags=BE(b,0x78);
            string category=type==0x1a?((flags&0x40100000)!=0?"Update":(flags&0x06400000)!=0?"Other app":"Base candidate"):type==0x1e?"Delta update":type==0x1c?"DLC (no data)":type==0x1b?"Add-on / theme":"Unknown";
            return new PackageInfo{Path=path,ContentId=id,TitleId=match.Groups[1].Value,Category=category};
        }
        public static string MatchPackages(IEnumerable<string> paths)
        {
            var list=new List<PackageInfo>();var issues=new List<string>();
            foreach(var p in paths.Distinct(StringComparer.OrdinalIgnoreCase))try{list.Add(Package(p));}catch(Exception e){issues.Add(p+": "+e.Message);}
            var b=new StringBuilder("Header-based candidates only — not version, license or compatibility verification.\r\n");
            foreach(var g in list.GroupBy(x=>x.TitleId).OrderBy(x=>x.Key))
            {
                var bases=g.Where(x=>x.Category=="Base candidate").ToArray();
                b.AppendLine("\r\n"+g.Key+" | "+(bases.Length==1?"One base candidate":bases.Length==0?"No base found":"Multiple bases; choose manually"));
                foreach(var x in g.OrderBy(x=>x.Category).ThenBy(x=>x.Path))
                {
                    string match=bases.Length==1&&x.Category=="Update"?(bases[0].ContentId==x.ContentId?" [matching content ID]":" [title match only; verify region/edition]"):"";
                    b.AppendLine("  "+x.Category+match+" | "+x.ContentId+" | "+x.Path);
                }
            }
            b.AppendLine("\r\nUnreadable / unsupported: "+issues.Count);foreach(var e in issues.Take(100))b.AppendLine(e);return b.ToString();
        }
        public sealed class RemoteRow
        {
            public string Device, Type, Path;
            public long Bytes;
            public bool Directory;
        }
        public static async Task<List<RemoteRow>> RemoteInventory(FtpProfile p,CancellationToken ct,List<string> warnings)
        {
            if(string.IsNullOrWhiteSpace(p.GamesPath)||!p.GamesPath.StartsWith("/")||p.GamesPath=="/"||p.GamesPath.Split('/').Any(x=>x=="."||x==".."))throw new InvalidOperationException("Set a specific games directory in Network first; root scans are disabled.");
            var ftp=new FtpService(p);var pending=new Queue<Tuple<string,int>>();pending.Enqueue(Tuple.Create(p.GamesPath.TrimEnd('/'),0));
            var seen=new HashSet<string>(StringComparer.Ordinal);var result=new List<RemoteRow>();int dirs=0;
            while(pending.Count>0)
            {
                ct.ThrowIfCancellationRequested();
                var current=pending.Dequeue();if(!seen.Add(current.Item1))continue;
                if(++dirs>2000){warnings.Add("Stopped at 2,000 directories.");break;}
                List<RemoteItem> items;
                try{items=await ftp.ListAsync(current.Item1,ct);}catch(OperationCanceledException){throw;}catch(Exception e){warnings.Add(current.Item1+": "+e.Message);if(dirs==1)throw;continue;}
                foreach(var x in items)
                {
                    if(string.IsNullOrWhiteSpace(x.Name)||x.Name=="."||x.Name==".."||x.Name.Contains("/")||x.Name.Contains("\\")||x.Name.Any(char.IsControl))continue;
                    var path=FtpService.Combine(current.Item1,x.Name);
                    // Include immediate game folders plus recognized backup files; avoid every asset inside extracted games.
                    bool known=ConsoleBenchCore.AllFormats.Split(' ').Contains(System.IO.Path.GetExtension(x.Name),StringComparer.OrdinalIgnoreCase);
                    if(x.IsDirectory&&current.Item2==0||!x.IsDirectory&&known)result.Add(new RemoteRow{Device=p.Name,Type=p.ConsoleType,Path=path,Bytes=x.Size,Directory=x.IsDirectory});
                    if(result.Count>=50000){warnings.Add("Stopped at 50,000 entries.");return result;}
                    if(x.IsDirectory&&current.Item2<3)pending.Enqueue(Tuple.Create(path,current.Item2+1));
                    else if(x.IsDirectory)warnings.Add("Depth limit: "+path);
                }
            }
            return result;
        }
        public static string Recommend(string target,string source)
        {
            string e=Path.GetExtension(source).ToLowerInvariant();
            switch(target)
            {
                case "PS4":return e==".pkg"?"PKG: inspect/validate; use compatible Remote Package Installer or USB.":"PS4 uses compatible PKG packages. Prepared Image0 dumps can be built via the experimental PS4 tool; other console images cannot be converted to PS4 games.";
                case "Xbox 360":return e==".iso"||e==".xiso"?"Use Xbox ISO/GOD tools for a verified Xbox disc image. Extracted folders or GOD suit Aurora; original Xbox compatibility varies.":"Use Xbox-specific extracted folders, GOD or supported STFS packages; check title compatibility.";
                case "Wii U (native)":return "Use a valid Wii U installable WUP folder with the appropriate console-side installer. Extracted code/content/meta and Cemu WUA are PC-oriented; never treat them as interchangeable.";
                case "Wii (vWii)":return e==".iso"?"For a Wii ISO, convert to split WBFS for FAT32 and a vWii loader.":e==".wbfs"?"WBFS is suitable for compatible vWii loaders; check split parts and drive.":"Use Wii WBFS for compatible vWii loaders; RVZ is for Dolphin and must be restored to ISO first.";
                case "GameCube (Nintendont)":return "Use raw GameCube ISO as games/ID [ID]/game.iso (disc2.iso for second disc); RVZ is for Dolphin only.";
                case "Retroid / Android":return e==".cue"||e==".iso"||e==".chd"?"CHD for compatible CD/DVD emulators; check system and emulator support before converting. Dolphin supports RVZ.":"Keep original ROM format or use only compression supported by the selected emulator.";
                case "TrimUI Brick Hammer":return e==".cue"||e==".chd"?"CHD can save space for supported CD cores; verify firmware/core compatibility.":"Use ROM format supported by installed core; preserve saves separately. ZIP support varies.";
                default:return "Use native format for your console and verify compatibility; no universal conversion.";
            }
        }
    }
}
