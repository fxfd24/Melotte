using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading;

namespace Orbit {
    partial class Island {
        const double AssistantTall=480;
        Canvas assistant,commandPage,reviewPage;
        TextBlock agentHint,reviewTitle,preview,agentShortcut;
        Button microphone,interpret,analyze,applyPlan,modeButton,skillButton,sample;
        TextBox phraseBox,contactBox,draftBox;
        CheckBox remember;
        Border addressPanel,draftPanel;
        bool voiceKey;
        IntPtr previousApp,commandTarget;
        VoiceInput speech;
        CancellationTokenSource downloading,ai;
        ModelStore modelStore;
        LocalBrain brain;
        ModelStore Models {get{return modelStore??(modelStore=new ModelStore(Hardware.Detect()));}}
        LocalBrain Brain {get{return brain??(brain=new LocalBrain(Models));}}
        string original,planned,description;
        ChatDraft draft;
        Action localAction;

        TextBox Edit(Canvas owner,double y,int h,int limit,string hintText,out Border box) {
            box=UI.Panel(owner,0,y,360,h,15,UI.Well);
            box.BorderBrush=UI.Soft;box.BorderThickness=new Thickness(1);
            var field=new TextBox {FontSize=15,FontWeight=FontWeights.Normal,Foreground=UI.White,CaretBrush=Accent,
                BorderThickness=new Thickness(0),Background=UI.Clear,Padding=new Thickness(2),
                MaxLength=limit,TextWrapping=h>50?TextWrapping.Wrap:TextWrapping.NoWrap,
                VerticalScrollBarVisibility=h>50?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden,
                VerticalContentAlignment=VerticalAlignment.Center,AcceptsReturn=false,Margin=new Thickness(10,4,10,4)};
            var outline=box;
            field.GotKeyboardFocus+=delegate{outline.BorderBrush=Accent;};
            field.LostKeyboardFocus+=delegate{outline.BorderBrush=UI.Soft;};
            UI.Name(field,hintText);
            box.Child=field;
            return field;
        }
        void MakeAssistant() {
            if (speech==null) {
                speech=new VoiceInput(VoicePack.DllFolder,VoicePack.ModelFolder);
                speech.Status+=delegate(string s){AssistantStatus(s);};
                speech.Error+=delegate(string s){AssistantStatus(s);};
                speech.Result+=delegate(string s){
                    if (page!=Page.Agent || !expanded) return;
                    phraseBox.Text=s;
                    AssistantStatus("Проверь распознанную фразу.");
                    Plan(s,false);
                };
            }
            assistant=UI.Box(dashboard,17,54,360,414);
            UI.Symbol(assistant,0,0,32,"back","Назад",delegate {
                if (reviewPage.Visibility==Visibility.Visible) EditCommand();
                else Switch(lastPage);
            });
            UI.Text(assistant,"Ассистент",39,0,142,21,UI.White,true);
            agentShortcut=UI.Text(assistant,voiceKey?"Ctrl + Alt + Пробел":"Сочетание занято",185,7,168,13,UI.Grey,false,TextAlignment.Right);
            modeButton=UI.Button(assistant,0,43,229,37,"Orbit Mini","Режим работы и каталог моделей",delegate{OpenCenter(Section.Models);},UI.Well);
            modeButton.Foreground=Accent;
            skillButton=UI.Button(assistant,236,43,124,37,"Навыки","Открыть навыки",delegate{OpenCenter(Section.Skills);},UI.Well);
            commandPage=UI.Box(assistant,0,93,360,307);
            Border input;
            phraseBox=Edit(commandPage,0,86,900,"Введи команду",out input);
            placeholder=UI.Text(commandPage,"",14,31,325,15,UI.Dim);
            phraseBox.TextChanged+=delegate{UI.Show(placeholder,phraseBox.Text.Length==0);};
            phraseBox.PreviewKeyDown+=delegate(object s,KeyEventArgs e) {
                if (e.Key==Key.Return) {e.Handled=true;Plan(phraseBox.Text,false);}
            };
            microphone=UI.Button(commandPage,0,98,220,43,"Голос","Распознавание речи на компьютере",Talk,UI.Soft);
            interpret=UI.Button(commandPage,228,98,132,43,"Модели","Выбрать локальную модель",delegate{
                if (ai!=null || Model.Neural(prefs.Brain)) Interpret(); else OpenCenter(Section.Models);
            },UI.Well);
            agentHint=UI.Text(commandPage,"",5,152,352,13,UI.Grey);
            agentHint.TextWrapping=TextWrapping.Wrap;
            agentHint.Height=52;
            UI.Button(commandPage,0,211,172,33,"Таймер на 10 минут","Пример команды",delegate{Example("Таймер на 10 минут");},UI.Well);
            sample=UI.Button(commandPage,180,211,180,33,"","Пример команды",delegate{
                Example(Model.PC(prefs.Brain)?"Напиши Роману: привет как дела":"Покажи загрузку процессора");
            },UI.Well);
            analyze=UI.Button(commandPage,0,257,360,45,"Проверить команду","Предпросмотр команды",delegate{Plan(phraseBox.Text,false);},Accent);
            analyze.Foreground=UI.Dark;analyze.FontSize=15;
            reviewPage=UI.Box(assistant,0,93,360,307);
            reviewTitle=UI.Text(reviewPage,"",4,0,352,15,UI.White,true);
            contactBox=Edit(reviewPage,29,44,40,"Публичное имя @username или номер с +",out addressPanel);
            addressText=UI.Text(reviewPage,"@username или +номер телефона",14,40,325,15,UI.Grey);
            remember=UI.Put(reviewPage,new CheckBox { Content="Запомнить контакт на этом ПК",Foreground=UI.Grey,
                FontSize=13,VerticalContentAlignment=VerticalAlignment.Center },5,83);
            contactBox.TextChanged+=delegate {
                UI.Show(addressText,draft!=null && contactBox.Text.Length==0);
                if (draft!=null) applyPlan.IsEnabled=ValidDraft();
            };
            draftBox=Edit(reviewPage,112,92,1200,"Текст черновика",out draftPanel);
            draftBox.TextChanged+=delegate{if (draft!=null) applyPlan.IsEnabled=ValidDraft();};
            preview=UI.Text(reviewPage,"",5,216,352,13,UI.Grey);
            preview.TextWrapping=TextWrapping.Wrap; preview.Height=40;
            UI.Button(reviewPage,0,257,98,45,"Изменить","Вернуться к фразе",EditCommand,UI.Soft);
            applyPlan=UI.Button(reviewPage,106,257,254,45,"Выполнить","Подтвердить действие",RunPlan,Accent);
            applyPlan.Foreground=UI.Dark;applyPlan.FontSize=15;
            UI.Show(reviewPage,false);
            AssistantStatus(null);
        }
        TextBlock placeholder,addressText;
        bool ValidDraft() {return ChatDraft.Valid(contactBox.Text) && !String.IsNullOrWhiteSpace(draftBox.Text);}
        void Example(string phrase) {
            if (speech.Busy || ai!=null) return;
            phraseBox.Text=phrase;phraseBox.Focus();phraseBox.SelectAll();
        }
        void AssistantStatus(string text) {
            bool pc=Model.PC(prefs.Brain),neural=Model.Neural(prefs.Brain);
            modeButton.Content=(pc?"ПК  ·  ":"Островок  ·  ")+Model.Display(prefs.Brain);
            modeButton.IsEnabled=skillButton.IsEnabled=ai==null && !speech.Busy;
            skillButton.Content=Book.Items.Count==0?"Навыки":"Навыки  ·  "+Book.Items.Count;
            sample.Content=pc?"Черновик Telegram":"Загрузка ПК";
            placeholder.Text=pc?"Например, «открой блокнот»":"Например, «засеки 12 минут»";
            bool installed=VoicePack.Ready;
            microphone.Content=downloading!=null?"Отменить загрузку":speech.Recording?"●  Завершить запись":speech.Busy?"Отменить":
                installed?"Говорить":"Скачать голос · 61 МБ";
            microphone.Foreground=speech.Recording?Artwork.Ink("#FFAA98"):Accent;
            interpret.Content=ai!=null?"Отмена":neural?"Через ИИ":"Модели";
            UI.Name(interpret,ai!=null?"Отменить запрос":neural?"Спросить "+Model.Display(prefs.Brain):"Выбрать локальную модель");
            interpret.IsEnabled=!speech.Busy;
            microphone.IsEnabled=ai==null;
            analyze.IsEnabled=phraseBox.IsEnabled=!speech.Busy && ai==null;
            agentHint.Text=text??(!pc?"Таймер, плеер, звук и разделы Orbit работают сразу. Для программ и Telegram открой «Модели».":
                neural?"Простые команды распознаю сразу. Сложные фразы разберу на этом ПК. Выполню после проверки.":
                "Назови приложение или попроси написать в Telegram. Перед действием покажу, что сделаю.");
        }
        void OpenAssistant(bool listen) {
            if (expanded && page==Page.Agent && speech.Busy) {Talk();return;}
            if (!IsVisible) {hidden=fullScreen=false;hideItem.Text="Скрыть островок";Show();}
            var active=GetForegroundWindow();
            if (active!=hwnd && active!=IntPtr.Zero) previousApp=active;
            commandTarget=previousApp;
            Activate();
            OpenPanel(Page.Agent);EditCommand();
            if (listen && VoicePack.Ready && downloading==null) Talk();
            else Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate {if (page==Page.Agent) phraseBox.Focus();}));
        }
        void CancelAssistant() {
            speech.Cancel();
            if (ai!=null) ai.Cancel();
            draft=null;planned=original=description=null;
            phraseBox.Clear();draftBox.Clear();contactBox.Clear();
            reviewTitle.Text=preview.Text="";localAction=null;
            reviewBrain=null;
            UI.Show(reviewPage,false);UI.Show(commandPage,true);
        }
        void EditCommand() {
            draft=null;localAction=null;
            reviewBrain=null;
            UI.Show(reviewPage,false);UI.Show(commandPage,true);
            AssistantStatus(null);
            phraseBox.Focus();phraseBox.CaretIndex=phraseBox.Text.Length;
        }
        async void Talk() {
            if (ai!=null || page!=Page.Agent) return;
            if (speech.Busy) {
                if (speech.Recording) speech.Stop();
                else {speech.Cancel();AssistantStatus("Запись отменена.");}
                return;
            }
            if (downloading!=null) {downloading.Cancel();return;}
            if (!VoicePack.Ready) {
                using (var download=new CancellationTokenSource()) {
                    downloading=download;
                    AssistantStatus("Скачиваю Vosk и русскую модель…");
                    string status;
                    try {
                        await VoicePack.InstallAsync(new Progress<string>(s=>{if(downloading!=null) AssistantStatus(s);}),downloading.Token);
                        status="Готово. Нажми «Говорить» и произнеси команду.";
                    } catch (OperationCanceledException) {status="Загрузка отменена.";}
                    catch (Exception) {status="Не удалось загрузить Vosk. Проверь интернет и свободное место.";}
                    downloading=null;
                    AssistantStatus(status);
                }
                return;
            }
            speech.Start();
        }
        string reviewBrain;
        async void Interpret() {
            if (ai!=null) {ai.Cancel();return;}
            if (speech.Busy || !Model.Neural(prefs.Brain)) return;
            string value=phraseBox.Text.Trim();
            if (value.Length==0) {AssistantStatus("Введи фразу для локальной модели.");return;}
            if(ChatDraft.Parse(value)!=null) {Plan(value,false);return;}
            var cts=ai=new CancellationTokenSource();
            AssistantStatus("Разбираю команду на этом ПК…");
            string result=null,error=null;
            string chosen=prefs.Brain;
            var progress=new Progress<string>(message=>{if(ai==cts && expanded && page==Page.Agent) AssistantStatus(message);});
            try {result=await Brain.Interpret(chosen,value,progress,cts.Token);}
            catch (System.IO.InvalidDataException ex) {error=ex.Message;}
            catch (Exception) {}
            bool cancelled=cts.IsCancellationRequested;
            ai=null;cts.Dispose();
            if (page!=Page.Agent || !expanded) return;
            if (cancelled || prefs.Brain!=chosen || phraseBox.Text.Trim()!=value) AssistantStatus("Отменено.");
            else if (result==null) AssistantStatus(error??"Модель недоступна. Проверь файлы и свободную память в разделе «Модели».");
            else if (result.Length==0) AssistantStatus("Не удалось выбрать команду. Уточни фразу.");
            else {AssistantStatus(null);Plan(result,true);}
        }
        void Plan(string command,bool model) {
            if (speech.Busy || ai!=null || page!=Page.Agent) return;
            planned=command.Trim();original=phraseBox.Text;
            if (planned.Length==0) {AssistantStatus("Сначала напиши или произнеси команду.");return;}
            if (planned.Length>900) {AssistantStatus("Сократи фразу до 900 символов.");return;}
            bool pc=Model.PC(prefs.Brain);
            reviewBrain=prefs.Brain;
            draft=pc && !model?ChatDraft.Parse(planned):null;
            bool chat=draft!=null;
            localAction=null;description=null;
            if (!chat) {
                var skill=model?null:Book.Lookup(planned);
                if (skill!=null) {
                    if(skill.PC && !pc) {AssistantStatus("Этот навык открывает приложение. Выбери режим ПК в разделе «Модели».");return;}
                    if(!PrepareSkill(skill)) {AssistantStatus("Шаг навыка недоступен. Открой «Навыки» и проверь его.");return;}
                } else {
                    string intent=Mini.Intent(planned);
                    bool desktopFirst=pc && System.Text.RegularExpressions.Regex.IsMatch(Mini.Clean(planned),
                        @"^(?:открой|запусти|переключись|найди|напечатай|поищи|введи|покажи окно|загугли|вставь)\b");
                    if(desktopFirst && (intent==null || intent=="other" || intent=="player" || intent=="stats" || intent=="time"))
                        description=DesktopActions.Describe(planned,commandTarget);
                    if(description==null && intent!=null) PrepareIsland(intent);
                    if(description==null && pc && !desktopFirst) description=DesktopActions.Describe(planned,commandTarget);
                }
                if (String.IsNullOrWhiteSpace(description)) {
                    if(!model && Model.Neural(prefs.Brain)) {Interpret();return;}
                    AssistantStatus(pc?"Не понял команду. Попробуй «открой блокнот» или «напиши Роману привет».":
                        "Сейчас управляю островком. Попробуй «таймер на 10 минут». Для приложений выбери режим ПК в «Моделях».");
                    return;
                }
            }
            UI.Show(commandPage,false);UI.Show(reviewPage,true);
            UI.Show(addressPanel,chat);UI.Show(remember,chat && !ChatDraft.Valid(draft.Name));
            UI.Show(addressText,false);
            Canvas.SetTop(draftPanel,chat?112:38);draftPanel.Height=chat?92:164;
            draftBox.IsReadOnly=!chat;
            reviewTitle.Text=chat?"Telegram   ·   "+(draft.Instrumental?"Чат с ":"Кому  ")+draft.Name:model?Model.Display(prefs.Brain)+"   ·   План":"Подтверди действие";
            applyPlan.Content=chat?"Открыть черновик":"Выполнить";
            if (chat) {
                string address=checking?"":draft.Contact();
                contactBox.Text=address;
                UI.Show(addressText,address.Length==0);
                remember.IsChecked=address.Length!=0 && !ChatDraft.Valid(draft.Name);
                draftBox.Text=draft.Message;
                preview.Text="Проверь получателя. Отправить сообщение можно только в Telegram.";
                applyPlan.IsEnabled=ValidDraft();
                if (address.Length==0) contactBox.Focus();
            } else {
                draftBox.Text=description+"\n\n"+(model?"Запрос   ·   "+original:planned);
                preview.Text="Проверь команду перед выполнением.";
                applyPlan.IsEnabled=true;
            }
        }
        void RunPlan() {
            if (!expanded || page!=Page.Agent || original!=phraseBox.Text || checking || reviewBrain!=prefs.Brain) return;
            var chat=draft;var action=localAction;
            try {
                if (chat!=null) {
                    if(!Model.PC(prefs.Brain)) return;
                    if (!ValidDraft()) return;
                    string address=contactBox.Text.Trim();
                    string link=ChatDraft.Link(address,draftBox.Text);
                    bool save=remember.IsChecked==true;
                    Process.Start(new ProcessStartInfo(link){UseShellExecute=true});
                    if (!chat.Remember(save?address:"")) Balloon("Контакт","Не удалось сохранить изменение.");
                    ClosePanel();return;
                }
                if (action!=null) {
                    action();if (page==Page.Agent) ClosePanel();
                    return;
                }
                if(!Model.PC(prefs.Brain)) return;
                var cmd=planned;var target=commandTarget;
                ClosePanel();
                string status=DesktopActions.Execute(cmd,target);
                if (!String.IsNullOrEmpty(status)) Banner("check","Ассистент",status,3.8);
                if (status=="Запускаю приложение.") Learn(Skill.OpenedApp(cmd));
            } catch (Exception) {
                if (page==Page.Agent) preview.Text=chat!=null?"Не удалось открыть Telegram. Проверь установку приложения.":"Действие недоступно.";
                else Balloon("Ассистент","Действие недоступно.");
            }
        }
    }
}
