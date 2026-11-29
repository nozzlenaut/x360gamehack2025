using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace X360GameHack.Core.Services
{
    public static class ConsoleBenchCore
    {
        public sealed class Entry
        {
            public string Path, Format, Id, Detail;
            public long Bytes;
        }
        public static readonly string AllFormats = ".pkg .sfo .iso .xiso .xex .xbe .nsp .nsz .xci .xcz .nro .apk .apks .wud .wux .wua .wbfs .rvz .gcz .chd .cso .zso .cue .bin .gba .gb .gbc .nds .3ds .cia .nes .sfc .smc .n64 .z64 .v64 .zip .7z .sav .srm .m3u";
        public static Entry Inspect(string path)
        {
            var info = new FileInfo(path);
            var e = new Entry { Path = info.FullName, Format = info.Extension.ToLowerInvariant(), Bytes = info.Length, Id = "", Detail = "File metadata only" };
            if (e.Format == ".pkg")
            {
                using (var f = File.OpenRead(path))
                {
                    var h = new byte[0x64];
                    int got = 0, n;
                    while (got < h.Length && (n = f.Read(h, got, h.Length - got)) > 0) got += n;
                    if (got < 4) { e.Detail = "Truncated PKG"; return e; }
                    if (h[0] == 0x7f && h[1] == 0x43 && h[2] == 0x4e && h[3] == 0x54)
                    {
                        e.Format = "PS4 PKG";
                        if (got < h.Length) { e.Detail = "Truncated PS4 header"; return e; }
                        e.Id = Encoding.ASCII.GetString(h, 0x40, 0x24).TrimEnd('\0', ' ');
                        e.Detail = Regex.IsMatch(e.Id, @"^[A-Z]{2}\d{4}-[A-Z]{4}\d{5}_\d{2}-[A-Z0-9_]{16}$") ? "PS4 header / content ID (not signature verified)" : "PS4 header; unusual content ID";
                    }
                    else if (h[0] == 0x7f && h[1] == 0x50 && h[2] == 0x4b && h[3] == 0x47)
                    { e.Format = "PS3/PSP/Vita PKG"; e.Detail = "Package family magic only"; }
                    else e.Detail = "Unrecognized PKG magic";
                }
            }
            else if (e.Format == ".sfo")
            {
                var fields = ReadSfo(path);
                e.Id = fields.ContainsKey("TITLE_ID") ? fields["TITLE_ID"] : "";
                e.Detail = string.Join(" | ", new[] { "TITLE", "APP_VER", "VERSION", "CATEGORY", "CONTENT_ID" }.Where(fields.ContainsKey).Select(k => k + ": " + fields[k]));
            }
            else if (new[] { ".nsp", ".nsz", ".xci", ".xcz" }.Contains(e.Format))
            {
                var m = Regex.Match(info.Name, @"(?i)\[([0-9a-f]{16})\]");
                if (m.Success) { e.Id = m.Groups[1].Value.ToUpperInvariant(); e.Detail = "Title ID from filename only"; }
            }
            return e;
        }
        public static Dictionary<string, string> ReadSfo(string path)
        {
            var info = new FileInfo(path);
            if (info.Length < 20 || info.Length > 16 * 1024 * 1024) throw new InvalidDataException("Invalid SFO size.");
            var b = File.ReadAllBytes(path);
            if (b[0] != 0 || b[1] != 0x50 || b[2] != 0x53 || b[3] != 0x46) throw new InvalidDataException("Invalid PARAM.SFO magic.");
            uint keys = BitConverter.ToUInt32(b, 8), data = BitConverter.ToUInt32(b, 12), count = BitConverter.ToUInt32(b, 16);
            if (count > 4096 || 20L + count * 16L > keys || keys > data || data > b.Length) throw new InvalidDataException("Invalid SFO table.");
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
            {
                int at = 20 + i * 16;
                long k = (long)keys + BitConverter.ToUInt16(b, at);
                ushort type = BitConverter.ToUInt16(b, at + 2);
                uint len = BitConverter.ToUInt32(b, at + 4), max = BitConverter.ToUInt32(b, at + 8);
                long v = (long)data + BitConverter.ToUInt32(b, at + 12);
                if (k >= data || v + max > b.Length || len > max) throw new InvalidDataException("SFO entry out of bounds.");
                int ke = (int)k; while (ke < data && b[ke] != 0) ke++;
                if (ke == data) throw new InvalidDataException("Unterminated SFO key.");
                string key = Encoding.ASCII.GetString(b, (int)k, ke - (int)k);
                if (type == 0x0204 || type == 0x0004) result[key] = Encoding.UTF8.GetString(b, (int)v, (int)len).TrimEnd('\0');
                else if (type == 0x0404 && len == 4) result[key] = BitConverter.ToUInt32(b, (int)v).ToString(CultureInfo.InvariantCulture);
            }
            return result;
        }
        public static List<Entry> Scan(string root, string formats, List<string> warnings)
        {
            var allowed = new HashSet<string>(formats.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
            var pending = new Stack<string>(); pending.Push(root);
            var result = new List<Entry>();
            while (pending.Count > 0)
            {
                string dir = pending.Pop();
                try
                {
                    foreach (var child in Directory.GetDirectories(dir))
                        if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) == 0) pending.Push(child);
                    foreach (var f in Directory.GetFiles(dir))
                    {
                        if (!allowed.Contains(System.IO.Path.GetExtension(f))) continue;
                        try { result.Add(Inspect(f)); }
                        catch (Exception ex) { warnings.Add(f + ": " + ex.Message); }
                        if (result.Count >= 100000) { warnings.Add("Stopped at 100,000 matching files."); return result; }
                    }
                }
                catch (Exception ex) { warnings.Add(dir + ": " + ex.Message); }
            }
            return result;
        }
        public static string Sha256(string path)
        {
            using (var f = File.OpenRead(path))
            using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        }
        public static string Csv(string s)
        {
            s = s ?? "";
            if (s.Length > 0 && "=+-@\t\r\n".IndexOf(s[0]) >= 0) s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
        // Windows CRT argument quoting; no shell or command interpreter.
        public static string Quote(string s)
        {
            var b = new StringBuilder("\""); int slashes = 0;
            foreach (char c in s)
            {
                if (c == '\\') { slashes++; continue; }
                if (c == '"') b.Append('\\', slashes * 2 + 1);
                else b.Append('\\', slashes);
                slashes = 0; b.Append(c);
            }
            b.Append('\\', slashes * 2); return b.Append('"').ToString();
        }
        public static async Task<string> Execute(string exe, int timeoutMs, params string[] args)
        {
            var si = new ProcessStartInfo(exe, string.Join(" ", args.Select(Quote))) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Path.GetDirectoryName(exe) };
            using (var proc = Process.Start(si))
            {
                var stdout = proc.StandardOutput.ReadToEndAsync();
                var stderr = proc.StandardError.ReadToEndAsync();
                var exited = Task.Run(() => proc.WaitForExit(timeoutMs));
                if (!await exited) { try { proc.Kill(); } catch (InvalidOperationException) { } throw new TimeoutException("Tool timed out; check the device connection and retry."); }
                var streams = Task.WhenAll(stdout, stderr);
                if (await Task.WhenAny(streams, Task.Delay(5000)) != streams) throw new TimeoutException("Tool output did not close.");
                return "Exit code: " + proc.ExitCode + Environment.NewLine + stdout.Result + Environment.NewLine + stderr.Result;
            }
        }
        public static int SelfTest()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ConsoleBench-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string p = Path.Combine(dir, "test.pkg"); var b = new byte[100];
                b[0] = 0x7f; b[1] = 0x43; b[2] = 0x4e; b[3] = 0x54;
                string id = "UP0000-CUSA12345_00-ABCDEFGHIJKLMNOP";
                Encoding.ASCII.GetBytes(id).CopyTo(b, 64); File.WriteAllBytes(p, b);
                var e = Inspect(p);
                if (e.Id != id || e.Format != "PS4 PKG") return 1;
                File.WriteAllBytes(p, new byte[] { 0x7f, 0x43, 0x4e, 0x54 });
                if (!Inspect(p).Detail.Contains("Truncated")) return 2;
                string t = Path.Combine(dir, "test.gba"); File.WriteAllText(t, "abc", new UTF8Encoding(false));
                if (Sha256(t) != "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad") return 3;
                if (Scan(dir, ".pkg .gba", new List<string>()).Count != 2 || Csv("=1") != "\"'=1\"") return 4;
                if (Quote("a b") != "\"a b\"" || Quote("a\\") != "\"a\\\\\"") return 5;
                string sfo = Path.Combine(dir, "param.sfo"); b = new byte[56]; b[1]=0x50; b[2]=0x53; b[3]=0x46;
                BitConverter.GetBytes(36u).CopyTo(b,8); BitConverter.GetBytes(48u).CopyTo(b,12); BitConverter.GetBytes(1u).CopyTo(b,16);
                BitConverter.GetBytes((ushort)0x0204).CopyTo(b,22); BitConverter.GetBytes(5u).CopyTo(b,24); BitConverter.GetBytes(8u).CopyTo(b,28);
                Encoding.ASCII.GetBytes("TITLE\0").CopyTo(b,36); Encoding.ASCII.GetBytes("Test\0").CopyTo(b,48); File.WriteAllBytes(sfo,b);
                if (ReadSfo(sfo)["TITLE"] != "Test") return 6;
                b[32]=255; File.WriteAllBytes(sfo,b); try { ReadSfo(sfo); return 7; } catch (InvalidDataException) { }
                var gc=new byte[0x60];Encoding.ASCII.GetBytes("GALE01").CopyTo(gc,0);gc[0x1c]=0xc2;gc[0x1d]=0x33;gc[0x1e]=0x9f;gc[0x1f]=0x3d;
                string iso=Path.Combine(dir,"game.iso");File.WriteAllBytes(iso,gc);
                var nd=NintendoDisc.Read(iso);if(nd.IsWii||nd.Id!="GALE01"||!NintendoDisc.Destination(dir,nd).EndsWith("game.iso"))return 8;
                gc[6]=1;File.WriteAllBytes(iso,gc);nd=NintendoDisc.Read(iso);if(!NintendoDisc.Destination(dir,nd).EndsWith("disc2.iso"))return 9;
                NintendoDisc.CopyNew(iso,NintendoDisc.Destination(dir,nd));try{NintendoDisc.CopyNew(iso,NintendoDisc.Destination(dir,nd));return 10;}catch(IOException){}
                b=new byte[0x7c];b[0]=0x7f;b[1]=0x43;b[2]=0x4e;b[3]=0x54;Encoding.ASCII.GetBytes(id).CopyTo(b,0x40);b[0x77]=0x1a;File.WriteAllBytes(p,b);
                if(BenchLibraryServices.Package(p).Category!="Base candidate")return 11;
                b[0x78]=0x40;File.WriteAllBytes(p,b);if(BenchLibraryServices.Package(p).Category!="Update")return 12;
                if(!BenchLibraryServices.Recommend("GameCube (Nintendont)","a.rvz").Contains("game.iso"))return 13;
                return 0;
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
