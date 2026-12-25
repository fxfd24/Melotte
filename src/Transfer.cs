using System;
using System.IO;
using System.Net;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Orbit {
    // All lengths and digests come from embedded manifests or the fixed GitHub Releases endpoint.
    static class Transfer {
        static Transfer() {
            // Legacy csc callers without a TargetFramework attribute may default to TLS 1.0.
            if(ServicePointManager.SecurityProtocol!=SecurityProtocolType.SystemDefault)
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        }
        public static string Digest(Stream input,CancellationToken cancel) {
            using (var hash=SHA256.Create()) {
                var chunk=new byte[262144];
                int n;
                while ((n=input.Read(chunk,0,chunk.Length))>0) {
                    cancel.ThrowIfCancellationRequested();
                    hash.TransformBlock(chunk,0,n,null,0);
                }
                hash.TransformFinalBlock(chunk,0,0);
                return BitConverter.ToString(hash.Hash).Replace("-","").ToLowerInvariant();
            }
        }
        public static bool Valid(string path,long size,string digest,CancellationToken cancel) {
            if (!File.Exists(path) || new FileInfo(path).Length!=size) return false;
            using (var stream=File.OpenRead(path)) return Digest(stream,cancel)==digest;
        }
        public static bool Trusted(Uri url,bool model) {
            if (url==null || !url.IsAbsoluteUri || url.Scheme!="https" || !url.IsDefaultPort || url.UserInfo!="" || url.Fragment!="") return false;
            string host=url.IdnHost.ToLowerInvariant();
            if (model) return host=="huggingface.co" || host.EndsWith(".hf.co",StringComparison.Ordinal)
                || host.EndsWith(".huggingface.co",StringComparison.Ordinal);
            return host=="github.com" || host=="api.github.com" || host=="release-assets.githubusercontent.com"
                || host=="objects.githubusercontent.com" || host=="github-releases.githubusercontent.com";
        }
        static void Read(string url,long offset,Action<HttpWebResponse> consume,CancellationToken cancel) {
            var uri=new Uri(url);
            bool model=uri.Host=="huggingface.co";
            for(int i=0;i<6;i++) {
                cancel.ThrowIfCancellationRequested();
                if (!Trusted(uri,model)) throw new InvalidDataException("Сервер загрузки не подтверждён.");
                var request=(HttpWebRequest)WebRequest.Create(uri);
                request.UserAgent="Atleyra/"+ReleaseInfo.Version;
                request.Timeout=30000;request.ReadWriteTimeout=45000;
                request.AllowAutoRedirect=false;
                request.UseDefaultCredentials=false;
                request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
                if (offset>0) request.AddRange(offset);
                using (cancel.Register(request.Abort)) {
                    try {
                        using(var response=(HttpWebResponse)request.GetResponse()) {
                            int code=(int)response.StatusCode;
                            if(code>=300 && code<400) {
                                uri=new Uri(uri,response.Headers[HttpResponseHeader.Location]);
                                continue;
                            }
                            if(code!=200 && code!=206) throw new InvalidDataException();
                            consume(response);return;
                        }
                    } catch(WebException ex) {
                        if (ex.Response!=null) ex.Response.Dispose();
                        cancel.ThrowIfCancellationRequested();throw;
                    }
                }
            }
            throw new InvalidDataException("Слишком много перенаправлений.");
        }
        public static string Text(string url,int max,CancellationToken cancel) {
            using(var target=new MemoryStream()) {
                Read(url,0,delegate(HttpWebResponse response) {
                    if(response.ContentLength>max || (int)response.StatusCode!=200) throw new InvalidDataException();
                    using(var source=response.GetResponseStream()) Copy(source,target,max,null,cancel);
                },cancel);
                return new UTF8Encoding(false,true).GetString(target.ToArray());
            }
        }
        static void Copy(Stream source,Stream target,long max,Action<long> progress,CancellationToken cancel) {
            var buffer=new byte[131072];
            int n;
            var tick=System.Diagnostics.Stopwatch.StartNew();
            while ((n=source.Read(buffer,0,buffer.Length))>0) {
                cancel.ThrowIfCancellationRequested();
                if(target.Position+n>max) throw new InvalidDataException("Размер файла превышает ожидаемый.");
                target.Write(buffer,0,n);
                if(progress!=null && tick.ElapsedMilliseconds>=130) {progress(target.Position);tick.Restart();}
            }
        }
        public static void Download(string url,string path,long size,string digest,Action<long> progress,CancellationToken cancel) {
            if(size<=0 || !Regex.IsMatch(digest,@"\A[a-f0-9]{64}\z")) throw new InvalidDataException();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (Valid(path,size,digest,cancel)) {if(progress!=null) progress(size);return;}
            string temp=path+".part";
            long offset=File.Exists(temp)?new FileInfo(temp).Length:0;
            if(offset>size) {File.Delete(temp);offset=0;}
            if(offset<size) {
                Read(url,offset,delegate(HttpWebResponse response) {
                    if (response.StatusCode==HttpStatusCode.PartialContent) {
                        string range=response.Headers[HttpResponseHeader.ContentRange];
                        if (range!=String.Format(CultureInfo.InvariantCulture,"bytes {0}-{1}/{2}",offset,size-1,size))
                            throw new InvalidDataException("Ошибка при продолжении загрузки.");
                    } else offset=0;
                    if(response.ContentLength>=0 && response.ContentLength!=size-offset)
                        throw new InvalidDataException("Сервер вернул файл другого размера.");
                    using(var input=response.GetResponseStream())
                    using(var output=new FileStream(temp,offset==0?FileMode.Create:FileMode.Append,FileAccess.Write,FileShare.None)) {
                        Copy(input,output,size,progress,cancel);
                        if(output.Length!=size) throw new EndOfStreamException("Загрузка прервалась. Попробуй продолжить.");
                    }
                },cancel);
            }
            if(progress!=null) progress(size);
            if(!Valid(temp,size,digest,cancel)) {
                File.Delete(temp);
                throw new InvalidDataException("Контрольная сумма файла не совпала. Загрузка отклонена.");
            }
            cancel.ThrowIfCancellationRequested();
            if(File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
        }
    }
}
