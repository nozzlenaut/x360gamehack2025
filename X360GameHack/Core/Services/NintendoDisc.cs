using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace X360GameHack.Core.Services
{
    public sealed class NintendoDisc
    {
        public bool IsWii;
        public string Id, Title;
        public int DiscNumber;
        public override string ToString()=> (IsWii?"Wii":"GameCube")+" | "+Id+" | "+Title+" | disc "+(DiscNumber+1);
        public static NintendoDisc Read(string path)
        {
            byte[] h=new byte[0x60];
            using(var f=File.OpenRead(path)){int n=0,k;while(n<h.Length&&(k=f.Read(h,n,h.Length-n))>0)n+=k;if(n!=h.Length)throw new InvalidDataException("Truncated disc header.");}
            bool wii=h[0x18]==0x5d&&h[0x19]==0x1c&&h[0x1a]==0x9e&&h[0x1b]==0xa3;
            bool gc=h[0x1c]==0xc2&&h[0x1d]==0x33&&h[0x1e]==0x9f&&h[0x1f]==0x3d;
            if(wii==gc)throw new InvalidDataException("Not a recognized raw Wii/GameCube ISO header. Convert compressed formats to ISO first.");
            string id=Encoding.ASCII.GetString(h,0,6);
            if(!Regex.IsMatch(id,@"^[A-Z0-9]{6}$"))throw new InvalidDataException("Invalid disc ID.");
            int end=0x20;while(end<h.Length&&h[end]!=0)end++;
            string title=Encoding.UTF8.GetString(h,0x20,end-0x20).Trim();
            if(h[6]>1)throw new InvalidDataException("Unsupported disc number.");
            return new NintendoDisc{IsWii=wii,Id=id,Title=title,DiscNumber=h[6]};
        }
        public static string Destination(string root,NintendoDisc disc)
        {
            // Use only the validated ID for folder name, so multi-disc titles always share a directory.
            if(!Regex.IsMatch(disc.Id??"", @"^[A-Z0-9]{6}$"))throw new InvalidDataException("Invalid disc ID.");
            string folder=disc.Id+" ["+disc.Id+"]";
            return Path.Combine(root,disc.IsWii?"wbfs":"games",folder,disc.IsWii?disc.Id+".wbfs":disc.DiscNumber==0?"game.iso":"disc2.iso");
        }
        public static void CopyNew(string source,string destination)
        {
            if(File.Exists(destination))throw new IOException("Destination already exists. No overwrite.");
            string dir=Path.GetDirectoryName(destination);
            // Refuse junctions/reparse points between the destination and drive root.
            for(var d=new DirectoryInfo(dir);d!=null;d=d.Parent)
                if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Destination contains a reparse point.");
            Directory.CreateDirectory(dir);
            string temp=destination+"."+Guid.NewGuid().ToString("N")+".part";
            try{
                File.Copy(source,temp,false);
                if(new FileInfo(source).Length!=new FileInfo(temp).Length)throw new IOException("Copy length mismatch.");
                File.Move(temp,destination);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
