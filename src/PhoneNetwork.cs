using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Orbit {
    sealed class PhoneNetwork {
        internal readonly IPAddress Address,Mask;
        readonly string adapter;
        internal PhoneNetwork(IPAddress address,IPAddress mask,string adapter=null) {
            Address=address;Mask=mask;this.adapter=adapter;
        }
        static int LocalRange(IPAddress address) {
            if(address==null || address.AddressFamily!=AddressFamily.InterNetwork) return 0;
            var b=address.GetAddressBytes();
            if(b[0]==10) return 8;
            if(b[0]==172 && b[1]>=16 && b[1]<=31) return 12;
            return b[0]==192 && b[1]==168?16:0;
        }
        // Trust is chosen per session by the person who opens the QR. Windows'
        // profile category is not the transport. Never bind a tunnel or a WAN.
        internal static bool Eligible(NetworkInterfaceType type,OperationalStatus status,IPAddress address,IPAddress mask) {
            if(type!=NetworkInterfaceType.Wireless80211 || status!=OperationalStatus.Up ||
                mask==null || mask.AddressFamily!=AddressFamily.InterNetwork) return false;
            int range=LocalRange(address);
            if(range==0) return false;
            int bits=0;
            bool host=false;
            foreach(byte part in mask.GetAddressBytes()) {
                for(int bit=128;bit!=0;bit>>=1) {
                    if((part&bit)==0) host=true;
                    else if(host) return false;
                    else bits++;
                }
            }
            return bits>=range && bits<=30 && HostAddress(address,mask);
        }
        static bool HostAddress(IPAddress address,IPAddress mask) {
            var a=address.GetAddressBytes();var m=mask.GetAddressBytes();
            bool zero=true,ones=true;
            for(int i=0;i<4;i++) {
                if((a[i]&~m[i])!=0) zero=false;
                if((a[i]|m[i])!=255) ones=false;
            }
            return !zero && !ones;
        }
        internal bool Allows(IPAddress peer) {
            if(peer==null) return false;
            if(IPAddress.IsLoopback(Address)) return peer.Equals(Address);
            if(!Eligible(NetworkInterfaceType.Wireless80211,OperationalStatus.Up,Address,Mask) ||
                LocalRange(peer)==0 || !HostAddress(peer,Mask) || Address.Equals(peer)) return false;
            var a=Address.GetAddressBytes();var p=peer.GetAddressBytes();var mask=Mask.GetAddressBytes();
            for(int i=0;i<4;i++) if((p[i]&mask[i])!=(a[i]&mask[i])) return false;
            return true;
        }
        internal static PhoneNetwork[] Available() {
            var result=new List<PhoneNetwork>();
            foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()) {
                if(nic.NetworkInterfaceType!=NetworkInterfaceType.Wireless80211 || nic.OperationalStatus!=OperationalStatus.Up) continue;
                try {
                    foreach(var uni in nic.GetIPProperties().UnicastAddresses) {
                        if(uni.Address.AddressFamily!=AddressFamily.InterNetwork) continue;
                        if(Eligible(nic.NetworkInterfaceType,nic.OperationalStatus,uni.Address,uni.IPv4Mask))
                            result.Add(new PhoneNetwork(uni.Address,uni.IPv4Mask,nic.Id));
                    }
                } catch(NetworkInformationException) { /* Adapter disappeared during discovery. */ }
            }
            return result.ToArray();
        }
        internal bool Current() {
            if(IPAddress.IsLoopback(Address)) return true;
            try {return adapter!=null && Available().Any(a=>a.adapter==adapter && a.Address.Equals(Address) && Object.Equals(a.Mask,Mask));}
            catch(Exception) {return false;}
        }
    }

    // No wildcard, URL ACL, CORS or routing to any directory. One bounded
    // request per socket. The only application endpoint accepts sealed frames.
    sealed class PhoneDirect : IDisposable {
        readonly TcpListener listener;
        readonly PhoneNetwork network;
        readonly HashSet<TcpClient> clients=new HashSet<TcpClient>();
        readonly string authority;
        readonly string origin;
        volatile bool stopped;
        int started;
        public PhoneExchange Session {get;private set;}
        public event Action Failed;
        internal PhoneDirect(PhoneNetwork network,PhonePurpose purpose=PhonePurpose.Personal) {
            this.network=network;
            if(!network.Current()) throw new InvalidOperationException();
            listener=new TcpListener(network.Address,0);
            listener.ExclusiveAddressUse=true;
            try {
                listener.Start(6);
                authority=listener.LocalEndpoint.ToString();origin="http://"+authority;
                Session=new PhoneExchange(origin,()=>DateTime.UtcNow,purpose);
                if(!IPAddress.IsLoopback(network.Address)) NetworkChange.NetworkAddressChanged+=NetworkChanged;
                if(!network.Current() || stopped) throw new InvalidOperationException();
            } catch {Unsubscribe();listener.Stop();if(Session!=null) Session.Dispose();throw;}
        }
        void Unsubscribe() {
            if(!IPAddress.IsLoopback(network.Address)) NetworkChange.NetworkAddressChanged-=NetworkChanged;
        }
        void NetworkChanged(object sender,EventArgs args) {
            // A different access point may reuse the same address and mask.
            if(stopped) return;
            Dispose();
            var failed=Failed;if(failed!=null) failed();
        }
        public void Start() {
            if(Interlocked.Exchange(ref started,1)!=0) return;
            if(stopped) throw new InvalidOperationException();
            Task.Run((Func<Task>)Listen);
        }
        async Task Listen() {
            try {
                while(!stopped) {
                    var socket=await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    lock(clients) {
                        if(stopped || clients.Count>=6 || !network.Allows(((IPEndPoint)socket.Client.RemoteEndPoint).Address)) {
                            socket.Close();continue;
                        }
                        clients.Add(socket);
                    }
                    Dispatch(socket);
                }
            } catch(Exception) {if(!stopped) {Dispose();var failed=Failed;if(failed!=null) failed();}}
        }
        void Dispatch(TcpClient client) {
            Task.Run(delegate {
                try {
                    using(client) using(new Timer(delegate {client.Close();},null,12000,Timeout.Infinite)) {
                        client.SendTimeout=client.ReceiveTimeout=5500;
                        using(var stream=new BufferedStream(client.GetStream(),8192)) Serve(stream);
                    }
                } catch(Exception) { /* Timeout, closed session or invalid message. */ }
                finally {lock(clients) clients.Remove(client);}
            });
        }
        static string Headers(Stream stream) {
            var buffer=new byte[8192];
            for(int n=0;n<buffer.Length;n++) {
                int b=stream.ReadByte();
                if(b<0 || b>126 || (b<32 && b!=13 && b!=10)) return null;
                buffer[n]=(byte)b;
                if(n>=3 && b==10 && buffer[n-1]==13 && buffer[n-2]==10 && buffer[n-3]==13)
                    return Encoding.ASCII.GetString(buffer,0,n-3);
            }
            return null;
        }
        static void Respond(Stream stream,string type,byte[] bytes) {
            if(bytes==null || bytes.Length==0) throw new InvalidDataException();
            string headers="HTTP/1.1 200 OK\r\nConnection: close\r\nCache-Control: no-store\r\n"+
                "X-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nX-Frame-Options: DENY\r\n"+
                "Permissions-Policy: geolocation=(), microphone=(), camera=()\r\n"+
                "Content-Security-Policy: default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self' data: blob:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'\r\n"+
                "Content-Type: "+type+"\r\nContent-Length: "+bytes.Length+"\r\n\r\n";
            var prefix=Encoding.ASCII.GetBytes(headers);
            stream.Write(prefix,0,prefix.Length);
            stream.Write(bytes,0,bytes.Length);
        }
        static void Resource(Stream stream,string name,string mime) {
            using(var input=Embedded.Open(name)) using(var copy=new MemoryStream()) {
                input.CopyTo(copy);Respond(stream,mime+"; charset=utf-8",copy.ToArray());
            }
        }
        internal void Serve(Stream stream) {
            var raw=Headers(stream);
            if(raw==null || stopped) return;
            string[] lines=raw.Split(new[]{"\r\n"},StringSplitOptions.None);
            var headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            for(int i=1;i<lines.Length;i++) {
                int k=lines[i].IndexOf(':');
                if(k<=0 || lines[i].IndexOfAny(new[]{'\r','\n'})>=0) return;
                string key=lines[i].Substring(0,k);
                if(key.Any(c=>!(c>='A' && c<='Z' || c>='a' && c<='z' || c>='0' && c<='9' || c=='-')) || headers.ContainsKey(key)) return;
                headers.Add(key,lines[i].Substring(k+1).Trim());
            }
            string value;
            if(!headers.TryGetValue("Host",out value) || value!=authority || headers.ContainsKey("Transfer-Encoding") ||
                headers.ContainsKey("Expect") || headers.ContainsKey("Content-Encoding")) return;
            switch(lines[0]) {
                case "GET / HTTP/1.1": Resource(stream,"PhoneHtml","text/html");return;
                case "GET /phone.css HTTP/1.1": Resource(stream,"PhoneStyle","text/css");return;
                case "GET /phone.js HTTP/1.1": Resource(stream,"PhoneJS","text/javascript");return;
                case "GET /scan.js HTTP/1.1": Resource(stream,"PhoneScan","text/javascript");return;
                case "GET /cipher.js HTTP/1.1": Resource(stream,"PhoneAES","text/javascript");return;
                case "POST /v1/message HTTP/1.1": break;
                default: return;
            }
            int size;
            if(!headers.TryGetValue("Origin",out value) || value!=origin ||
                !headers.TryGetValue("Content-Type",out value) || value!="application/octet-stream" ||
                !headers.TryGetValue("X-Atleyra-Room",out value) || value!=Session.Room ||
                !headers.TryGetValue("Content-Length",out value) ||
                !Int32.TryParse(value,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out size) ||
                size<29 || size>PhoneExchange.PacketLimit) return;
            var packet=new byte[size];
            for(int i=0;i<size;) {
                int n=stream.Read(packet,i,size-i);
                if(n<=0) return;
                i+=n;
            }
            if(stopped) return;
            var response=Session.Receive(packet);
            if(!stopped && response!=null) Respond(stream,"application/octet-stream",response);
        }
        public void Dispose() {
            lock(clients) {
                if(stopped) return;
                stopped=true;listener.Stop();
                foreach(var socket in clients) socket.Close();
            }
            Unsubscribe();
            Session.Dispose();
        }
    }
}
