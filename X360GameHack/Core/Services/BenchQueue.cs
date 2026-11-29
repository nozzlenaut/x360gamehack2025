using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace X360GameHack.Core.Services
{
    public static class BenchQueue
    {
        public sealed class Job
        {
            public string Id=Guid.NewGuid().ToString("N"), Label, Tool, State="Queued", Result="";
            public string[][] Steps;
            public string Expected;
        }
        private static string FilePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ConsoleBench","queue.json");
        private static List<Job> jobs;
        public static bool Running {get;private set;}
        public static bool Paused {get;private set;}=true;
        public static string LoadError {get;private set;}="";
        public static IReadOnlyList<Job> Jobs {get{Load();return jobs;}}
        public static event Action Changed;
        private static void Load()
        {
            if(jobs!=null)return;
            jobs=new List<Job>();
            try{if(File.Exists(FilePath)){if(new FileInfo(FilePath).Length>32*1024*1024)throw new IOException("Queue file too large.");jobs=JsonConvert.DeserializeObject<List<Job>>(File.ReadAllText(FilePath))??new List<Job>();}
                jobs=jobs.Where(x=>x!=null).ToList();
                foreach(var j in jobs.Where(x=>x.State=="Running")){j.State="Interrupted";j.Result="Application closed during this job. Inspect partial output; create a new job to retry.";}
            }catch(Exception e){LoadError=e.Message;}
        }
        private static void Save()
        {
            if(LoadError.Length>0)throw new IOException("Queue could not be loaded: "+LoadError);
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            string tmp=FilePath+".tmp";File.WriteAllText(tmp,JsonConvert.SerializeObject(jobs,Formatting.Indented));
            if(File.Exists(FilePath))File.Replace(tmp,FilePath,null);else File.Move(tmp,FilePath);
        }
        private static void Signal(){Changed?.Invoke();}
        public static void Add(IEnumerable<Job> items){Load();var batch=items.ToList();if(jobs.Count+batch.Count>2000)throw new IOException("Queue limit 2,000 jobs; clear completed entries.");jobs.AddRange(batch);try{Save();}catch{jobs.RemoveRange(jobs.Count-batch.Count,batch.Count);throw;}Signal();}
        public static void Pause(){Paused=true;Signal();}
        public static void ClearFinished(){Load();if(Running)throw new InvalidOperationException("Pause and wait for the current job.");jobs.RemoveAll(x=>x.State!="Queued");Save();Signal();}
        public static void Remove(string id){Load();var j=jobs.FirstOrDefault(x=>x.Id==id);if(j==null||j.State=="Running")return;jobs.Remove(j);Save();Signal();}
        public static async Task Start()
        {
            Load();if(LoadError.Length>0)throw new IOException(LoadError);if(Running)return;
            Running=true;Paused=false;Signal();
            try{
                while(!Paused)
                {
                    var j=jobs.FirstOrDefault(x=>x.State=="Queued");if(j==null)break;
                    j.State="Running";j.Result="";Save();Signal();
                    try{
                        if(!new[]{"OrbisPkgTool","DolphinTool","chdman","wit"}.Contains(j.Tool)||AppSettings.Current.BenchTools==null||!AppSettings.Current.BenchTools.TryGetValue(j.Tool,out string exe)||!File.Exists(exe))throw new IOException("Configured conversion engine missing: "+j.Tool);
                        if(j.Steps==null||j.Steps.Length==0||j.Steps.Length>4)throw new IOException("Invalid job.");
                        if(!string.IsNullOrEmpty(j.Expected)&&(File.Exists(j.Expected)||Directory.Exists(j.Expected)))throw new IOException("Output already exists; refusing overwrite.");
                        foreach(var args in j.Steps)
                        {
                            if(args==null||args.Length==0||!Allowed(j.Tool,args[0]))throw new IOException("Unsupported queue operation.");
                            string text=await ConsoleBenchCore.Execute(exe,7200000,args);
                            j.Result+=(text.Length>30000?text.Substring(0,30000)+"\r\n[truncated]":text)+"\r\n";
                            if(!text.StartsWith("Exit code: 0"+Environment.NewLine,StringComparison.Ordinal))throw new IOException("Engine returned nonzero exit code.");
                        }
                        if(!string.IsNullOrEmpty(j.Expected)&&!File.Exists(j.Expected)&&!Directory.Exists(j.Expected))throw new IOException("Expected output not found.");
                        j.State="Completed";
                    }catch(Exception ex){j.State="Failed";j.Result+="\r\n"+ex.Message;}
                    Save();Signal();
                }
            }finally{Running=false;Paused=true;Signal();}
        }
        private static bool Allowed(string tool,string cmd)
        {
            switch(tool){case "OrbisPkgTool":return new[]{"info","list","validate","verify","extract","gp4gen","build","merge","repack"}.Contains(cmd);
                case "chdman":return new[]{"createdvd","createcd","verify","extractdvd"}.Contains(cmd);
                case "DolphinTool":return new[]{"convert","verify"}.Contains(cmd);
                case "wit":return cmd=="copy";default:return false;}
        }
    }
}
