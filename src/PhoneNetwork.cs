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
using System.Runtime.InteropServices;

namespace Orbit {
    sealed class PhoneNetwork {
        internal readonly IPAddress Address,Mask;
        internal readonly bool Tailnet;
        internal PhoneNetwork(IPAddress address,IPAddress mask,bool tailnet) {
            Address=address;Mask=mask;Tailnet=tailnet;
        }
        internal static bool Private(IPAddress address) {
            var b=address.GetAddressBytes();
            return b.Length==4 && (b[0]==10 || b[0]==192 && b[1]==168 || b[0]==172 && b[1]>=16 && b[1]<=31);
        }
        static bool Tail(IPAddress address) {
            var b=address.GetAddressBytes();
            return b.Length==4 && b[0]==100 && b[1]>=64 && b[1]<=127;
        }
        internal bool Allows(IPAddress peer) {
            if(IPAddress.IsLoopback(Address)) return IPAddress.IsLoopback(peer);
            if(Tailnet) return Tail(Address) && Tail(peer);
            if(!Private(peer) || !Private(Address) || Mask==null) return false;
            var a=Address.GetAddressBytes();var p=peer.GetAddressBytes();var mask=Mask.GetAddressBytes();
            if(mask.Length!=4 || mask[0]!=255) return false;
            for(int i=0;i<4;i++) if((p[i]&mask[i])!=(a[i]&mask[i])) return false;
            return true;
        }
        // GUID* on INetworkConnection is not an Automation-compatible
        // VARIANT. Use the actual dual-interface methods from netlistmgr.h.
        [ComImport,Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface IConnection {
            [return:MarshalAs(UnmanagedType.IDispatch)] object GetNetwork();
            [return:MarshalAs(UnmanagedType.VariantBool)] bool GetInternet();
            [return:MarshalAs(UnmanagedType.VariantBool)] bool GetConnected();
            int GetConnectivity();
            Guid GetConnectionId();
            Guid GetAdapterId();
        }
        internal static HashSet<Guid> PrivateProfiles(out int known) {
            known=0;
            var ids=new HashSet<Guid>();
            var blocked=new HashSet<Guid>();
            // Network List Manager. Category 1 is a network marked private
            // by Windows. A private address alone does not indicate trust.
            dynamic manager=null;
            try {
                manager=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")));
                foreach(object raw in manager.GetNetworkConnections()) {
                    var connection=(IConnection)raw;
                    Guid id=connection.GetAdapterId();
                    dynamic network=connection.GetNetwork();
                    try {
                        if((int)network.GetCategory()==1) ids.Add(id);else blocked.Add(id);
                        known++;
                    } finally {Marshal.ReleaseComObject(network);Marshal.ReleaseComObject(raw);}
                }
                ids.ExceptWith(blocked);
            } catch(Exception) {ids.Clear();known=-1;}
            finally {if(manager!=null) Marshal.ReleaseComObject(manager);}
            return ids;
        }
        internal static PhoneNetwork[] Available() {
            int known;
            var profiles=PrivateProfiles(out known);var result=new List<PhoneNetwork>();
            foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()) {
                Guid id;
                if(nic.OperationalStatus!=OperationalStatus.Up || !Guid.TryParse(nic.Id,out id)) continue;
                bool vpn=nic.Description.IndexOf("Tailscale",StringComparison.OrdinalIgnoreCase)>=0;
                if(!vpn && (!profiles.Contains(id) || (nic.NetworkInterfaceType!=NetworkInterfaceType.Wireless80211 &&
                    nic.NetworkInterfaceType!=NetworkInterfaceType.Ethernet && nic.NetworkInterfaceType!=NetworkInterfaceType.GigabitEthernet))) continue;
                foreach(var uni in nic.GetIPProperties().UnicastAddresses) {
                    if(uni.Address.AddressFamily!=AddressFamily.InterNetwork) continue;
                    if(vpn ? Tail(uni.Address) : Private(uni.Address) && uni.IPv4Mask!=null && uni.IPv4Mask.GetAddressBytes()[0]==255)
                        result.Add(new PhoneNetwork(uni.Address,uni.IPv4Mask,vpn));
                }
            }
            return result.ToArray();
        }
        internal bool Current() {
            if(IPAddress.IsLoopback(Address)) return true;
            try {return Available().Any(a=>a.Address.Equals(Address) && a.Tailnet==Tailnet && Object.Equals(a.Mask,Mask));}
            catch(Exception) {return false;}
        }
    }

    interface IPhoneRoute : IDisposable {
        PhoneExchange Session {get;}
        event Action Failed;
        void Start();
    }

    // No wildcard, URL ACL, CORS or routing to any directory. One bounded
    // request per socket. The only application endpoint accepts sealed frames.
    sealed class PhoneDirect : IPhoneRoute {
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
            } catch {listener.Stop();throw;}
        }
        public void Start() {
            if(Interlocked.Exchange(ref started,1)!=0) return;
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
            Session.Dispose();
        }
    }
}
