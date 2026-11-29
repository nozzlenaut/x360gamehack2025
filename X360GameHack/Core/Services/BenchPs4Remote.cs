using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace X360GameHack.Core.Services
{
    // Local, single-package HTTP server for the documented Remote Package Installer API.
    // No directory listing, arbitrary file access, wildcard binding, public addresses or payload injection.
    public sealed class BenchPs4Remote:IDisposable
    {
        private TcpListener listener;
        private readonly CancellationTokenSource stop=new CancellationTokenSource();
        private readonly HashSet<TcpClient> clients=new HashSet<TcpClient>();
        private readonly IPAddress console;
        private readonly string path, route="/"+Guid.NewGuid().ToString("N")+"/game.pkg";
        private FileStream guard;
        public string Url {get;private set;}
        public static bool PrivateIp(IPAddress a)
        {
            if(a==null||a.AddressFamily!=AddressFamily.InterNetwork)return false;
            var b=a.GetAddressBytes();return b[0]==10||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31;
        }
        public BenchPs4Remote(IPAddress local,IPAddress remote,string file)
        {
            if(!PrivateIp(local)||!PrivateIp(remote)||local.Equals(remote))throw new InvalidOperationException("Use distinct private IPv4 addresses on your trusted LAN.");
            console=remote;path=Path.GetFullPath(file);
            BenchLibraryServices.Package(path);
            guard=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            try{
                listener=new TcpListener(local,0);listener.Start(8);
                Url="http://"+local+":"+((IPEndPoint)listener.LocalEndpoint).Port+route;
                _=Accept();
            }catch{guard.Dispose();listener?.Stop();throw;}
        }
        private async Task Accept()
        {
            while(!stop.IsCancellationRequested)
            {
                TcpClient c;
                try{c=await listener.AcceptTcpClientAsync().ConfigureAwait(false);}
                catch(ObjectDisposedException){break;}catch(SocketException){break;}
                lock(clients)
                {
                    if(stop.IsCancellationRequested||!((IPEndPoint)c.Client.RemoteEndPoint).Address.Equals(console)||clients.Count>=8){c.Close();continue;}
                    clients.Add(c);
                }
                _=Task.Run(()=>Serve(c));
            }
        }
        private void Serve(TcpClient c)
        {
            try{
                c.ReceiveTimeout=15000;c.SendTimeout=30000;
                using(var net=c.GetStream()){
                    var header=new List<byte>();int next;
                    while(header.Count<16384&&(next=net.ReadByte())>=0){header.Add((byte)next);int n=header.Count;if(n>=4&&header[n-4]==13&&header[n-3]==10&&header[n-2]==13&&header[n-1]==10)break;}
                    if(header.Count<4||header.Count>=16384)return;
                    string[] lines=Encoding.ASCII.GetString(header.ToArray()).Split(new[]{"\r\n"},StringSplitOptions.None);
                    string[] first=lines[0].Split(' ');
                    if(first.Length!=3||(first[0]!="GET"&&first[0]!="HEAD")||first[1]!=route){Reply(net,"404 Not Found","Content-Length: 0\r\n");return;}
                    using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                        long size=file.Length,start=0,end=size-1;bool partial=false;
                        var ranges=lines.Where(x=>x.StartsWith("Range:",StringComparison.OrdinalIgnoreCase)).ToArray();
                        if(ranges.Length>0){
                            string v=ranges[0].Substring(6).Trim();
                            bool ok=ranges.Length==1&&v.StartsWith("bytes=",StringComparison.OrdinalIgnoreCase)&&v.IndexOf(',')<0;
                            var pair=ok?v.Substring(6).Split('-'):new string[0];
                            if(pair.Length!=2)ok=false;
                            else if(pair[0].Length==0){ok=long.TryParse(pair[1],NumberStyles.None,CultureInfo.InvariantCulture,out long suffix)&&suffix>0;start=Math.Max(0,size-suffix);}
                            else{ok=long.TryParse(pair[0],NumberStyles.None,CultureInfo.InvariantCulture,out start);if(pair[1].Length>0)ok=ok&&long.TryParse(pair[1],NumberStyles.None,CultureInfo.InvariantCulture,out end);}
                            end=Math.Min(end,size-1);if(!ok||start<0||start>end||start>=size){Reply(net,"416 Range Not Satisfiable","Content-Range: bytes */"+size+"\r\nContent-Length: 0\r\n");return;}partial=true;
                        }
                        long count=end-start+1;
                        Reply(net,partial?"206 Partial Content":"200 OK","Content-Type: application/octet-stream\r\nAccept-Ranges: bytes\r\nContent-Length: "+count+"\r\n"+(partial?"Content-Range: bytes "+start+"-"+end+"/"+size+"\r\n":""));
                        if(first[0]=="HEAD")return;
                        file.Position=start;var buffer=new byte[128*1024];
                        while(count>0&&!stop.IsCancellationRequested){int got=file.Read(buffer,0,(int)Math.Min(buffer.Length,count));if(got==0)break;net.Write(buffer,0,got);count-=got;}
                    }
                }
            }catch(IOException){}catch(SocketException){}catch(ObjectDisposedException){}
            finally{lock(clients)clients.Remove(c);c.Close();}
        }
        private static void Reply(Stream s,string status,string fields)
        {var bytes=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+"\r\nConnection: close\r\n"+fields+"\r\n");s.Write(bytes,0,bytes.Length);}
        public void Dispose()
        {
            if(stop.IsCancellationRequested)return;stop.Cancel();listener?.Stop();
            lock(clients){foreach(var c in clients)c.Close();clients.Clear();}
            guard?.Dispose();
        }
        public static async Task<JObject> Api(IPAddress remote,string operation,object body)
        {
            if(!PrivateIp(remote)||!new[]{"install","get_task_progress","is_exists"}.Contains(operation))throw new InvalidOperationException("Unsupported LAN operation.");
            using(var handler=new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false})
            using(var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(25)})
            using(var content=new StringContent(JsonConvert.SerializeObject(body),Encoding.UTF8,"application/json"))
            using(var request=new HttpRequestMessage(HttpMethod.Post,"http://"+remote+":12800/api/"+operation){Content=content})
            using(var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead))
            {response.EnsureSuccessStatusCode();using(var s=await response.Content.ReadAsStreamAsync()){var b=new byte[65536];int pos=0,n;using(var ct=new CancellationTokenSource(25000)){while(pos<b.Length&&(n=await s.ReadAsync(b,pos,b.Length-pos,ct.Token))>0)pos+=n;}if(pos==b.Length)throw new InvalidDataException("Oversized API response.");return JObject.Parse(Encoding.UTF8.GetString(b,0,pos));}}
        }
        public static async Task<JObject> Sensors(IPAddress remote)
        {
            if(!PrivateIp(remote))throw new InvalidOperationException("Enter a private IPv4 PS4 address.");
            using(var handler=new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false})
            using(var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(5)})
            using(var response=await client.GetAsync("http://"+remote+":771/sensors",HttpCompletionOption.ResponseHeadersRead)){
                response.EnsureSuccessStatusCode();
                using(var s=await response.Content.ReadAsStreamAsync()){var b=new byte[32768];int pos=0,n;using(var ct=new CancellationTokenSource(5000)){while(pos<b.Length&&(n=await s.ReadAsync(b,pos,b.Length-pos,ct.Token))>0)pos+=n;}if(pos==b.Length)throw new InvalidDataException("Oversized sensor response.");return JObject.Parse(Encoding.UTF8.GetString(b,0,pos));}
            }
        }
    }
}
