using System;
using System.Text;
using System.IO;
using System.Windows.Input;
using System.Net;
using System.Net.NetworkInformation;
using System.Linq;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            internal void WifiFixture(params PhoneNetwork[] choices) {
                if(!host.checking) throw new InvalidOperationException();
                interfaces=choices;interfaceIndex=0;
                PhoneShow(PhoneStep.Network);
            }
            internal void PhoneFixture(PhoneExchange simulated,string testUrl) {
                if(!host.checking) throw new InvalidOperationException();
                session=simulated;purpose=simulated.Purpose;
                if(testUrl!=null) codeImage=PhoneCode.Render(testUrl);
                PhoneShow(PhoneStep.Link);
            }
            internal PhoneItem[] PaperFixture(bool start) {
                if(!host.checking) throw new InvalidOperationException();
                if(start) {
                    var examples=new PhoneItem[3];
                    for(int i=0;i<3;i++) {
                        using(var source=typeof(IslandScene).Assembly.GetManifestResourceStream("Orbit.Sky"+(i+1)))
                        using(var image=new MemoryStream()) {
                            source.CopyTo(image);
                            examples[i]=new PhoneItem("Sample-"+i+".jpg",image.ToArray());
                        }
                    }
                    papers=examples;PhoneShow(PhoneStep.Link);
                }
                return papers.ToArray();
            }
            internal void SnipFixture(PhoneItem capture) {
                if(!host.checking) throw new InvalidOperationException();
                snip=capture;sheetImage=null;PhoneShow(PhoneStep.Snip);
            }
        }
        static Func<string,byte[]> TestPacket(PhoneExchange s) {
            string token=s.Link.Substring(s.Link.IndexOf('#')+17);
            var e=new PhoneEnvelope(Convert.FromBase64String(token.Replace('_','/').Replace('-','+')+"="));
            return data=>e.Reply(Encoding.UTF8.GetBytes(data),"Atleyra phone 1 request");
        }
        void CheckPhoneFlow() {
            const string a="aaaaaaaaaaaaaaaaaaaaaa ",b="bbbbbbbbbbbbbbbbbbbbbb ";
            const string synthetic="ATLEYRA-PREVIEW-DEMO-NO-CONNECTION";
            var time=DateTime.UtcNow;
            var lan=new PhoneNetwork(IPAddress.Parse("192.168.2.11"),IPAddress.Parse("255.255.255.0"));
            Assert(lan.Allows(IPAddress.Parse("192.168.2.5")) && !lan.Allows(IPAddress.Parse("192.168.3.5")) &&
                !lan.Allows(IPAddress.Parse("203.0.113.1")) && !lan.Allows(IPAddress.IPv6Loopback),"Subnet boundary");
            Assert(PhoneNetwork.Eligible(NetworkInterfaceType.Wireless80211,OperationalStatus.Up,lan.Address,lan.Mask) &&
                !PhoneNetwork.Eligible(NetworkInterfaceType.Wireless80211,OperationalStatus.Down,lan.Address,lan.Mask) &&
                !PhoneNetwork.Eligible(NetworkInterfaceType.Tunnel,OperationalStatus.Up,lan.Address,lan.Mask) &&
                !PhoneNetwork.Eligible(NetworkInterfaceType.Ethernet,OperationalStatus.Up,lan.Address,lan.Mask),"Only active Wi-Fi");
            foreach(string ip in new[]{"192.168.2.0","192.168.2.255","192.168.2.11","100.70.2.1","127.0.0.1","169.254.1.1"})
                Assert(!lan.Allows(IPAddress.Parse(ip)),"Do not accept self, a broadcast or a different network");
            foreach(string mask in new[]{"255.0.0.0","255.0.255.0","255.255.255.255","255.255.255.254"})
                Assert(!PhoneNetwork.Eligible(NetworkInterfaceType.Wireless80211,OperationalStatus.Up,lan.Address,IPAddress.Parse(mask)),"Reject unusable masks");
            Assert(!PhoneNetwork.Eligible(NetworkInterfaceType.Wireless80211,OperationalStatus.Up,IPAddress.Parse("203.0.113.45"),lan.Mask),"Do not expose a routable address");
            foreach(string name in new[]{"..\\doc.txt","a:b.jpg","A.hta","clock.exe","NUL.jpg","con .png","..","x\u202eby.jpg","x.PDF.lnk","clip.svg"})
                Assert(!PhoneItem.SafeName(name),"Inert files and safe names");
            Assert(PhoneItem.SafeName("Закат 01.Jpg") && !PhoneItem.ValidNote("\0"),"Russian filename and plain text");
            string attachment=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"transfer-"+Guid.NewGuid().ToString("N")+".txt");
            try {
                var file=new PhoneItem("Документ.txt",Encoding.UTF8.GetBytes("Только тест"));
                file.SaveAs(attachment);
                bool refused=false;
                try {new PhoneItem("Подмена.txt",Encoding.UTF8.GetBytes("Другое")).SaveAs(attachment);}
                catch(IOException) {refused=true;}
                Assert(refused && File.ReadAllBytes(attachment).SequenceEqual(file.Bytes),"No overwrite on attachment save");
            } finally {if(File.Exists(attachment)) File.Delete(attachment);}
            ClickSetting("Телефон");CheckSettingsPage(Section.Phone);Snapshot("phone-start");
            center.WifiFixture();CheckSettingsPage(Section.Phone);Snapshot("phone-no-wifi");
            center.WifiFixture(lan,new PhoneNetwork(IPAddress.Parse("10.1.2.5"),lan.Mask));CheckSettingsPage(Section.Phone);
            Snapshot("phone-multiple");
            center.HandleKey(Key.Escape);CheckSettingsPage(Section.Phone);
            var one=new PhoneExchange("http://127.0.0.1:9876",()=>time);
            var make=TestPacket(one);
            center.PhoneFixture(one,synthetic);CheckSettingsPage(Section.Phone);Snapshot("phone-qr");
            Assert(one.Receive(make(a+"1 note\nНе принято"))==null,"Pair first");
            var pair=make(a+"2 pair\n482106");
            Assert(one.Receive(pair)!=null && one.View().Pin=="482106" && one.Link==null,"One-use QR");
            Assert(one.Receive(pair)==null && one.Receive(make(b+"3 pair\n482106"))==null,"Reject replay and second phone");
            one.Receive(make(a+"3 note\nНе принято"));
            Assert(one.View().Incoming==null,"Pending approval has no access");
            center.PhoneFixture(one,null);CheckSettingsPage(Section.Phone);Snapshot("phone-compare");
            ClickSetting("Код совпадает");CheckSettingsPage(Section.Phone);Snapshot("phone-connected");
            int count=0,issued=0;
            one.Control+=delegate(string op,int version) {count++;issued=version;};
            one.Receive(make(a+"4 toggle\n"));
            Assert(count==0 && !one.AllowLock(true),"Pairing is not a remote-control permission");
            ClickSetting("Пульт");CheckSettingsPage(Section.Phone);ClickSetting("Музыка и экран");Snapshot("phone-access");
            ClickSetting("Разрешить");
            one.Receive(make(a+"5 lock\n"));one.Receive(make(a+"6 toggle\n"));
            Assert(count==1 && one.StillAllowed("toggle",issued) && !one.StillAllowed("lock",issued),"Separate lock right");
            one.ChangeAccess(PhoneAccess.Files);
            Assert(!one.StillAllowed("toggle",issued),"Queued events cannot outlive permission");
            one.Receive(make(a+"7 note\nВыезд в 18:30"));
            var pending=one.View().Incoming;
            Assert(pending!=null && pending.Text=="Выезд в 18:30","Explicit receipt");
            center.PhoneFixture(one,null);ClickSetting("Прочесть");CheckSettingsPage(Section.Phone);
            center.HandleKey(Key.Escape);ClickSetting("Отклонить");
            Assert(one.View().Incoming==null,"Reject without saving");
            ClickSetting("Презентация");CheckSettingsPage(Section.Phone);Snapshot("phone-talk");
            ClickSetting("Отмена");ClickSetting("Уменьшить");CheckSettingsPage(Section.Phone);Snapshot("phone-small");
            ClickSetting("Отключить");
            Assert(one.View().Stage==PhoneStage.Ended && one.Receive(make(a+"8 louder\n"))==null,"Stop revokes everything");
            var other=new PhoneExchange("http://127.0.0.1:9876",()=>time);
            var next=TestPacket(other);
            other.Receive(next(a+"1 pair\n174288"));
            center.PhoneFixture(other,null);ClickSetting("Отказать");
            Assert(!other.Approve(PhoneAccess.Player),"Deny is final");
            var idle=new PhoneExchange("http://127.0.0.1:9876",()=>time);
            var pack=TestPacket(idle);
            time=time.AddMinutes(2);
            Assert(idle.Receive(pack(a+"1 pair\n123456"))==null && idle.View().Stage==PhoneStage.Ended,"Expired QR");
            var ttl=new PhoneExchange("http://127.0.0.1:9876",()=>time);
            pack=TestPacket(ttl);ttl.Receive(pack(a+"1 pair\n135124"));ttl.Approve(PhoneAccess.Files);
            ttl.Receive(pack(a+"2 file\n90000000\nfile.txt"));
            Assert(ttl.View().Progress<0,"Bound allocated upload memory");
            time=time.AddMinutes(9);ttl.Receive(pack(a+"3 status\n"));time=time.AddMinutes(1);
            Assert(ttl.View().Stage==PhoneStage.Ended,"Polling cannot renew idle consent");
            var closed=new PhoneExchange("http://127.0.0.1:9876",()=>time);
            pack=TestPacket(closed);closed.Receive(pack(a+"1 pair\n423192"));closed.Approve(PhoneAccess.Screen);
            closed.Receive(pack(a+"2 note\nГотово"));var held=closed.View().Incoming;
            closed.Receive(pack(a+"3 bye\n"));
            Assert(closed.Detached && !closed.Offer(new PhoneItem("Test")) && !closed.ChangeAccess(PhoneAccess.Screen) &&
                closed.Take(held,null) && closed.View().Stage==PhoneStage.Ended,"Only the pending item survives disconnection");
            var group=new PhoneExchange("http://127.0.0.1:9876",()=>time,PhonePurpose.Group);
            center.PhoneFixture(group,synthetic);CheckSettingsPage(Section.Phone);Snapshot("phone-group-start");
            var pages=center.PaperFixture(true);
            CheckSettingsPage(Section.Phone);Snapshot("phone-group-qr");
            ClickSetting("Завершить сбор");CheckSettingsPage(Section.Phone);Snapshot("phone-paper");
            Assert(group.View().Stage==PhoneStage.Ended,"Freeze the QR before reviewing the collection");
            ClickSetting("Следующее фото");ClickSetting("Сдвинуть влево");
            Assert(center.PaperFixture(false)[0]==pages[1],"Paper order");
            ClickSetting("Сдвинуть вправо");CheckSettingsPage(Section.Phone);Snapshot("phone-paper-next");ClickSetting("Убрать");CheckSettingsPage(Section.Phone);
            Assert(center.PaperFixture(false).Length==2,"Remove a page");
            ClickSetting("Вернуть убранное фото");
            Assert(center.PaperFixture(false).SequenceEqual(pages),"Undo reinserts at the original position");
            ClickSetting("Готово");
            center.SnipFixture(new PhoneItem("Preview.png",new byte[]{1,2,3},true));
            CheckSettingsPage(Section.Phone);
            Assert(!VisibleButtons(center.shell).Single(k=>System.Windows.Automation.AutomationProperties.GetName(k)=="Передать фрагмент").IsEnabled,
                "A missing preview can never authorize a send");
            ClickSetting("Отмена");
            center.SnipFixture(new PhoneItem("Example.jpg",pages[1].Bytes,true));
            CheckSettingsPage(Section.Phone);Snapshot("phone-moment");ClickSetting("Отмена");
            center.HandleKey(Key.Escape);CheckSettingsPage(Section.Home);
            ClickSetting("Виджеты");CheckSettingsPage(Section.Tools);Snapshot("toolbox");
            center.HandleKey(Key.Escape);CheckSettingsPage(Section.Home);
        }
        void CheckUpdateFlow() {
            const string version="60100.0.1";
            var example=new Preferences();
            Assert(!UpdatePolicy.CanPrepare(example,version,null,false,false),"No automatic downloads by default");
            example.AutoDownload=true;
            Assert(UpdatePolicy.CanPrepare(example,version,null,false,false) &&
                !UpdatePolicy.CanPrepare(example,version,version,false,false) &&
                !UpdatePolicy.CanPrepare(example,version,null,true,false) &&
                !UpdatePolicy.CanPrepare(example,version,null,false,true) &&
                !UpdatePolicy.CanPrepare(example,ReleaseInfo.Version,null,false,false),"Only a new direct release");
            example.SkipVersion=version;
            Assert(!UpdatePolicy.CanPrepare(example,version,null,false,false),"Honor skipped versions");
            example.SkipVersion="";example.HoldDownload=version;
            Assert(!UpdatePolicy.CanPrepare(example,version,null,false,false) && !UpdatePolicy.RoomFor(512,1024*1024*1024) &&
                UpdatePolicy.RoomFor(512,1024*1024*1024+512),"Cancelled releases and disk reserve");
            bool previous=prefs.AutoUpdates,auto=prefs.AutoDownload;
            prefs.AutoUpdates=true;prefs.AutoDownload=false;
            ClickSetting("Обновления");CheckSettingsPage(Section.Updates);Snapshot("updates-source");
            if(!Distribution.Store) {
                ClickSetting("Автозагрузка выкл.");CheckSettingsPage(Section.Updates);Snapshot("updates-consent");
                center.HandleKey(Key.Escape);
                Assert(!prefs.AutoDownload && updateFetch==null && InSettings,"Esc declines preparation");
                ClickSetting("Автозагрузка выкл.");ClickSetting("Разрешить автозагрузку");
                Assert(prefs.AutoUpdates && prefs.AutoDownload && updateFetch==null && prepared==null,"Preparation cannot install");
                ClickSetting("Автопроверка вкл.");
                Assert(!prefs.AutoUpdates && !prefs.AutoDownload,"Turning off checking revokes automatic downloads");
            } else {
                Assert(!VisibleButtons(center.shell).Any(x=>System.Windows.Automation.AutomationProperties.GetName(x).StartsWith("Автозагрузка")),"Store only");
            }
            prefs.AutoUpdates=previous;prefs.AutoDownload=auto;
            center.HandleKey(Key.Escape);CheckSettingsPage(Section.Home);
        }
    }
}
