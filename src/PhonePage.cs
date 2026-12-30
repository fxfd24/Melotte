using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            enum PhoneStep { Start, Network, Relay, Link, Access, Text, Slides, Snip, Paper, Read, Busy, Small }
            PhoneStep phoneStep;
            PhonePurpose purpose;
            int phoneChoice,interfaceIndex,meetingLength=1;
            static readonly int[] TalkMinutes={5,10,20,30};
            bool withNotes;
            string phoneHint,relayAddress="",typedNote="",ocrText;
            TextBlock linkTime,uploadStatus;
            PhoneNetwork[] interfaces=new PhoneNetwork[0];
            IPhoneRoute route;
            PhoneExchange session;
            PhoneItem[] papers=new PhoneItem[0];
            PhoneItem snip;
            int paperIndex;
            BitmapSource sheetImage,codeImage;
            CancellationTokenSource phoneWork;
            SlideLink slideLink;
            bool loading;
            internal bool HoldPhone {get{return active==Section.Phone && (session!=null || loading || phoneWork!=null || papers.Length>0);}}
            void PhoneShow(PhoneStep step,string message=null) {
                if(gone || active!=Section.Phone) return;
                phoneStep=step;phoneHint=message;Page(Section.Phone,false);
            }
            void PhoneHint(string value) {phoneHint=value;PhoneShow(phoneStep,value);}
            bool PhoneBack() {
                if(phoneStep==PhoneStep.Start) return false;
                if(phoneStep==PhoneStep.Busy && phoneWork!=null) {phoneWork.Cancel();return true;}
                if(phoneStep==PhoneStep.Network || phoneStep==PhoneStep.Relay || phoneStep==PhoneStep.Link || phoneStep==PhoneStep.Small) {
                    ClosePhone();PhoneShow(PhoneStep.Start);return true;
                }
                if(phoneStep==PhoneStep.Read) {ocrText=null;PhoneShow(PhoneStep.Paper);return true;}
                if(phoneStep==PhoneStep.Paper) {
                    papers=new PhoneItem[0];sheetImage=null;droppedPage=null;
                    PhoneShow(session==null?PhoneStep.Start:PhoneStep.Link);return true;
                }
                typedNote="";snip=null;PhoneShow(session==null?PhoneStep.Start:PhoneStep.Link);return true;
            }
            void PhonePage() {
                Heading("Телефон",null);
                linkTime=uploadStatus=null;
                if(phoneStep==PhoneStep.Small) {body.Height=131;shell.Height=213;}
                switch(phoneStep) {
                    case PhoneStep.Start: PhoneStart();break;
                    case PhoneStep.Network: NetworkPage();break;
                    case PhoneStep.Relay: RelayPage();break;
                    case PhoneStep.Access: AccessPage();break;
                    case PhoneStep.Slides: SlidesPage();break;
                    case PhoneStep.Snip:
                        bool ready=PicturePreview(snip,282);
                        Paragraph(body,4,298,346,72,ready?"Только этот фрагмент попадёт на телефон. Там можно обвести важное и вернуть снимок на ПК.":"Выдели другой фрагмент. Без просмотра передать снимок нельзя.",15);
                        Btn(body,0,390,124,"Отмена",delegate {PhoneBack();},false,null,43);
                        Btn(body,132,390,228,"Передать фрагмент",delegate {if(ready) OfferToPhone(snip);},true,null,43).IsEnabled=ready;break;
                    case PhoneStep.Text: TextPage();break;
                    case PhoneStep.Paper: PaperPage();break;
                    case PhoneStep.Read:
                        Heading("Распознано",null);
                        InputField(0,0,360,349,"Текст документа",200000,ocrText,true,true);
                        Btn(body,0,363,173,"К фото",delegate {PhoneBack();},false,null,43);
                        Btn(body,182,363,178,"Копировать",delegate {CopyPhoneText(ocrText);},true,null,43);
                        Btn(body,0,415,360,"Сохранить текст",delegate {SaveDocument(true);},false,null,40);break;
                    case PhoneStep.Busy:
                        Heading("Документ",null);
                        UI.Put(body,UI.Icon("scan",52,cyan),154,110);
                        UI.Text(body,"Обрабатываю на ПК",0,186,360,21,UI.White,true,TextAlignment.Center);
                        Btn(body,60,275,240,"Отменить",delegate {if(phoneWork!=null) phoneWork.Cancel();},false,null,44);break;
                    default:
                        if(session==null) {phoneStep=PhoneStep.Start;PhoneStart();break;}
                        var view=session.View();
                        if(view.Stage==PhoneStage.Scan) QrPage(view);
                        else if(view.Stage==PhoneStage.Compare) ComparePage(view);
                        else if(view.Stage==PhoneStage.Connected) LinkedPage(view);
                        break;
                }
                if(phoneStep!=PhoneStep.Small && !String.IsNullOrEmpty(phoneHint))
                    Paragraph(body,4,466,352,55,phoneHint,13.3,amber);
            }
            void PhoneStart() {
                var top=UI.Box(body,0,0,360,112);
                var paint=new LinearGradientBrush(Color.FromRgb(28,52,76),Color.FromRgb(35,29,61),25);
                UI.Panel(top,0,0,360,112,21,paint);
                UI.Put(top,UI.Icon("device",32,cyan),32,23);
                UI.Put(top,UI.Icon("pc",38,violet),287,20);
                for(int k=0;k<13;k++) {
                    double size=5-2*Math.Cos(k*.65);
                    UI.Panel(top,79+16*k,37+7*Math.Sin(k*.52),size,size,size/2,k<7?cyan:violet);
                }
                UI.Text(top,"Без кабеля и установки на телефон",0,71,360,15,UI.White,true,TextAlignment.Center);
                Chips(126,"Для кого",new[]{"Себе","Гостю","Для группы"},(int)purpose,delegate(int i) {purpose=(PhonePurpose)i;PhoneShow(PhoneStep.Start);});
                string caption=purpose==PhonePurpose.Personal?"Файлы и текст в обе стороны. Пульт и слайды можно разрешить после сверки кода.":
                    purpose==PhonePurpose.Guest?"Один гость, один файл на ПК. Сверь код перед приёмом. Пульт и файлы ПК недоступны.":
                    "До 20 фото за 10 минут. Любой с QR может добавить снимок. Видит подборку только хозяин ПК.";
                Paragraph(body,5,182,350,62,caption,14.2);
                Entry(251,"device","Общая сеть","Домашний Wi-Fi или Tailscale",FindNetwork);
                Entry(324,"cloud","Через интернет","Свой сервер с HTTPS",delegate {PhoneShow(PhoneStep.Relay);},violet);
                if(String.IsNullOrEmpty(phoneHint)) Paragraph(body,5,414,350,83,
                    "Соединение откроется, когда создашь QR. Выход из раздела закроет сеанс. Новому телефону понадобится новый код.",14);
            }
            void NetworkPage() {
                if(loading) {
                    UI.Text(body,"Ищу подходящее подключение…",0,147,360,17,UI.White,true,TextAlignment.Center);
                    Btn(body,60,236,240,"Отмена",delegate{PhoneBack();});return;
                }
                bool available=interfaces.Length!=0,tail=available && interfaces[interfaceIndex].Tailnet;
                UI.Put(body,UI.Icon("device",42,available?cyan:amber),159,22);
                UI.Text(body,available?(tail?"Tailscale":"Домашняя сеть"):"Нет частной сети",0,84,360,23,UI.White,true,TextAlignment.Center);
                if(available) {
                    var net=interfaces[interfaceIndex];
                    var pick=Btn(body,0,133,360,net.Address+(interfaces.Length>1?"     ·     Сменить сеть":""),delegate{
                        interfaceIndex=(interfaceIndex+1)%interfaces.Length;PhoneShow(PhoneStep.Network);
                    },false,cyan,45);
                    pick.IsEnabled=interfaces.Length>1;
                }
                Paragraph(body,8,194,344,152,!available?
                    "Атлейра не открывает порт в общедоступной сети. Выбери доверенную частную сеть Windows. Для разных сетей подойдут Tailscale или свой сервер.":
                    tail?"Открой Tailscale на обеих сторонах. Устройства могут быть в разных сетях. Разрешай подключение только в своей сети Tailscale.":
                    "Подключи телефон к тому же роутеру. Данные шифруются, но страница загружается по HTTP. Используй только доверенную сеть. Разреши доступ в брандмауэре только для частных сетей.",15);
                Btn(body,0,356,360,available?"Создать QR-код":"Проверить снова",delegate {if(available) StartDirect();else FindNetwork();},true,null,47);
                Btn(body,0,411,360,"Через интернет",delegate {PhoneShow(PhoneStep.Relay);},false,null,41);
            }
            void RelayPage() {
                Heading("Интернет",null);
                Paragraph(body,3,0,351,90,"Подойдёт мобильная сеть. Нужен сервер Атлейры, которому ты доверяешь. Он раздаёт страницу телефона и передаёт зашифрованные пакеты.",14.5);
                UI.Text(body,"Адрес сервера с https://",4,103,350,14,UI.White,true);
                var site=InputField(0,130,360,46,"Адрес сервера",45,relayAddress);
                UI.Text(body,"Ключ владельца сервера",4,190,350,14,UI.White,true);
                var frame=UI.Panel(body,0,216,360,46,14,card);
                var invite=new PasswordBox {MaxLength=96,Background=UI.Clear,Foreground=UI.White,BorderThickness=new Thickness(0),
                    Padding=new Thickness(12,10,12,8),VerticalContentAlignment=VerticalAlignment.Center,FontSize=15};
                frame.Child=invite;UI.Name(invite,"Ключ сервера");
                Paragraph(body,4,280,350,68,"Сервер увидит IP и объём трафика. Ключ не сохраняется на ПК. Если своего сервера нет, выбери общую сеть.",14);
                Btn(body,0,354,360,loading?"Подключаюсь…":"Создать QR-код",delegate {
                    relayAddress=site.Text.Trim().TrimEnd('/').ToLowerInvariant();
                    string code=invite.Password;invite.Clear();StartRelay(code);
                },true,null,46).IsEnabled=!loading;
                Btn(body,0,410,360,loading?"Отмена":"К выбору сети",delegate {PhoneBack();},false,null,42);
            }
            void StatusBar(PhoneView v,string message) {
                UI.Panel(body,0,0,360,45,15,card);
                UI.Panel(body,15,18,9,9,5,v.Stage==PhoneStage.Connected?green:cyan);
                UI.Text(body,message,35,11,232,15,UI.White,true);
                linkTime=UI.Text(body,Counter.Format(v.Seconds,true),256,11,88,15,cyan,true,TextAlignment.Right);
            }
            void QrPage(PhoneView v) {
                bool group=purpose==PhonePurpose.Group;
                StatusBar(v,group?"Подборка  ·  "+papers.Length+" из 20":"Наведи камеру телефона");
                string link=session.Link;
                if(codeImage==null && link!=null) codeImage=PhoneCode.Render(link);
                if(codeImage==null) return;
                UI.Panel(body,41,60,278,278,19,Brushes.White);
                var image=UI.Picture(body,codeImage,52.6,71.6,254.8,0);
                RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
                UI.Name(image,"Одноразовый QR для связи с телефоном");
                Paragraph(body,7,353,345,58,group?"Можно показать этот код группе. Только приём фото. Одинаковые снимки пропущу.":
                    "Покажи QR только своему гостю или устройству. Затем сверь цифры на обоих экранах.",14.2);
                if(group) {
                    Btn(body,0,416,113,"Отмена",EndPhone,false,null,43);
                    Btn(body,122,416,238,"Завершить сбор",FinishCollection,true,null,43).IsEnabled=papers.Length>0;
                } else Btn(body,0,416,360,"Закрыть QR",EndPhone,false,null,43);
                if(String.IsNullOrEmpty(phoneHint)) Paragraph(body,5,476,350,45,route is PhoneRelay?
                    "Сервер передаёт данные до конца сеанса.":"Если страница не открылась, проверь общую сеть и разрешение Windows.",13.2);
            }
            void ComparePage(PhoneView v) {
                codeImage=null;
                StatusBar(v,"Запрос с телефона");
                UI.Text(body,"Цифры совпадают?",0,83,360,23,UI.White,true,TextAlignment.Center);
                UI.Panel(body,20,140,320,86,23,UI.Tone("#172838","#DAECFA"));
                UI.Text(body,v.Pin.Substring(0,3)+"  "+v.Pin.Substring(3),20,153,320,40,cyan,true,TextAlignment.Center);
                Paragraph(body,8,249,344,123,purpose==PhonePurpose.Personal?
                    "Разрешишь обмен выбранными файлами и текстом. Пульт и показ слайдов по умолчанию выключены. Если цифры отличаются, откажи.":
                    "Гость сможет передать один файл. Читать данные с компьютера и управлять им нельзя. Если код другой, откажи.",15.5);
                Btn(body,0,398,133,"Отказать",EndPhone,false,null,48);
                Btn(body,142,398,218,"Код совпадает",delegate {
                    if(session!=null && session.Approve(PhoneAccess.Files)) PhoneShow(PhoneStep.Link);
                    else EndPhone();
                },true,null,48);
            }
            void LinkedPage(PhoneView v) {
                bool small=phoneStep==PhoneStep.Small;
                StatusBar(v,session.Detached?"Телефон отключён":purpose==PhonePurpose.Guest?"Гостевой сеанс":"Телефон подключён");
                if(small) {
                    Btn(body,0,61,173,"Развернуть",delegate {PhoneShow(PhoneStep.Link);},false,cyan,44);
                    Btn(body,182,61,178,"Отключить",EndPhone,false,amber,44);return;
                }
                var item=v.Incoming;
                bool photo=Paper.CanRead(item);
                UI.Panel(body,0,58,360,139,18,card);
                if(item==null) {
                    UI.Put(body,UI.Icon("drop",26,cyan),167,73);
                    uploadStatus=UI.Text(body,"Жду файл с телефона",5,110,350,16,UI.White,true,TextAlignment.Center);
                    Paragraph(body,16,142,330,46,"Один файл до 32 МБ. Сохрани его на ПК или отклони перед следующим.",13.5).TextAlignment=TextAlignment.Center;
                } else {
                    UI.Text(body,item.Note?"Текст с телефона":item.Name,14,70,249,15,UI.White,true);
                    UI.Text(body,Hardware.Bytes(item.Bytes.Length),245,72,101,13,UI.Grey,false,TextAlignment.Right);
                    if(item.Note) {
                        Paragraph(body,14,97,329,39,item.Text,14);
                        Btn(body,9,146,104,"Отклонить",delegate{TakePhone(item);});
                        Btn(body,119,146,104,"Прочесть",delegate {editingOutbound=false;PhoneShow(PhoneStep.Text);});
                        Btn(body,229,146,122,"Скопировать",delegate{TakePhone(item,true);},true);
                    } else {
                        UI.Text(body,"Сохрани, если знаешь отправителя.",14,103,330,13.4,UI.Grey);
                        Btn(body,9,146,104,"Отклонить",delegate{TakePhone(item);});
                        if(photo) Btn(body,119,146,110,"Текст и PDF",delegate {OpenPaper(new[]{item});},false,cyan);
                        Btn(body,photo?235:119,146,photo?116:232,"Сохранить",delegate {SavePhone(item);},true);
                    }
                }
                if(session.Detached) {
                    Paragraph(body,7,231,344,104,"Телефон отключён. Можно сохранить полученное или отклонить. Для новой передачи создай другой QR.",15);
                } else if(session.Personal) {
                    if(v.Outgoing==null) {
                        UI.Text(body,"На телефон",5,209,337,14,UI.Grey,true);
                        Btn(body,0,236,108,"Файл",ChoosePhoneFile,false,null,43);
                        Btn(body,115,236,103,"Текст",delegate{typedNote="";editingOutbound=true;PhoneShow(PhoneStep.Text);},false,null,43);
                        Btn(body,225,236,135,"Фрагмент",SelectSnip,false,null,43);
                    } else {
                        UI.Panel(body,0,213,360,66,17,card);
                        UI.Text(body,v.Outgoing.Note?"Текст":v.Outgoing.Name,14,219,216,15,UI.White,true);
                        UI.Text(body,"Доступен телефону",14,242,215,13.2,UI.Grey);
                        Btn(body,232,226,117,"Отозвать",delegate{session.Offer(null);PhoneShow(PhoneStep.Link);});
                    }
                    Entry(294,"music","Пульт",v.Access==PhoneAccess.Files?"Выключен":v.Access==PhoneAccess.Player?"Плеер и громкость":"Плеер, громкость и экран",delegate{phoneChoice=(int)v.Access;PhoneShow(PhoneStep.Access);},cyan,58);
                    Entry(359,"pc","Презентация",slideLink==null?"PowerPoint и таймер":"Идёт показ · отключить",delegate {if(slideLink!=null) StopSlides();else PhoneShow(PhoneStep.Slides);},violet,58);
                } else Paragraph(body,7,230,345,96,"После одного файла гостевой сеанс закроется. Гость не получает ни доступ к файлам ПК, ни управление.",15);
                Btn(body,0,427,158,"Уменьшить",delegate {PhoneShow(PhoneStep.Small);},false,null,37);
                Btn(body,166,427,194,"Отключить",EndPhone,false,amber,37);
                if(String.IsNullOrEmpty(phoneHint)) Paragraph(body,5,478,350,42,"Выход из раздела завершит сеанс. Сохрани нужное до отключения.",13.1);
            }
            void TextPage() {
                var item=session.View().Incoming;
                bool reading=item!=null && item.Note && !editingOutbound;
                Heading(reading?"Текст" :"На телефон",null);
                var field=InputField(0,12,360,279,reading?"Полученный текст":"Текст или ссылка",4096,reading?item.Text:typedNote,true,reading);
                if(!reading) field.TextChanged+=delegate {typedNote=field.Text;};
                Paragraph(body,5,309,350,61,reading?"Ссылки остаются текстом. Скопируй содержимое, если доверяешь отправителю.":"До 4096 символов. Телефон получит только этот текст.",14);
                Btn(body,0,388,112,"Назад",delegate{PhoneBack();},false,null,44);
                if(reading) Btn(body,121,388,239,"Копировать",delegate {TakePhone(item,true);},true,null,44);
                else Btn(body,121,388,239,"Передать текст",delegate {
                    if(!PhoneItem.ValidNote(typedNote)) {PhoneHint("Проверь текст и попробуй ещё раз.");return;}
                    OfferToPhone(new PhoneItem(typedNote));
                },true,null,44);
            }
            bool editingOutbound;
            void AccessPage() {
                Heading("Пульт",null);
                string[] names={"Только обмен","Музыка","Музыка и экран"};
                string[] hints={"Без управления компьютером","Треки, пауза, громкость","Плюс гашение экрана без сна ПК"};
                for(int i=0;i<3;i++) {
                    int at=i;
                    Entry(i*77,at==phoneChoice?"check":at==0?"folder":at==1?"music":"pc",names[at],hints[at],delegate {
                        phoneChoice=at;PhoneShow(PhoneStep.Access);
                    },at==phoneChoice?green:UI.Grey,69);
                }
                Paragraph(body,5,236,350,70,"Доступ только до конца сеанса. Произвольные нажатия клавиш и запуск программ недоступны.",14);
                if(phoneChoice==2 && session.View().Access==PhoneAccess.Screen) {
                    Btn(body,0,311,360,session.CanLock?"Запретить блокировку ПК":"Разрешить блокировку ПК",delegate {
                        session.AllowLock(!session.CanLock);PhoneShow(PhoneStep.Link);
                    },false,amber,43);
                }
                Btn(body,0,386,120,"Назад",delegate{PhoneBack();},false,null,45);
                Btn(body,130,386,230,phoneChoice==0?"Отключить пульт":"Разрешить",delegate {
                    session.ChangeAccess((PhoneAccess)phoneChoice);PhoneShow(PhoneStep.Link);
                },true,null,45);
            }
            void SlidesPage() {
                Heading("Слайды",null);
                UI.Panel(body,0,4,360,123,19,card);
                UI.Put(body,UI.Icon("pc",37,cyan),17,21);
                UI.Text(body,"PowerPoint",69,23,264,20,UI.White,true);
                Paragraph(body,16,66,330,58,"Запусти один показ. Разреши передать текущий слайд и листать его с телефона.",14.2);
                UI.Text(body,"Время выступления",4,151,340,15,UI.White,true);
                Chips(180,"Минуты",new[]{"5 мин","10 мин","20 мин","30 мин"},meetingLength,delegate(int i){meetingLength=i;PhoneShow(PhoneStep.Slides);});
                Btn(body,0,240,360,withNotes?"Заметки докладчика · разрешены":"Заметки докладчика · выключены",delegate {
                    withNotes=!withNotes;PhoneShow(PhoneStep.Slides);
                },false,withNotes?cyan:UI.Grey,43);
                Paragraph(body,5,307,350,70,"За минуту до конца таймер сменит цвет. Если браузер поддерживает вибрацию, телефон подаст сигнал.",14);
                Btn(body,0,400,112,"Отмена",delegate{PhoneBack();},false,null,44);
                Btn(body,120,400,240,"Показать на телефоне",StartSlides,true,null,44);
            }
        }
    }
}
