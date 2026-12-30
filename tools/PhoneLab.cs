using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Orbit {
    // Built only by -PhoneLab. Never binds a LAN adapter, executes a real
    // control, reads the user's profile, screen or clipboard, or follows a URL.
    static class PhoneLab {
        static byte[] Picture(bool screenshot,int page=1) {
            using(var bmp=new Bitmap(800,500))
            using(var g=Graphics.FromImage(bmp))
            using(var font=new Font("Segoe UI",28,FontStyle.Bold))
            using(var ink=new SolidBrush(Color.FromArgb(13,31,51)))
            using(var blue=new SolidBrush(Color.FromArgb(64,109,214)))
            using(var stream=new MemoryStream()) {
                g.Clear(Color.FromArgb(245,248,255));
                g.DrawString("Мелотт   /   План "+page,font,ink,70,45);
                g.DrawString("Среда       Дизайн",font,ink,70,154);
                g.DrawString("Четверг    Проверка",font,ink,70,244);
                g.DrawString("Пятница   Запуск",font,blue,70,334);
                bmp.Save(stream,screenshot?ImageFormat.Png:ImageFormat.Jpeg);
                return stream.ToArray();
            }
        }
        static int Main(string[] args) {
            if(args.Length==1 && args[0]=="--profiles") {
                int total;
                var privateProfiles=PhoneNetwork.PrivateProfiles(out total);
                Console.WriteLine("Profiles read: {0}, private: {1}, eligible addresses: {2}",total,privateProfiles.Count,PhoneNetwork.Available().Length);
                return total>=0?0:1;
            }
            var mode=(PhonePurpose)Enum.Parse(typeof(PhonePurpose),args[0]);
            DateTime now=DateTime.UtcNow;
            IPhoneRoute route;
            if(args.Length==2) {
                int port=Int32.Parse(args[1]);
                if(port<1024 || port>65535) return 2;
                var relay=new PhoneRelay("http://127.0.0.1:"+port,mode);
                relay.Register("lab-only-not-a-production-invite").GetAwaiter().GetResult();
                route=relay;
            } else route=new PhoneDirect(new PhoneNetwork(IPAddress.Loopback,IPAddress.Loopback,false),mode);
            using(route) {
                var s=route.Session;
                var json=new JavaScriptSerializer();
                string action="";
                int controls=0;
                s.Control+=delegate(string name,int version) {if(s.StillAllowed(name,version)) {action=name;controls++;}};
                route.Start();
                string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".checks","phone-lab");
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder,"input.jpg"),Picture(false));
                File.WriteAllBytes(Path.Combine(folder,"screen.png"),Picture(true));
                Console.OutputEncoding=new UTF8Encoding(false);
                Console.WriteLine(json.Serialize(new {url=s.Link}));
                string op;
                while((op=Console.ReadLine())!=null && op!="quit") {
                    bool ok=true;
                    string result=null;
                    var before=s.View();
                    try {
                        switch(op) {
                            case "approve": ok=s.Approve(PhoneAccess.Files);break;
                            case "media": ok=s.ChangeAccess(PhoneAccess.Player);break;
                            case "full": ok=s.ChangeAccess(PhoneAccess.Screen) && s.AllowLock(true);break;
                            case "revoke":ok=s.ChangeAccess(PhoneAccess.Files);break;
                            case "offer":ok=s.Offer(new PhoneItem("Открыть в понедельник\nhttps://example.org/"));break;
                            case "share":ok=s.Offer(new PhoneItem("Example.txt",Enumerable.Range(0,644000).Select(i=>(byte)(i%256)).ToArray()));break;
                            case "moment":ok=s.Offer(new PhoneItem("Fragment.png",Picture(true),true));break;
                            case "clear":ok=s.Offer(null);break;
                            case "take":ok=s.Take(before.Incoming,null);break;
                            case "slides":ok=s.Present(new SlideFrame(1,4,"Открой пример",Picture(false)),2);break;
                            case "slide2":ok=s.Present(new SlideFrame(2,4,"Покажи примечания",Picture(false,2)),0);break;
                            case "no-slides":ok=s.Present(null,0);break;
                            case "pdf":
                                using(var pdf=File.Create(Path.Combine(folder,"book.pdf")))
                                    Paper.Pdf(pdf,mode==PhonePurpose.Group?s.Pages:new[]{before.Incoming},CancellationToken.None);
                                break;
                            case "ocr":
                                result=Paper.Recognize(mode==PhonePurpose.Group?s.Pages:new[]{before.Incoming},CancellationToken.None);break;
                            case "stop":s.Dispose();break;
                            case "view":break;
                            default:ok=false;break;
                        }
                    } catch(Exception ex) {ok=false;result=ex.GetType().Name;}
                    var v=s.View();
                    Console.WriteLine(json.Serialize(new {ok=ok,result=result,stage=v.Stage.ToString(),pin=v.Pin,
                        text=v.Incoming==null?null:v.Incoming.Text,name=v.Incoming==null?null:v.Incoming.Name,
                        bytes=v.Incoming==null?0:v.Incoming.Bytes.Length,offered=v.Outgoing!=null,controls=controls,
                        action=action,pages=s.Pages.Length,progress=v.Progress,uptime=(DateTime.UtcNow-now).TotalSeconds}));
                }
            }
            return 0;
        }
    }
}
