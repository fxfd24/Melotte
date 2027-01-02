using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Orbit {
    // All model requests run serially on loopback. The server has no tools.
    // Only an explicit desktop task includes a window observation.
    sealed partial class LocalBrain : IDisposable {
        readonly ModelStore store;
        readonly SemaphoreSlim mutex=new SemaphoreSlim(1,1);
        readonly List<FileStream> weights=new List<FileStream>();
        readonly Timer idle;
        readonly CancellationTokenSource lifetime=new CancellationTokenSource();
        readonly object processGuard=new object();
        Process server;
        IntPtr job;
        string folder,token,endpoint,active;
        volatile bool disposed;
        public LocalBrain(ModelStore store) {
            this.store=store;
            idle=new Timer(delegate {Stop();},null,Timeout.Infinite,Timeout.Infinite);
        }
        public string Running {get{return active;}}
        static HttpClient Client(string key,int seconds) {
            var handler=new HttpClientHandler {AllowAutoRedirect=false,UseProxy=false,UseCookies=false};
            var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(seconds),MaxResponseContentBufferSize=65536};
            if(key!=null) client.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key);
            return client;
        }
        public static async Task<bool> OllamaReady(CancellationToken cancel) {
            using(var client=Client(null,5))
            using(var response=await client.GetAsync("http://127.0.0.1:11434/api/tags",cancel).ConfigureAwait(false)) {
                if(!response.IsSuccessStatusCode) return false;
                var list=new JavaScriptSerializer {MaxJsonLength=65536}.Deserialize<Tags>(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                return list!=null && list.models!=null && list.models.Any(m=>m.name=="qwen3.5:4b" && String.IsNullOrEmpty(m.remote_host) && String.IsNullOrEmpty(m.remote_model));
            }
        }
        static string Secret() {
            byte[] data=new byte[32];
            using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(data);
            return Convert.ToBase64String(data);
        }
        static int FreePort() {
            var socket=new TcpListener(IPAddress.Loopback,0);
            try {socket.Start();return ((IPEndPoint)socket.LocalEndpoint).Port;}
            finally {socket.Stop();}
        }
        void Launch(Model model,bool gpu,CancellationToken cancel,string projector=null) {
            cancel.ThrowIfCancellationRequested();
            if(!gpu) Hardware.CheckCPU(model);
            token=Secret();
            int port=FreePort();
            endpoint="http://127.0.0.1:"+port;
            var config=new ProcessStartInfo {
                FileName=Path.Combine(folder,"llama-server.exe"),WorkingDirectory=folder,
                UseShellExecute=false,CreateNoWindow=true,
                Arguments="--model \""+weights[0].Name+"\" --alias aylbi --host 127.0.0.1 --port "+port+
                    " --ctx-size 4096 --parallel 1 --threads "+Math.Max(1,Math.Min(8,Environment.ProcessorCount/2))+
                    " --no-agent --no-webui --offline --no-cache-prompt --no-slots --no-warmup --log-disable --reasoning off"+
                    (projector==null?" --no-mmproj":" --mmproj \""+projector+"\" --cache-ram 0 --image-max-tokens 2048")+
                    (gpu?" --gpu-layers 99":" --device none --gpu-layers 0")
            };
            foreach(string k in config.EnvironmentVariables.Keys.Cast<string>().ToArray())
                if (Regex.IsMatch(k,@"^(LLAMA|GGML|HF_|HUGGING_FACE|VULKAN|VK_|OPENAI|CUDA|OMP_|KMP_)",RegexOptions.IgnoreCase))
                    config.EnvironmentVariables.Remove(k);
            config.EnvironmentVariables["PATH"]=folder+";"+Environment.SystemDirectory+";"+Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            config.EnvironmentVariables["LLAMA_API_KEY"]=token;
            lock(processGuard) {
                cancel.ThrowIfCancellationRequested();
                if(disposed) throw new OperationCanceledException();
                server=Process.Start(config);
                job=Job.Track(server);
            }
        }
        async Task Wait(CancellationToken cancel,bool vision) {
            var clock=Stopwatch.StartNew();
            int port=new Uri(endpoint).Port;
            using(var client=Client(token,3)) {
                while(clock.Elapsed.TotalMinutes<3) {
                    cancel.ThrowIfCancellationRequested();
                    if(server==null || server.HasExited) throw new IOException("Не удалось запустить llama.cpp.");
                    if(vision && !OwnedListener(port,server.Id)) {
                        await Task.Delay(60,cancel).ConfigureAwait(false);
                        continue;
                    }
                    try {
                        using(var response=await client.GetAsync(endpoint+"/health",cancel).ConfigureAwait(false)) {
                            if (response.IsSuccessStatusCode && !server.HasExited) return;
                        }
                    } catch(HttpRequestException) {} catch(TaskCanceledException) {cancel.ThrowIfCancellationRequested();}
                    await Task.Delay(vision?75:180,cancel).ConfigureAwait(false);
                }
            }
            throw new TimeoutException();
        }
        async Task Prepare(Model model,IProgress<string> progress,CancellationToken cancel,bool pictures=false) {
            string requested=pictures?model.key+"#vision":model.key;
            if(active==requested && server!=null && !server.HasExited) return;
            Shutdown();
            if(!store.Ready(model)) throw new InvalidDataException("Сначала загрузи модель в разделе «Модели».");
            progress.Report("Проверяю файлы модели…");
            store.LockWeights(model,weights,cancel);
            string projector=pictures?store.LockProjector(model,weights,cancel):null;
            folder=store.Prepare(model,cancel);
            bool gpu=store.Machine.OnGPU(model);
            if(pictures) gpu=store.VisionGPU(model);
            progress.Report(gpu?"Запускаю модель на видеокарте…":"Запускаю модель на процессоре…");
            if(pictures) Hardware.CheckVisionMemory(model,gpu);
            Launch(model,gpu,cancel,projector);
            bool retry=false;
            try {await Wait(cancel,pictures).ConfigureAwait(false);}
            catch(IOException) {
                if(!gpu || !store.Machine.OnCPU(model)) throw;
                retry=true;
            }
            if(retry) {
                progress.Report("Видеокарта недоступна. Пробую процессор…");
                StopProcess();
                if(pictures) Hardware.CheckVisionMemory(model,false);
                Launch(model,false,cancel,projector);
                await Wait(cancel,pictures).ConfigureAwait(false);
            }
            active=requested;
        }
        public Task<string> Ask(string key,string prompt,string text,string field,IProgress<string> progress,CancellationToken cancel,
            string[] choices=null,bool visualProposal=false) {
            return Task.Run(async delegate {
                using(var ct=CancellationTokenSource.CreateLinkedTokenSource(cancel,lifetime.Token)) {
                    var current=ct.Token;
                    await mutex.WaitAsync(current).ConfigureAwait(false);
                    try {
                        current.ThrowIfCancellationRequested();
                        idle.Change(Timeout.Infinite,Timeout.Infinite);
                        bool ollama=Model.Ollama(key);
                        if(ollama) {
                            Shutdown();
                            if(!await OllamaReady(current).ConfigureAwait(false)) throw new InvalidDataException("Запусти Ollama с локальной моделью qwen3.5:4b.");
                        } else {
                            var model=Model.Find(key);
                            if(model==null) throw new InvalidOperationException();
                            // A semantic window choice may need the same engine as the
                            // subsequent hint. Start it once if the projector is already
                            // installed. This request is text only, before window access.
                            bool reuse=visualProposal && field=="matches" && (active==null || active==key+"#vision") &&
                                store.CanShowWindow(key) && store.VisionGPU(model);
                            if(reuse) {
                                try {
                                    await Prepare(model,progress,current,true).ConfigureAwait(false);
                                    CheckVisionHost();
                                } catch(Exception e) {
                                    if(!(e is InvalidDataException || e is IOException || e is TimeoutException)) throw;
                                    current.ThrowIfCancellationRequested();
                                    Shutdown();
                                    reuse=false;
                                }
                            }
                            if(!reuse) await Prepare(model,progress,current).ConfigureAwait(false);
                        }
                        progress.Report("Думаю на этом ПК…");
                        var serializer=new JavaScriptSerializer {MaxJsonLength=65536};
                        var properties=new Dictionary<string,object>{{field,new {type="string"}}};
                        bool windows=field=="matches" && choices!=null;
                        if(windows) {
                            properties[field]=new {type="array",items=new {type="string",@enum=choices},maxItems=2};
                        } else if(field=="command" || choices!=null) {
                            properties[field]=new {type="string",@enum=choices??LocalCommands.Actions};
                            properties["argument"]=new {type="string"};
                        }
                        var schema=new {type="object",properties=properties,required=properties.Keys.ToArray(),additionalProperties=false};
                        var messages=new[]{new {role="system",content=prompt},new {role="user",content=text}};
                        object body;
                        if(ollama) body=new {model="qwen3.5:4b",think=false,stream=false,format=schema,
                            options=new {temperature=0,num_ctx=4096,num_predict=windows?40:384},messages=messages,keep_alive="2m"};
                        else body=new {model="aylbi",temperature=0,max_tokens=windows?40:384,stream=false,messages=messages,
                            chat_template_kwargs=new {enable_thinking=false},
                            response_format=new {type="json_schema",json_schema=new {name="aylbi",strict=true,schema=schema}}};
                        string url=ollama?"http://127.0.0.1:11434/api/chat":endpoint+"/v1/chat/completions";
                        using(var client=Client(ollama?null:token,120))
                        using(var request=new StringContent(serializer.Serialize(body),Encoding.UTF8,"application/json"))
                        using(var response=await client.PostAsync(url,request,current).ConfigureAwait(false)) {
                            response.EnsureSuccessStatusCode();
                            var result=serializer.Deserialize<Response>(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                            var answer=ollama?result.message:result.choices[0].message;
                            current.ThrowIfCancellationRequested();
                            if(windows) return OneMatch(serializer,answer.content,choices);
                            var obj=serializer.Deserialize<Dictionary<string,string>>(answer.content);
                            string value;
                            if(obj==null || !obj.TryGetValue(field,out value) || String.IsNullOrWhiteSpace(value)
                                || value.Length>900 || Regex.IsMatch(value,@"[\p{C}\u2028\u2029]")) return "";
                            if(choices!=null) {
                                string arg;
                                if(!choices.Contains(value) || !obj.TryGetValue("argument",out arg) || arg==null ||
                                    arg.Length>900 || Regex.IsMatch(arg,@"[\p{Cc}\p{Cf}\u2028\u2029]")) return "";
                                return value+"\n"+arg.Trim();
                            }
                            if(field=="command") {
                                string arg;
                                return obj.TryGetValue("argument",out arg)?LocalCommands.Compose(value,arg):"";
                            }
                            return value.Trim();
                        }
                    } catch {Shutdown();throw;}
                    finally {
                        if(!disposed && server!=null) {try {idle.Change(120000,Timeout.Infinite);} catch(ObjectDisposedException) {}}
                        mutex.Release();
                    }
                }
            },cancel);
        }
        public Task<string> Interpret(string selection,string phrase,IProgress<string> progress,CancellationToken cancel) {
            return Ask(selection,LocalCommands.Instruction,phrase,"command",progress,cancel);
        }
        public Task<string> Name(string selection,string steps,IProgress<string> progress,CancellationToken cancel) {
            return Ask(selection,"Придумай русское название для повторяющегося действия. От двух до четырёх слов. Верни JSON с полем name. Только название без кавычек, пояснений и команд.",steps,"name",progress,cancel);
        }
        void StopProcess() {
            lock(processGuard) {
                if(server!=null) {
                    if(job!=IntPtr.Zero) {Job.CloseHandle(job);job=IntPtr.Zero;}
                    try {if (!server.HasExited) server.Kill();server.WaitForExit(2500);} catch(InvalidOperationException) {} catch(System.ComponentModel.Win32Exception) {}
                    server.Dispose();server=null;
                }
            }
        }
        void Shutdown() {
            active=token=null;
            StopProcess();
            foreach(var input in weights) input.Dispose();
            weights.Clear();
            if(folder!=null) {store.Discard(folder);folder=null;}
        }
        public void Stop() {
            if(!mutex.Wait(0)) return;
            try {Shutdown();} finally {mutex.Release();}
        }
        public void Dispose() {
            if(disposed) return;
            disposed=true;lifetime.Cancel();idle.Dispose();
            if(mutex.Wait(3000)) {try {Shutdown();} finally {mutex.Release();}}
            else StopProcess();
        }
        sealed class Tags {public Tag[] models {get;set;}}
        sealed class Tag {public string name {get;set;}public string remote_host {get;set;}public string remote_model {get;set;}}
        internal static string OneMatch(JavaScriptSerializer serializer,string content,string[] ids) {
            if(String.IsNullOrEmpty(content) || content.Length>256) return "";
            try {
                var json=serializer.DeserializeObject(content) as Dictionary<string,object>;
                object raw;
                if(json==null || json.Count!=1 || !json.TryGetValue("matches",out raw)) return "";
                var matches=raw as object[];
                if(matches==null || matches.Length!=1) return "";
                var code=matches[0] as string;
                return code!=null && ids.Contains(code)?code:"";
            } catch(ArgumentException) {return "";}
            catch(InvalidOperationException) {return "";}
        }
        sealed class Response {public Content message {get;set;}public Response[] choices {get;set;}}
        sealed class Content {public string content {get;set;}}

        // Limit the lifetime of the private helper process to Orbit, including an unexpected exit (x64).
        static class Job {
            [DllImport("kernel32.dll")] static extern IntPtr CreateJobObject(IntPtr attributes,string name);
            [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job,int type,byte[] buffer,int length);
            [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
            [DllImport("kernel32.dll")] internal static extern bool CloseHandle(IntPtr handle);
            public static IntPtr Track(Process process) {
                IntPtr handle=CreateJobObject(IntPtr.Zero,null);
                if (handle==IntPtr.Zero) return handle;
                byte[] info=new byte[144]; // JOBOBJECT_EXTENDED_LIMIT_INFORMATION
                info[17]=0x20; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                if(SetInformationJobObject(handle,9,info,info.Length) && AssignProcessToJobObject(handle,process.Handle)) return handle;
                CloseHandle(handle);return IntPtr.Zero;
            }
        }
    }
}
