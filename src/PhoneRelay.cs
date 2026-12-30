using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Linq;

namespace Orbit {
    // Outbound HTTPS only. Nothing in the QR grants the right to collect
    // relay requests. PC credentials are separate and never sent to the phone.
    sealed class PhoneRelay : IPhoneRoute {
        readonly HttpClient http;
        readonly CancellationTokenSource cancel=new CancellationTokenSource();
        readonly string owner=PhoneEnvelope.Token(PhoneEnvelope.RandomBytes(32));
        int disposed,started;
        public PhoneExchange Session {get; private set;}
        public event Action Failed;
        internal static bool ValidOrigin(string origin) {
            Uri u;
            return origin!=null && origin.Length<=45 && Uri.TryCreate(origin,UriKind.Absolute,out u) &&
                u.Scheme=="https" && u.IsDefaultPort && !u.IsLoopback && u.HostNameType==UriHostNameType.Dns &&
                u.Host.Contains(".") && origin=="https://"+u.IdnHost &&
                Regex.IsMatch(u.IdnHost,@"\A[a-z0-9][a-z0-9.-]*[a-z0-9]\z");
        }
        internal static bool ValidInvite(string invite) {
            return invite!=null && Regex.IsMatch(invite,@"\A[A-Za-z0-9_-]{24,96}\z");
        }
        internal PhoneRelay(string origin,PhonePurpose purpose=PhonePurpose.Personal) {
#if PHONE_LAB
            bool loopback=Regex.IsMatch(origin,@"\Ahttp://127\.0\.0\.1:[0-9]{2,5}\z");
            if(!loopback && !ValidOrigin(origin)) throw new ArgumentException();
#else
            if(!ValidOrigin(origin)) throw new ArgumentException();
#endif
            Session=new PhoneExchange(origin,()=>DateTime.UtcNow,purpose);
            http=new HttpClient(new HttpClientHandler {AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false}) {
                BaseAddress=new Uri(origin+"/v1/"),Timeout=TimeSpan.FromSeconds(27),MaxResponseContentBufferSize=PhoneExchange.PacketLimit
            };
            http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",owner);
            http.DefaultRequestHeaders.Add("X-Atleyra-Room",Session.Room);
        }
        async Task<HttpResponseMessage> Send(string verb,string turn,string invite,byte[] data,CancellationToken token) {
            using(var message=new HttpRequestMessage(HttpMethod.Post,verb)) {
                if(turn!=null) message.Headers.Add("X-Atleyra-Turn",turn);
                if(invite!=null) message.Headers.Add("X-Atleyra-Invite",invite);
                message.Content=new ByteArrayContent(data??new byte[0]);
                message.Content.Headers.ContentType=new MediaTypeHeaderValue("application/octet-stream");
                return await http.SendAsync(message,token).ConfigureAwait(false);
            }
        }
        internal async Task Register(string invite) {
            if(!ValidInvite(invite)) throw new ArgumentException();
            using(var response=await Send("open",null,invite,null,cancel.Token).ConfigureAwait(false))
                if(response.StatusCode!=HttpStatusCode.Created) throw new InvalidDataException();
        }
        public void Start() {
            if(Interlocked.Exchange(ref started,1)==0) Task.Run((Func<Task>)Poll);
        }
        async Task Poll() {
            try {
                var token=cancel.Token;
                while(!token.IsCancellationRequested) {
                    using(var next=await Send("wait",null,null,null,token).ConfigureAwait(false)) {
                        if(next.StatusCode==HttpStatusCode.NoContent) continue;
                        if(next.StatusCode!=HttpStatusCode.OK) throw new InvalidDataException();
                        var turn=next.Headers.GetValues("X-Atleyra-Turn").Single();
                        if(!Regex.IsMatch(turn,@"\A[A-Za-z0-9_-]{16}\z")) throw new InvalidDataException();
                        byte[] data=await next.Content.ReadAsByteArrayAsync().ConfigureAwait(false),reply=null;
                        try {reply=Session.Receive(data);} catch(Exception) { /* Invalid envelope, never relay an exception. */ }
                        using(var ack=await Send("answer",turn,null,reply,token).ConfigureAwait(false))
                            if(ack.StatusCode!=HttpStatusCode.NoContent && ack.StatusCode!=HttpStatusCode.Gone)
                                throw new InvalidDataException();
                    }
                }
            } catch(Exception) {
                if(Volatile.Read(ref disposed)==0) {Dispose();var failed=Failed;if(failed!=null) failed();}
            }
        }
        public void Dispose() {
            if(Interlocked.Exchange(ref disposed,1)!=0) return;
            Session.Dispose();cancel.Cancel();
            Task.Run(async delegate {
                try {
                    using(var stop=new CancellationTokenSource(TimeSpan.FromSeconds(3)))
                    using(var reply=await Send("close",null,null,null,stop.Token).ConfigureAwait(false)) {}
                } catch(Exception) { /* The relay also expires abandoned rooms. */ }
                finally {http.Dispose();cancel.Dispose();}
            });
        }
    }
}
