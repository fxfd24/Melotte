using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            int phoneEpoch;
            double nextPhonePulse,nextNetworkCheck;
            bool networkCheck;
            PhoneNetwork selectedNetwork;
            bool CurrentPhone(int id) {return id==phoneEpoch && !gone && active==Section.Phone;}
            void ClosePhone() {
                phoneEpoch++;
                if(phoneWork!=null) phoneWork.Cancel();
                phoneWork=null;
                if(slideLink!=null) {slideLink.Dispose();slideLink=null;}
                var old=route;
                route=null;
                if(old!=null) old.Dispose();
                else if(session!=null) session.Dispose();
                session=null;codeImage=sheetImage=null;selectedNetwork=null;
                papers=new PhoneItem[0];snip=droppedPage=null;phoneHint=ocrText=null;typedNote="";
                withNotes=networkCheck=loading=editingOutbound=false;phoneStep=PhoneStep.Start;
                interfaces=new PhoneNetwork[0];interfaceIndex=0;relayAddress="";
            }
            void EndPhone() {ClosePhone();PhoneShow(PhoneStep.Start,"Сеанс закрыт. Для подключения нужен новый QR.");}
            async void FindNetwork() {
                if(loading || host.checking) return;
                int id=++phoneEpoch;
                interfaceIndex=0;loading=true;PhoneShow(PhoneStep.Network);
                try {
                    var networks=await Task.Run(()=>PhoneNetwork.Available());
                    if(!CurrentPhone(id)) return;
                    interfaces=networks;
                } catch(Exception) {if(CurrentPhone(id)) interfaces=new PhoneNetwork[0];}
                finally {if(CurrentPhone(id)) {loading=false;PhoneShow(PhoneStep.Network);}}
            }
            void StartDirect() {
                if(host.checking || interfaceIndex>=interfaces.Length || route!=null) return;
                try {
                    selectedNetwork=interfaces[interfaceIndex];
                    ConnectPhone(new PhoneDirect(selectedNetwork,purpose));
                } catch(Exception) {
                    ClosePhone();PhoneShow(PhoneStep.Start,"Проверь выбранную сеть и разрешение Windows для Атлейры.");
                }
            }
            async void StartRelay(string invite) {
                if(host.checking || loading || route!=null) return;
                if(!PhoneRelay.ValidOrigin(relayAddress) || !PhoneRelay.ValidInvite(invite)) {
                    PhoneHint("Проверь адрес HTTPS без пути и ключ из 24–96 символов.");return;
                }
                int id=++phoneEpoch;
                loading=true;PhoneShow(PhoneStep.Relay);
                try {
                    var relay=new PhoneRelay(relayAddress,purpose);
                    route=relay;
                    await relay.Register(invite);
                    if(!CurrentPhone(id)) {relay.Dispose();return;}
                    loading=false;ConnectPhone(relay);
                } catch(Exception) {
                    if(!CurrentPhone(id)) return;
                    string address=relayAddress;
                    ClosePhone();relayAddress=address;
                    PhoneShow(PhoneStep.Relay,"Не удалось подключиться. Проверь сервер, сеть и ключ.");
                }
            }
            void ConnectPhone(IPhoneRoute current) {
                route=current;
                var connected=session=current.Session;
                int id=++phoneEpoch;
                current.Failed+=delegate {DispatchPhone(id,delegate {
                    LostConnection("Соединение потеряно.");
                });};
                connected.Changed+=delegate {DispatchPhone(id,delegate {
                    var view=connected.View();
                    if(view.Stage==PhoneStage.Ended) {ExpirePhone();return;}
                    if(purpose==PhonePurpose.Group) papers=connected.Pages;
                    if(phoneStep==PhoneStep.Link || phoneStep==PhoneStep.Small) {
                        if(view.Incoming!=null) phoneStep=PhoneStep.Link;
                        Page(Section.Phone,false);
                    }
                });};
                connected.Control+=delegate(string command,int version) {DispatchPhone(id,delegate {
                    if(connected.StillAllowed(command,version)) ControlPhone(command);
                });};
                nextNetworkCheck=Now+5;
                PhoneShow(PhoneStep.Link);
                current.Start();
            }
            void DispatchPhone(int id,Action action) {
                if(host.Dispatcher.HasShutdownStarted) return;
                host.Dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(delegate {if(CurrentPhone(id)) action();}));
            }
            void ExpirePhone() {
                LostConnection("Сеанс завершён.");
            }
            void LostConnection(string reason) {
                if(purpose==PhonePurpose.Group && papers.Length>0) {
                    FinishCollection();PhoneHint(reason+" Проверь полученные страницы.");return;
                }
                ClosePhone();PhoneShow(PhoneStep.Start,reason+" Создай новый QR, чтобы продолжить.");
            }
            async void CheckActiveNetwork() {
                if(networkCheck || selectedNetwork==null) return;
                int id=phoneEpoch;
                networkCheck=true;
                try {
                    var net=selectedNetwork;
                    bool ok=await Task.Run(()=>net.Current());
                    if(!ok && CurrentPhone(id)) {
                        LostConnection("Сеть изменилась. Я закрыл соединение.");
                    }
                } finally {if(CurrentPhone(id)) networkCheck=false;}
            }
            internal void PhoneTick(double now) {
                if(session==null || now<nextPhonePulse || gone) return;
                nextPhonePulse=now+1;
                var v=session.View();
                if(v.Stage==PhoneStage.Ended) {ExpirePhone();return;}
                if(linkTime!=null) linkTime.Text=Counter.Format(v.Seconds,true);
                if(uploadStatus!=null) uploadStatus.Text=v.Progress<0?"Жду файл с телефона":"Получаю   ·   "+v.Progress+"%";
                if(now>nextNetworkCheck) {nextNetworkCheck=now+5;CheckActiveNetwork();}
                if(slideLink!=null) RefreshSlide();
            }
            [DllImport("user32.dll")] static extern bool LockWorkStation();
            [DllImport("user32.dll",EntryPoint="PostMessageW")] static extern bool PostMonitor(IntPtr window,uint message,IntPtr wp,IntPtr lp);
            void ControlPhone(string command) {
                if(host.checking || session==null) return;
                switch(command) {
                    case "prev": if(host.media.Available) host.media.Previous();break;
                    case "next": if(host.media.Available) host.media.Next();break;
                    case "toggle": if(host.media.Available) host.media.Toggle();break;
                    case "louder": if(host.devices.HasAudio && !host.devices.Muted) host.devices.SetVolume(Math.Min(100,host.devices.Volume+4));break;
                    case "quieter": if(host.devices.HasAudio && !host.devices.Muted) host.devices.SetVolume(Math.Max(0,host.devices.Volume-4));break;
                    case "screen": PostMonitor(host.hwnd,0x0112,new IntPtr(0xf170),new IntPtr(2));break;
                    case "lock": EndPhone();LockWorkStation();break;
                    case "slide-prev":case "slide-next":
                        if(slideLink!=null) {
                            try {slideLink.Step(command=="slide-next");RefreshSlide();}
                            catch(Exception) {StopSlides("Показ PowerPoint завершился.");}
                        }
                        break;
                }
            }
            void RefreshSlide() {
                try {
                    var frame=slideLink.Read();
                    if(frame!=null) session.Present(frame,0);
                } catch(Exception) {StopSlides("Показ PowerPoint завершился.");}
            }
            void StartSlides() {
                if(host.checking || slideLink!=null || session==null) return;
                try {
                    slideLink=new SlideLink(withNotes);
                    if(!session.Present(slideLink.Read(),TalkMinutes[meetingLength])) {StopSlides();return;}
                    PhoneShow(PhoneStep.Small);
                } catch(Exception) {StopSlides("Открой один показ в PowerPoint. Доступ к остальным окнам не нужен.");}
            }
            void StopSlides(string message=null) {
                if(slideLink!=null) {slideLink.Dispose();slideLink=null;}
                if(session!=null) session.Present(null,0);
                withNotes=false;PhoneShow(PhoneStep.Link,message);
            }
            void OfferToPhone(PhoneItem item) {
                if(session==null || item==null) return;
                bool ready=session.Offer(item);
                typedNote="";snip=null;editingOutbound=false;
                PhoneShow(PhoneStep.Link,ready?null:"Дождись получения или отзови предыдущую передачу.");
            }
            async void ChoosePhoneFile() {
                if(host.checking || session==null) return;
                var box=new OpenFileDialog {
                    CheckFileExists=true,Multiselect=false,AddExtension=false,DereferenceLinks=false,
                    Filter="Фото, аудио, видео, PDF и TXT|*.jpg;*.jpeg;*.png;*.heic;*.heif;*.webp;*.gif;*.avif;*.pdf;*.txt;*.mp3;*.m4a;*.wav;*.mp4;*.mov;*.webm",
                    Title="Выбранный файл станет доступен телефону"
                };
                int id=phoneEpoch;
                host.dialog=true;
                try {
                    if(box.ShowDialog(host)!=true || !CurrentPhone(id)) return;
                    string path=box.FileName;
                    var item=await Task.Run(()=>PhoneItem.FromFile(path));
                    if(CurrentPhone(id)) OfferToPhone(item);
                } catch(Exception) {if(CurrentPhone(id)) PhoneHint("Выбери доступный локальный файл до 32 МБ.");}
                finally {host.dialog=false;}
            }
            void TakePhone(PhoneItem item,bool copy=false) {
                if(session==null) return;
                try {
                    bool ok=session.Take(item,copy?(Action<PhoneItem>)(o=>Clipboard.SetText(o.Text)):null);
                    if(!ok) return;
                    if(!session.Personal || session.View().Stage==PhoneStage.Ended) {EndPhone();return;}
                    PhoneShow(PhoneStep.Link,copy?"Текст скопирован.":null);
                } catch(Exception) {PhoneHint("Буфер обмена занят. Попробуй ещё раз.");}
            }
            void CopyPhoneText(string value) {
                if(host.checking) return;
                try {Clipboard.SetText(value);PhoneHint("Текст скопирован.");}
                catch(Exception) {PhoneHint("Не получилось скопировать. Выдели текст вручную.");}
            }
            string NewPath(string name) {
                if(host.checking) return null;
                var box=new SaveFileDialog {FileName=name,Filter="Файл (*"+Path.GetExtension(name)+")|*"+Path.GetExtension(name),
                    Title="Сохранить как новый файл",AddExtension=true,DefaultExt=Path.GetExtension(name),OverwritePrompt=false};
                host.dialog=true;
                try {return box.ShowDialog(host)==true?box.FileName:null;}
                finally {host.dialog=false;}
            }
            void SavePhone(PhoneItem item) {
                var current=session;
                if(current==null) return;
                int id=phoneEpoch;
                try {
                    string path=NewPath(item.Name);
                    if(path==null || !CurrentPhone(id)) return;
                    if(!current.Take(item,x=>x.SaveAs(path))) return;
                    bool stay=current.View().Stage==PhoneStage.Connected;
                    if(!stay) ClosePhone();
                    PhoneShow(stay?PhoneStep.Link:PhoneStep.Start,"Файл сохранён.");
                } catch(Exception) {if(CurrentPhone(id)) PhoneHint("Выбери новое имя и доступную папку на этом ПК.");}
            }
        }
    }
}
