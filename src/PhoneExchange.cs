using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Windows.Security.Cryptography;
using IBuffer=Windows.Storage.Streams.IBuffer;
using Windows.Security.Cryptography.Core;

namespace Orbit {
    // The random key only travels in the QR fragment. Neither transport
    // receives it. Never use a room id, a comparison code or a PIN as a key.
    sealed class PhoneEnvelope {
        const string Request="Atleyra phone 1 request",Response="Atleyra phone 1 response ";
        readonly CryptographicKey key;
        internal static byte[] RandomBytes(int count) {
            var data=new byte[count];
            using(var rng=new RNGCryptoServiceProvider()) rng.GetBytes(data);
            return data;
        }
        internal static string Token(byte[] bytes) {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
        }
        internal PhoneEnvelope(byte[] secret) {
            key=SymmetricKeyAlgorithmProvider.OpenAlgorithm(SymmetricAlgorithmNames.AesGcm).CreateSymmetricKey(BufferOf(secret));
        }
        static IBuffer BufferOf(byte[] bytes) {return CryptographicBuffer.CreateFromByteArray(bytes);}
        static byte[] ReadBuffer(IBuffer buffer) {byte[] bytes;CryptographicBuffer.CopyToByteArray(buffer,out bytes);return bytes;}
        static byte[] Part(byte[] bytes,int offset,int size) {
            var slice=new byte[size];Buffer.BlockCopy(bytes,offset,slice,0,size);return slice;
        }
        internal byte[] Read(byte[] packet,out string replyTo) {
            if(packet==null || packet.Length<29 || packet.Length>PhoneExchange.PacketLimit) throw new InvalidDataException();
            var iv=Part(packet,0,12);
            replyTo=Response+Token(iv);
            return ReadBuffer(CryptographicEngine.DecryptAndAuthenticate(key,BufferOf(Part(packet,12,packet.Length-28)),BufferOf(iv),
                BufferOf(Part(packet,packet.Length-16,16)),BufferOf(Encoding.ASCII.GetBytes(Request))));
        }
        internal byte[] Reply(byte[] plain,string replyTo) {
            var iv=RandomBytes(12);
            var result=CryptographicEngine.EncryptAndAuthenticate(key,BufferOf(plain),BufferOf(iv),BufferOf(Encoding.ASCII.GetBytes(replyTo)));
            var bytes=new byte[plain.Length+28];
            Array.Copy(iv,bytes,12);
            Array.Copy(ReadBuffer(result.EncryptedData),0,bytes,12,plain.Length);
            Array.Copy(ReadBuffer(result.AuthenticationTag),0,bytes,plain.Length+12,16);
            return bytes;
        }
    }

