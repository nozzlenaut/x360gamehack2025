using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;

namespace X360GameHack.Core.Services
{
    public static class BenchFolderTools
    {
        public static string WiiUReport(string root)
        {
            var b=new StringBuilder(root+"\r\n");
            bool extracted=new[]{"code","content","meta"}.All(x=>Directory.Exists(Path.Combine(root,x)));
            var files=Directory.GetFiles(root);
            bool wup=files.Any(x=>Path.GetExtension(x).Equals(".app",StringComparison.OrdinalIgnoreCase))&&files.Any(x=>Path.GetExtension(x).Equals(".tmd",StringComparison.OrdinalIgnoreCase));
            b.AppendLine(extracted?"Extracted Wii U code/content/meta layout":wup?"Possible WUP installation layout (not validated)":"Unrecognized or incomplete Wii U folder");
            string meta=Path.Combine(root,"meta","meta.xml");
            if(File.Exists(meta)){
                var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1024*1024};
                var doc=new XmlDocument{XmlResolver=null};
                using(var reader=XmlReader.Create(meta,settings))doc.Load(reader);
                foreach(var key in new[]{"longname_en","shortname_en","title_id","title_version","product_code","region"})
                {var n=doc.DocumentElement?.SelectSingleNode(key);if(n!=null)b.AppendLine(key+": "+n.InnerText);}
            }
            b.AppendLine("Top-level files: "+files.Length);b.AppendLine("Inspection only; no package installation or integrity guarantee.");return b.ToString();
        }
        public static string Compare(string source,string target,bool copy)
        {
            string a=Path.GetFullPath(source).TrimEnd('\\')+"\\", b=Path.GetFullPath(target).TrimEnd('\\')+"\\";
            if(a.StartsWith(b,StringComparison.OrdinalIgnoreCase)||b.StartsWith(a,StringComparison.OrdinalIgnoreCase))throw new IOException("Choose two separate, non-nested folders.");
            foreach(var root in new[]{a,b})for(var d=new DirectoryInfo(root);d!=null;d=d.Parent)if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Reparse point in selected folder.");
            var stack=new Stack<string>();stack.Push(a);int same=0,missing=0,different=0,copied=0,skipped=0;var log=new StringBuilder();
            while(stack.Count>0){
                var dir=stack.Pop();
                foreach(var sub in Directory.GetDirectories(dir)){if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)!=0){skipped++;continue;}stack.Push(sub);}
                foreach(var file in Directory.GetFiles(dir)){
                    if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0){skipped++;continue;}
                    string rel=file.Substring(a.Length),dest=Path.Combine(b,rel);
                    for(var d=new DirectoryInfo(Path.GetDirectoryName(dest));d!=null&&d.FullName.StartsWith(b.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);d=d.Parent)
                        if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Destination contains reparse point: "+d.FullName);
                    if(File.Exists(dest)){
                        if((File.GetAttributes(dest)&FileAttributes.ReparsePoint)!=0){skipped++;continue;}
                        if(new FileInfo(file).Length==new FileInfo(dest).Length)same++;else{different++;if(log.Length<200000)log.AppendLine("Different size: "+rel);}continue;
                    }
                    missing++;if(log.Length<200000)log.AppendLine("Missing: "+rel);
                    if(copy){NintendoDisc.CopyNew(file,dest);copied++;}
                }
            }
            return "Same relative path and size (not hash verified): "+same+"\r\nMissing: "+missing+"\r\nDifferent size: "+different+"\r\nCopied: "+copied+"\r\nSkipped links: "+skipped+"\r\n"+log;
        }
    }
}
