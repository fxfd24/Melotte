using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

namespace Orbit {
    sealed partial class PhoneExchange {
        const int MaxGuests=32, MaxPages=20, GroupSize=2*1024*1024;
        sealed class Sender {
            internal int Sequence,Position;
            internal byte[] Upload;
            internal DateTime Touched;
            internal void Reset() {Position=0;Upload=null;}
        }
        readonly Dictionary<string,Sender> senders=new Dictionary<string,Sender>();
        readonly List<PhoneItem> collection=new List<PhoneItem>();
        internal PhoneItem[] Pages { get {lock(gate) return collection.ToArray();} }
        internal PhoneItem[] CloseCollection() {
            lock(gate) {
                if(Purpose!=PhonePurpose.Group) return new PhoneItem[0];
                var result=collection.ToArray();End();return result;
            }
        }
        internal bool Exclude(PhoneItem item) {
            lock(gate) {
                if(!collection.Remove(item)) return false;
                Notify();return true;
            }
        }
        byte[] GroupRequest(string peerId,int n,string op,byte[] data,int start,int size,string aad) {
            Sender sender;
            if(!senders.TryGetValue(peerId,out sender)) {
                if(op!="pair" || senders.Count>=MaxGuests) return null;
                sender=new Sender();
                senders.Add(peerId,sender);
            }
            if(n<=sender.Sequence) return null;
            sender.Sequence=n;sender.Touched=clock();
            foreach(var other in senders.Values)
                if(other.Upload!=null && other.Touched.AddSeconds(45)<clock()) other.Reset();
            // A group phone has a write-only capability. No list, filenames,
            // return channel for documents, notes, slides or desktop commands.
            string error=GroupUpload(sender,op,data,start,size);
            var message=new {stage=op=="bye"?"Ended":"Connected",access=0,guest=true,group=true,
                error=error,chunk=Chunk,limit=GroupSize,busy=false,full=collection.Count>=MaxPages};
            return envelope.Reply(Utf8.GetBytes(new JavaScriptSerializer().Serialize(message)+"\n"),aad);
        }
        string GroupUpload(Sender sender,string op,byte[] data,int start,int size) {
            if(op=="status" || op=="pair") return null;
            if(op=="bye" || op=="cancel") {sender.Reset();return null;}
            if(collection.Count>=MaxPages) {sender.Reset();return "full";}
            if(op=="file") {
                if(size>180) return "type";
                int total;
                string[] f=Utf8.GetString(data,start,size).Split('\n');
                if(f.Length!=2 || f[1]!="Page.jpg") return "type";
                if(!Int32.TryParse(f[0],NumberStyles.None,CultureInfo.InvariantCulture,out total) ||
                    total<=0 || total>GroupSize) return "size";
                if(sender.Upload!=null || senders.Values.Count(x=>x.Upload!=null)>=4) return "busy";
                sender.Upload=new byte[total];return null;
            }
            if(op!="part") return "denied";
            if(sender.Upload==null || size<=4 || size>Chunk+4 || size-4>sender.Upload.Length-sender.Position ||
                BitConverter.ToInt32(data,start)!=sender.Position) return "offset";
            Buffer.BlockCopy(data,start+4,sender.Upload,sender.Position,size-4);sender.Position+=size-4;
            if(sender.Position<sender.Upload.Length) return null;
            var page=sender.Upload;
            sender.Reset();
            int w,h;
            if(!Paper.JpegSize(page,out w,out h) || w>2500 || h>2500) return "type";
            using(var sha=SHA256.Create()) {
                var digest=sha.ComputeHash(page);
                if(collection.Any(item=>item.Bytes.Length==page.Length && sha.ComputeHash(item.Bytes).SequenceEqual(digest))) return "duplicate";
            }
            collection.Add(new PhoneItem("Page-"+(collection.Count+1)+".jpg",page));
            Notify();return null;
        }
    }
}