    sealed class PhoneItem {
        internal const int MaxBytes=32*1024*1024,MaxNote=4096;
        internal readonly string Name,Text,Id;
        internal readonly byte[] Bytes;
        internal readonly bool Annotate;
        internal bool Note {get{return Text!=null;}}
        static readonly HashSet<string> Allowed=new HashSet<string>(
            ".jpg .jpeg .png .heic .heif .webp .gif .avif .pdf .txt .mp3 .m4a .wav .mp4 .mov .webm".Split(' '),StringComparer.OrdinalIgnoreCase);
        // Even the suggested name in a save dialog must be a single ordinary
        // filename. No shell links, device names, bidi controls or streams.
        internal static bool SafeName(string value) {
            return !String.IsNullOrWhiteSpace(value) && value.Length<=120 && value==value.Trim() && value[0]!='.' &&
                value.IndexOfAny(Path.GetInvalidFileNameChars())<0 &&
                !value.Any(c=>Char.IsControl(c) || Char.GetUnicodeCategory(c)==UnicodeCategory.Format) &&
                !Regex.IsMatch(value,@"^(con|nul|prn|aux|com[0-9¹²³]|lpt[0-9¹²³]|conin\$|conout\$) *\.",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) &&
                Allowed.Contains(Path.GetExtension(value));
        }
        internal static bool ValidNote(string value) {
            return !String.IsNullOrWhiteSpace(value) && value.Length<=MaxNote && !value.Any(c=>
                (Char.IsControl(c) && c!='\n' && c!='\r' && c!='\t') || (c>='\u202a' && c<='\u202e') || (c>='\u2066' && c<='\u2069'));
        }
        internal PhoneItem(string text) {
            if(!ValidNote(text)) throw new InvalidDataException();
            Name="Atleyra.txt";Text=text;Bytes=Encoding.UTF8.GetBytes(text);Id=PhoneEnvelope.Token(PhoneEnvelope.RandomBytes(12));
        }
        internal PhoneItem(string name,byte[] data,bool annotate=false) {
            if(!SafeName(name) || data==null || data.Length==0 || data.Length>MaxBytes) throw new InvalidDataException();
            Name=name;Bytes=data;Annotate=annotate;Id=PhoneEnvelope.Token(PhoneEnvelope.RandomBytes(12));
        }
        internal static PhoneItem FromFile(string path) {
            if(!LocalPath(path) || !SafeName(Path.GetFileName(path))) throw new InvalidDataException();
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                if(file.Length==0 || file.Length>MaxBytes) throw new InvalidDataException();
                var bytes=new byte[(int)file.Length];
                for(int n=0;n<bytes.Length;) {
                    int size=file.Read(bytes,n,bytes.Length-n);
                    if(size<=0) throw new EndOfStreamException();
                    n+=size;
                }
                return new PhoneItem(Path.GetFileName(path),bytes);
            }
        }
        static bool LocalPath(string path) {
            if(String.IsNullOrWhiteSpace(path) || path.Length<4 || path[1]!=':' || path[2]!='\\' || path.IndexOf(':',2)>=0) return false;
            var drive=new DriveInfo(Path.GetPathRoot(path));
            return drive.DriveType==DriveType.Fixed || drive.DriveType==DriveType.Removable;
        }
        internal static bool SafeDestination(string path,string extension) {
            return LocalPath(path) && SafeName(Path.GetFileName(path)) &&
                String.Equals(extension,Path.GetExtension(path),StringComparison.OrdinalIgnoreCase);
        }
        [DllImport("kernel32.dll",EntryPoint="CreateFileW",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
        static extern SafeFileHandle OpenStream(string name,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
        internal static void MarkIncoming(string file) {
            // .NET Framework FileStream(string) rejects NTFS stream syntax.
            // Mark only our own temporary file, with no URL, QR or sender ID.
            if(!String.Equals(new DriveInfo(Path.GetPathRoot(file)).DriveFormat,"NTFS",StringComparison.OrdinalIgnoreCase)) return;
            using(var handle=OpenStream(file+":Zone.Identifier",0x40000000,0,IntPtr.Zero,1,0,IntPtr.Zero)) {
                if(handle.IsInvalid) throw new IOException();
                using(var stream=new FileStream(handle,FileAccess.Write)) {
                    var marker=Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n");
                    stream.Write(marker,0,marker.Length);stream.Flush(true);
                }
            }
        }
        internal void SaveAs(string path) {
            if(!SafeDestination(path,Path.GetExtension(Name)))
                throw new InvalidDataException();
            if(new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace<Bytes.Length+128L*1024*1024) throw new IOException();
            string tmp=Path.Combine(Path.GetDirectoryName(path),".atleyra-"+Guid.NewGuid().ToString("N")+".tmp");
            bool owned=false;
            try {
                using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    owned=true;stream.Write(Bytes,0,Bytes.Length);stream.Flush(true);
                }
                MarkIncoming(tmp);
                File.Move(tmp,path);owned=false;
            } finally {if(owned) File.Delete(tmp);}
        }
    }

    enum PhoneAccess { Files, Player, Screen }
    enum PhonePurpose { Personal, Guest, Group }
    enum PhoneStage { Scan, Compare, Connected, Ended }
    sealed class PhoneView {
        internal readonly PhoneStage Stage;
        internal readonly PhoneAccess Access;
        internal readonly string Pin;
        internal readonly PhoneItem Incoming,Outgoing;
        internal readonly int Seconds,Progress;
        internal PhoneView(PhoneStage stage,PhoneAccess access,string pin,PhoneItem incoming,PhoneItem outgoing,int seconds,int progress) {
            Stage=stage;Access=access;Pin=pin;Incoming=incoming;Outgoing=outgoing;Seconds=seconds;Progress=progress;
        }
    }

    // One link, one phone, no implicit clipboard, directory or shell access.
    // All changes, including revocation, are serialized with message processing.
    sealed partial class PhoneExchange : IDisposable {
        internal const int Chunk=256*1024,PacketLimit=Chunk+1024;
        static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        readonly Func<DateTime> clock;
        readonly object gate=new object();
        readonly string room=PhoneEnvelope.Token(PhoneEnvelope.RandomBytes(12));
        DateTime deadline,absolute,nextControl;
        PhoneEnvelope envelope;
        PhoneStage stage;
        PhoneAccess access;
        string peer,pin,url,partialName;
        int last,received,permissionVersion;
        bool canLock;
        internal readonly PhonePurpose Purpose;
        internal bool Personal {get{return Purpose==PhonePurpose.Personal;}}
        internal bool Detached {get{lock(gate) return stage==PhoneStage.Connected && peer==null;}}
        internal bool CanLock {get{lock(gate) return canLock;}}
        internal bool AllowLock(bool value) {
            lock(gate) {
                if(!Alive() || stage!=PhoneStage.Connected || peer==null || !Personal || access!=PhoneAccess.Screen) return false;
                canLock=value;permissionVersion++;Notify();return true;
            }
        }
        byte[] partialData;
        PhoneItem incoming,outgoing;
        internal event Action Changed;
        internal event Action<string,int> Control;
        internal string Room {get{return room;}}
        internal string Link {get{lock(gate) return stage==PhoneStage.Scan?url:null;}}
        internal PhoneExchange(string origin,Func<DateTime> clock,PhonePurpose purpose=PhonePurpose.Personal) {
            this.clock=clock;
            Purpose=purpose;
            byte[] key=PhoneEnvelope.RandomBytes(32);
            envelope=new PhoneEnvelope(key);
            url=origin+"/#"+room+PhoneEnvelope.Token(key);
            Array.Clear(key,0,key.Length);
            if(url.Length>106) throw new InvalidDataException();
            deadline=clock().AddMinutes(purpose==PhonePurpose.Group?10:2);
            if(purpose==PhonePurpose.Group) absolute=deadline;
        }
        bool Alive() {
            if(stage==PhoneStage.Ended) return false;
            if(clock()<deadline) return true;
            End();return false;
        }
        void Notify() {var changed=Changed;if(changed!=null) changed();}
        void Active() {
            var limit=clock().AddMinutes(10);
            deadline=limit<absolute?limit:absolute;
        }
        internal PhoneView View() {
            lock(gate) {
                Alive();
                return new PhoneView(stage,access,pin,incoming,outgoing,
                    stage==PhoneStage.Ended?0:Math.Max(0,(int)Math.Ceiling((deadline-clock()).TotalSeconds)),
                    partialData==null?-1:received*100/partialData.Length);
            }
        }
        internal bool Approve(PhoneAccess grant) {
            lock(gate) {
                if(!Alive() || stage!=PhoneStage.Compare || !Enum.IsDefined(typeof(PhoneAccess),grant)) return false;
                if(!Personal && grant!=PhoneAccess.Files) return false;
                stage=PhoneStage.Connected;pin=null;access=grant;permissionVersion++;
                absolute=clock().AddHours(1);Active();Notify();return true;
            }
        }
        internal bool ChangeAccess(PhoneAccess grant) {
            lock(gate) {
                if(!Alive() || !Personal || peer==null || stage!=PhoneStage.Connected || !Enum.IsDefined(typeof(PhoneAccess),grant)) return false;
                access=grant;canLock=false;permissionVersion++;Active();Notify();return true;
            }
        }
        internal bool Offer(PhoneItem item) {
            lock(gate) {
                if(!Alive() || !Personal || peer==null || stage!=PhoneStage.Connected || (outgoing!=null && item!=null)) return false;
                outgoing=item;Active();Notify();return true;
            }
        }
        internal bool Take(PhoneItem item,Action<PhoneItem> save) {
            lock(gate) {
                if(!Alive() || stage!=PhoneStage.Connected || item==null || incoming!=item) return false;
                if(save!=null) save(item);
                incoming=null;
                if(!Personal || peer==null) End();else {Active();Notify();}
                return true;
            }
        }
        void ResetUpload() {partialData=null;partialName=null;received=0;}
        void End() {
            if(stage==PhoneStage.Ended) return;
            stage=PhoneStage.Ended;permissionVersion++;access=PhoneAccess.Files;
            incoming=outgoing=null;ResetUpload();envelope=null;pin=peer=url=null;canLock=false;slides=null;
            senders.Clear();collection.Clear();Notify();
        }
        public void Dispose() {lock(gate) End();}
        internal static bool Allows(PhoneAccess level,string action) {
            return level==PhoneAccess.Screen && action=="screen" ||
                (level==PhoneAccess.Player || level==PhoneAccess.Screen) &&
                (action=="prev" || action=="toggle" || action=="next" || action=="louder" || action=="quieter");
        }
        bool Authorized(string action) {
            return Personal && (Allows(access,action) || (action=="lock" && canLock && access==PhoneAccess.Screen) ||
                (slides!=null && (action=="slide-prev" || action=="slide-next")));
        }
        internal bool StillAllowed(string action,int version) {
            lock(gate) return Alive() && peer!=null && stage==PhoneStage.Connected && version==permissionVersion && Authorized(action);
        }
        internal byte[] Receive(byte[] packet) {
            lock(gate) {
                if(!Alive()) return null;
                string aad;
                var box=envelope;
                byte[] data=box.Read(packet,out aad);
                int end=Array.IndexOf(data,(byte)10,0,Math.Min(512,data.Length));
                if(end<0) return null;
                string[] fields=Utf8.GetString(data,0,end).Split(' ');
                int n;
                if(fields.Length!=3 || !Regex.IsMatch(fields[0],@"\A[A-Za-z0-9_-]{22}\z") ||
                    !Int32.TryParse(fields[1],NumberStyles.None,CultureInfo.InvariantCulture,out n) || n<=0) return null;
                string who=fields[0],op=fields[2];
                int start=end+1,size=data.Length-start;
                if(Purpose==PhonePurpose.Group) return GroupRequest(who,n,op,data,start,size,aad);
                if(stage==PhoneStage.Scan) {
                    if(op!="pair" || size!=6) return null;
                    string compare=Utf8.GetString(data,start,size);
                    if(!Regex.IsMatch(compare,@"\A[0-9]{6}\z")) return null;
                    pin=compare;peer=who;url=null;stage=PhoneStage.Compare;Notify();
                }
                if(who!=peer || n<=last) return null;
                last=n;
                string error=null;
                byte[] chunk=null;
                if(op=="bye" && incoming==null) End();
                else if(op=="bye") {
                    // An already delivered item can still be saved after the phone closes.
                    access=PhoneAccess.Files;permissionVersion++;canLock=false;slides=null;
                    outgoing=null;peer=null;ResetUpload();Notify();
                }
                else if(stage==PhoneStage.Connected && op!="status" && op!="pair") {
                    error=Process(op,data,start,size,out chunk);
                    if(error==null) Active();
                } else if(op!="pair" && op!="status") error="denied";
                var reply=new {
                    stage=stage.ToString(),error=error,access=(int)access,guest=!Personal,@lock=canLock,slides=SlideInfo(),
                    busy=incoming!=null,received=received,chunk=Chunk,limit=PhoneItem.MaxBytes,
                    share=outgoing==null?null:new {id=outgoing.Id,name=outgoing.Name,note=outgoing.Note,size=outgoing.Bytes.Length,annotate=outgoing.Annotate}
                };
                var header=Utf8.GetBytes(new JavaScriptSerializer().Serialize(reply)+"\n");
                if(chunk==null) return box.Reply(header,aad);
                byte[] frame=new byte[header.Length+chunk.Length];Buffer.BlockCopy(header,0,frame,0,header.Length);
                Buffer.BlockCopy(chunk,0,frame,header.Length,chunk.Length);
                return box.Reply(frame,aad);
            }
        }
        string Process(string op,byte[] data,int start,int size,out byte[] chunk) {
            chunk=null;
            if(!Personal && op!="file" && op!="part" && op!="cancel") return "denied";
            if(op=="part") {
                if(partialData==null || size<=4 || size>Chunk+4 || size-4>partialData.Length-received ||
                    BitConverter.ToInt32(data,start)!=received) return "offset";
                Buffer.BlockCopy(data,start+4,partialData,received,size-4);
                received+=size-4;
                if(received==partialData.Length) {
                    incoming=new PhoneItem(partialName,partialData);ResetUpload();Notify();
                }
                return null;
            }
            if(size>PhoneItem.MaxNote*4) return "size";
            string value=Utf8.GetString(data,start,size);
            if(op=="slide") {
                if(slides==null || value!=slides.Id) return "gone";
                chunk=slides.Image;return null;
            }
            if(op=="cancel") {ResetUpload();Notify();return null;}
            if(op=="note" || op=="file") {
                if(incoming!=null || partialData!=null) return "busy";
                if(op=="note") {
                    if(!PhoneItem.ValidNote(value)) return "text";
                    incoming=new PhoneItem(value);
                } else {
                    int total;
                    string[] meta=value.Split('\n');
                    if(meta.Length!=2 || !PhoneItem.SafeName(meta[1])) return "type";
                    if(!Int32.TryParse(meta[0],NumberStyles.None,CultureInfo.InvariantCulture,out total) ||
                        total<=0 || total>PhoneItem.MaxBytes) return "size";
                    partialData=new byte[total];partialName=meta[1];received=0;
                }
                Notify();return null;
            }
            if(op=="get") {
                var parts=value.Split(' ');
                int offset;
                if(outgoing==null || parts.Length!=2 || parts[0]!=outgoing.Id ||
                    !Int32.TryParse(parts[1],NumberStyles.None,CultureInfo.InvariantCulture,out offset) ||
                    offset<0 || offset>=outgoing.Bytes.Length) return "gone";
                chunk=new byte[Math.Min(Chunk,outgoing.Bytes.Length-offset)];
                Buffer.BlockCopy(outgoing.Bytes,offset,chunk,0,chunk.Length);
                return null;
            }
            if(op=="done") {
                if(outgoing==null || value!=outgoing.Id) return "gone";
                outgoing=null;Notify();return null;
            }
            if(!Authorized(op) || size!=0 || Control==null) return "denied";
            if(clock()<nextControl) return "slow";
            nextControl=clock().AddMilliseconds(op=="screen"?3000:350);
            Control(op,permissionVersion);
            return null;
        }
    }
}
