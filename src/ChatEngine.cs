using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Orbit {
    sealed partial class LocalBrain {
        // Chat is a separate, text-only path. It never uses the action parser.
        sealed class Frame {
            public Frame[] choices {get;set;}
            public Content delta {get;set;}
            public Content message {get;set;}
            public string finish_reason {get;set;}
            public bool done {get;set;}
            public string done_reason {get;set;}
            public object error {get;set;}
        }

        internal sealed class ChatStream {
            readonly JavaScriptSerializer json=new JavaScriptSerializer {MaxJsonLength=65536,RecursionLimit=20};
            readonly StringBuilder answer=new StringBuilder();
            readonly bool ollama;
            public bool Finished {get;private set;}
            public bool Truncated {get;private set;}
            public ChatStream(bool localOllama){ollama=localOllama;}
            public string Text {get{return answer.ToString();}}
            public bool Read(string line) {
                if(Finished || String.IsNullOrWhiteSpace(line)) return false;
                if(!ollama) {
                    if(!line.StartsWith("data:",StringComparison.Ordinal)) return false;
                    line=line.Substring(5).Trim();
                    if(line=="[DONE]") {Finished=true;return false;}
                }
                var f=json.Deserialize<Frame>(line);
                if(f==null || f.error!=null) throw new InvalidDataException("Модель прервала ответ. Попробуй короткий запрос.");
                var part=ollama?f:(f.choices??new Frame[0]).FirstOrDefault();
                if(part==null) return false;
                var text=ollama?part.message:part.delta;
                string ending=ollama?f.done_reason:part.finish_reason;
                Finished=ollama?f.done:!String.IsNullOrEmpty(ending);
                Truncated=ending=="length";
                if(text==null || String.IsNullOrEmpty(text.content)) return false;
                if(answer.Length+text.content.Length>16000) throw new InvalidDataException("Слишком длинный ответ. Уточни вопрос.");
                answer.Append(text.content.Replace("\0",""));
                return true;
            }
        }

        static async Task<string> Stream(HttpResponseMessage response,bool ollama,IProgress<string> partial,CancellationToken cancel) {
            var stream=new ChatStream(ollama);
            var clock=System.Diagnostics.Stopwatch.StartNew();
            using(cancel.Register(response.Dispose))
            using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using(var reader=new StreamReader(input,new UTF8Encoding(false,true))) {
                var chunk=new char[2048];
                var line=new StringBuilder();
                int remaining=4*1024*1024;
                while(!stream.Finished) {
                    cancel.ThrowIfCancellationRequested();
                    int n=await reader.ReadAsync(chunk,0,chunk.Length).ConfigureAwait(false);
                    if(n==0) {
                        if(line.Length!=0) stream.Read(line.ToString());
                        break;
                    }
                    remaining-=n;
                    if(remaining<0) throw new InvalidDataException("Превышен размер потока модели.");
                    bool changed=false;
                    for(int i=0;i<n;i++) {
                        if(chunk[i]=='\n') {changed|=stream.Read(line.ToString());line.Clear();}
                        else if(chunk[i]!='\r') line.Append(chunk[i]);
                        if(line.Length>65536) throw new InvalidDataException("Модель вернула слишком большой фрагмент.");
                    }
                    if(changed && clock.ElapsedMilliseconds>=65) {
                        partial.Report(stream.Text);clock.Restart();
                    }
                }
            }
            cancel.ThrowIfCancellationRequested();
            if(!stream.Finished) throw new IOException("Оборван поток модели.");
            if(String.IsNullOrWhiteSpace(stream.Text))
                throw new InvalidDataException("Модель не дала текстового ответа. Попробуй другую модель или упрости вопрос.");
            return stream.Text.Trim()+(stream.Truncated?"\n\nДостигнут предел ответа. Напиши «Продолжи».":"");
        }

        public Task<string> Chat(string key,List<Dictionary<string,string>> messages,
            IProgress<string> status,IProgress<string> partial,CancellationToken stop) {
            return Task.Run(async delegate {
                using(var ct=CancellationTokenSource.CreateLinkedTokenSource(stop,lifetime.Token)) {
                    ct.CancelAfter(TimeSpan.FromMinutes(6));
                    var cancel=ct.Token;
                    await mutex.WaitAsync(cancel).ConfigureAwait(false);
                    try {
                        cancel.ThrowIfCancellationRequested();
                        idle.Change(Timeout.Infinite,Timeout.Infinite);
                        bool ollama=Model.Ollama(key);
                        if(ollama) {
                            Shutdown();
                            if(!await OllamaReady(cancel).ConfigureAwait(false))
                                throw new InvalidDataException("Запусти Ollama с локальной моделью qwen3.5:4b.");
                        } else {
                            var model=Model.Find(key);
                            if(model==null) throw new InvalidDataException("Выбери модель в каталоге.");
                            await Prepare(model,status,cancel).ConfigureAwait(false);
                        }
                        status.Report("Думаю на этом ПК…");
                        var serializer=new JavaScriptSerializer {MaxJsonLength=131072};
                        var url=ollama?"http://127.0.0.1:11434/api/chat":endpoint+"/v1/chat/completions";
                        using(var client=Client(ollama?null:token,360)) {
                            for(int attempt=0;attempt<2;attempt++) {
                                object body;
                                if(ollama) body=new {model="qwen3.5:4b",think=false,stream=true,
                                    options=new {temperature=.65,num_ctx=4096,num_predict=960},messages=messages,keep_alive="2m"};
                                else body=new {model="orbit",temperature=.65,max_tokens=960,stream=true,
                                    chat_template_kwargs=new {enable_thinking=false},messages=messages};
                                using(var req=new HttpRequestMessage(HttpMethod.Post,url)) {
                                    req.Content=new StringContent(serializer.Serialize(body),Encoding.UTF8,"application/json");
                                    using(var response=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,cancel).ConfigureAwait(false)) {
                                        if(response.IsSuccessStatusCode)
                                            return await Stream(response,ollama,partial,cancel).ConfigureAwait(false);
                                        if(response.StatusCode!=HttpStatusCode.BadRequest &&
                                            response.StatusCode!=HttpStatusCode.RequestEntityTooLarge) response.EnsureSuccessStatusCode();
                                        if(attempt==0) {
                                            status.Report("Повторяю без предыдущих сообщений…");
                                            messages=new List<Dictionary<string,string>> {messages.Last()};
                                        }
                                    }
                                }
                            }
                        }
                        throw new InvalidDataException("Модель не приняла запрос. Сократи текст или выбери другую модель.");
                    } catch {Shutdown();cancel.ThrowIfCancellationRequested();throw;}
                    finally {
                        if(!disposed && server!=null) {try{idle.Change(120000,Timeout.Infinite);}catch(ObjectDisposedException){}}
                        mutex.Release();
                    }
                }
            },stop);
        }
    }
}
