using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Threading.Tasks;

namespace X360GameHack.Core.Services
{
    public static class BenchRequirements
    {
        public sealed class Package
        {
            public string Name, Version, Url, Sha, Folder;
            public long Size;
            public Dictionary<string,string[]> Programs;
        }
        public static readonly Package[] Packages = {
            new Package { Name="OrbisPkgTool",Version="1.0.0",Folder="orbis-1.0.0",Size=80995822,
                Url="https://github.com/pearlxcore/OrbisPkgTool/releases/download/v1.0.0/OrbisPkgTool-v1.0.0-win-x64.zip",
                Sha="c19fb3905aecea32bca41cd13d5eba1172b82056af5dcd69fcfecbf866bc8d63",
                Programs=new Dictionary<string,string[]> {{"OrbisPkgTool",new[]{"OrbisPkgTool.exe"}}}},
            new Package { Name="PS4 PKG Tool",Version="1.9.2",Folder="ps4pkg-1.9.2",Size=52033852,
                Url="https://github.com/pearlxcore/PS4PKGTool/releases/download/v1.9.2/PS4-PKG-Tool-v1.9.2.zip",
                Sha="73ba15b25d98f13fade34f428ef5ca6862e4161f9d56f30dca7e1d0bc7c6179d",
                Programs=new Dictionary<string,string[]> {{"PS4 PKG Tool",new[]{"PS4PKGTool.exe","PS4 PKG Tool.exe","PS4-PKG-Tool.exe"}}}},
            new Package { Name="scrcpy + ADB",Version="5.0.1",Folder="scrcpy-5.0.1",Size=11264634,
                Url="https://github.com/Genymobile/scrcpy/releases/download/v5.0.1/scrcpy-win64-v5.0.1.zip",
                Sha="b12a2c4ee8be317422451fc7dcf8ee20a71b5ea7ef9ad73ddd825a25316227a5",
                Programs=new Dictionary<string,string[]> {{"ADB",new[]{"adb.exe"}},{"scrcpy",new[]{"scrcpy.exe"}}}}
        };
        public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ConsoleBench","Tools");
        public static bool HasInstaller(string name) => Packages.Any(p=>p.Programs.ContainsKey(name));
        private static string[] Names(string name) => Packages.SelectMany(p=>p.Programs).Where(x=>x.Key==name).SelectMany(x=>x.Value).DefaultIfEmpty(name+".exe").ToArray();
        public static string FindOnPath(string name)
        {
            // Only explicit absolute PATH directories; never implicitly search the current directory.
            foreach(var part in (Environment.GetEnvironmentVariable("PATH")??"").Split(';'))
            {
                try {
                    string dir=part.Trim().Trim('"');if(!Path.IsPathRooted(dir))continue;
                    foreach(var n in Names(name)){string p=Path.Combine(dir,n);if(File.Exists(p))return Path.GetFullPath(p);}
                }catch(ArgumentException){}catch(NotSupportedException){}
            }
            return null;
        }
        public static Dictionary<string,string> FindPrograms(Package package,string dir)
        {
            var map=new Dictionary<string,string>();
            foreach(var p in package.Programs)
            {
                var files=Directory.GetFiles(dir,"*.exe",SearchOption.AllDirectories);
                var matches=files.Where(x=>p.Value.Contains(Path.GetFileName(x),StringComparer.OrdinalIgnoreCase)).ToArray();
                if(matches.Length!=1)throw new InvalidDataException("Expected exactly one executable for "+p.Key+"; found "+matches.Length+".");
                map[p.Key]=matches[0];
            }
            return map;
        }
        public static async Task<Dictionary<string,string>> Install(Package package)
        {
            if(!Environment.Is64BitOperatingSystem)throw new PlatformNotSupportedException("This installer provides Windows x64 packages only.");
            Directory.CreateDirectory(Root);
            string stage=Path.Combine(Root,"stage-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            string archive=Path.Combine(stage,"download.zip"), extract=Path.Combine(stage,"files");
            try
            {
                using(var client=new WebClient())
                {
                    client.Headers[HttpRequestHeader.UserAgent]="ConsoleBench";
                    await client.DownloadFileTaskAsync(new Uri(package.Url),archive);
                }
                return await Task.Run(()=>{
                    if(new FileInfo(archive).Length!=package.Size || !string.Equals(ConsoleBenchCore.Sha256(archive),package.Sha,StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Download size or SHA-256 mismatch. Nothing installed.");
                    Directory.CreateDirectory(extract);
                    string prefix=Path.GetFullPath(extract)+Path.DirectorySeparatorChar;
                    long total=0;
                    using(var stream=File.OpenRead(archive))
                    using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))
                    {
                        if(zip.Entries.Count>20000)throw new InvalidDataException("Too many archive entries.");
                        foreach(var entry in zip.Entries)
                        {
                            string relative=entry.FullName.Replace('/','\\');
                            if(relative.Contains(":")||Path.IsPathRooted(relative))throw new InvalidDataException("Unsafe archive path.");
                            string dest=Path.GetFullPath(Path.Combine(extract,relative));
                            if(!dest.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Unsafe archive path.");
                            total=checked(total+entry.Length);if(total>2L*1024*1024*1024)throw new InvalidDataException("Archive exceeds unpacked size limit.");
                            if(entry.Name.Length==0){Directory.CreateDirectory(dest);continue;}
                            Directory.CreateDirectory(Path.GetDirectoryName(dest));
                            using(var input=entry.Open())
                            using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(output);
                        }
                    }
                    var found=FindPrograms(package,extract);
                    string final=Path.Combine(Root,package.Folder+"-"+Guid.NewGuid().ToString("N"));
                    Directory.Move(extract,final);
                    return found.ToDictionary(x=>x.Key,x=>Path.Combine(final,x.Value.Substring(prefix.Length)));
                });
            }
            finally { try{Directory.Delete(stage,true);}catch{} }
        }
        public static string BackupFolder(string source,string parent)
        {
            string src=Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            string dst=Path.GetFullPath(Path.Combine(parent,"Brick-backup-"+Guid.NewGuid().ToString("N")))+Path.DirectorySeparatorChar;
            if(dst.StartsWith(src,StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a destination outside the source folder.");
            if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0)throw new IOException("Source is a reparse point.");
            Directory.CreateDirectory(dst);
            var stack=new Stack<string>();stack.Push(src);
            int copied=0,skipped=0;long bytes=0;
            while(stack.Count>0)
            {
                string current=stack.Pop();
                foreach(string sub in Directory.GetDirectories(current))
                {
                    if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)!=0){skipped++;continue;}
                    Directory.CreateDirectory(Path.Combine(dst,sub.Substring(src.Length)));stack.Push(sub);
                }
                foreach(string file in Directory.GetFiles(current))
                {
                    if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0){skipped++;continue;}
                    string outFile=Path.Combine(dst,file.Substring(src.Length));
                    File.Copy(file,outFile,false);bytes+=new FileInfo(outFile).Length;copied++;
                }
            }
            return "Copied "+copied+" files ("+bytes.ToString("N0")+" bytes); skipped "+skipped+" reparse points.\r\n"+dst+"\r\nSource not modified. This is a file backup, not a raw SD image.";
        }
    }
}
