using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading;

namespace Orbit {
    partial class Island {
        const double AssistantTall=604;
        Canvas assistant,commandPage,reviewPage;
        TextBlock reviewStatus,agentHint,reviewTitle,preview,placeholder;
        Button microphone,applyPlan,modeButton,returnButton;
        TextBox phraseBox,draftBox,clarification;
        Border draftPanel,clarifyPanel;
        bool voiceKey;
        IntPtr previousApp,commandTarget;
        VoiceInput speech;
        CancellationTokenSource downloading,ai;
        ModelStore modelStore;
        LocalBrain brain;
        ModelStore Models {get{return modelStore??(modelStore=new ModelStore(Hardware.Detect()));}}
        LocalBrain Brain {get{return brain??(brain=new LocalBrain(Models));}}
        string original,planned,description,reviewBrain;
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
        void VoicePhrase(string text) {
            if(!IsChat || historyOpen || speech.Busy || String.IsNullOrWhiteSpace(text)) return;
            EndTour();
            bool append=phraseBox.Text.Length>0;
            string addition=(append?" ":"")+text;
            if(phraseBox.Text.Length+addition.Length>phraseBox.MaxLength) {
                AssistantStatus("Фраза не помещается. Сократи текст и повтори диктовку.");
                return;
            }
            phraseBox.AppendText(addition);phraseBox.CaretIndex=phraseBox.Text.Length;
            if(!append) {SendChat();return;}
            AssistantStatus("Добавил фразу к черновику. Проверь текст перед отправкой.");
            phraseBox.Focus();
        }
        void MakeAssistant() {
            if (speech==null) {
                speech=new VoiceInput(VoicePack.DllFolder,VoicePack.ModelFolder);
                speech.Status+=delegate(string s){AssistantStatus(s);};
                speech.Error+=delegate(string s){AssistantStatus(s);};
                speech.Result+=VoicePhrase;
            }
            assistant=UI.Box(dashboard,17,0,360,AssistantTall);
            commandPage=UI.Box(assistant,0,0,360,AssistantTall);
            BuildChat();
            reviewPage=UI.Box(assistant,0,0,360,AssistantTall);
            var reviewHead=UI.Box(reviewPage,0,9,360,46);
            reviewHead.Background=UI.Clear;DragHandle(reviewHead,false);
            reviewBadge=UI.Put(reviewHead,new Orbi(true),-9,2);
            reviewBadge.RenderTransform=new ScaleTransform(.94,.94);
            reviewBadge.Set(Model.Neural(BrainKey),Orbi.Mood.Review,false);
            UI.Text(reviewHead,"Айлби",49,-1,154,19.5,UI.White,true);
            reviewStatus=UI.Text(reviewHead,"",50,24,209,12.5,Accent,true);
            UI.Symbol(reviewHead,276,4,38,"back","Вернуться к задаче",EditCommand,UI.Grey);
            UI.Symbol(reviewHead,322,4,38,"close","Остановить и свернуть",ClosePanel,UI.Grey);
            reviewSky=Sky(reviewPage,58);
            reviewTitle=UI.Text(reviewPage,"",4,185,352,18,UI.White,true);
            reviewTitle.TextWrapping=TextWrapping.Wrap;reviewTitle.Height=55;
            draftBox=Edit(reviewPage,243,182,20000,"Предпросмотр действия",out draftPanel);
            draftBox.IsReadOnly=true;
            draftBox.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            draftBox.VerticalContentAlignment=VerticalAlignment.Top;
            draftBox.Margin=new Thickness(10,8,10,6);
            preview=UI.Text(reviewPage,"",5,439,350,14,UI.Grey);
            preview.TextWrapping=TextWrapping.Wrap;preview.Height=85;
            clarification=Edit(reviewPage,443,55,200,"Ответь на вопрос Айлби",out clarifyPanel);
            UI.Show(clarifyPanel,false);
            returnButton=UI.Button(reviewPage,0,531,111,48,"Изменить","Вернуться к фразе",EditCommand,UI.Soft);
            applyPlan=UI.Button(reviewPage,118,531,242,48,"Выполнить","Подтвердить действие",RunPlan,Accent);
            applyPlan.Foreground=UI.Dark;applyPlan.FontSize=15;
            MakeReviewKeys();
            UI.Show(reviewPage,false);
            AssistantStatus(null);
        }
        Orbi.Mood expression;
        void AnimateAgent() {
            if(headerPlanet==null || reviewBadge==null) return;
            bool on=FaceMotion && expanded && page==Page.Agent && !Observing && IsVisible;
            var state=speech.Recording?Orbi.Mood.Listening:chatGeneration!=null?ReplyExpression:
                touring || actionMode?Orbi.Mood.Looking:expression;
            bool full=Model.Neural(BrainKey);
            headerPlanet.Set(full,state,on);
            reviewBadge.Set(full,expression,on);
            SetProgressFace();
        }
        void AssistantStatus(string text) {
            if(phraseBox==null) return;
            ChatStatus(text);AnimateAgent();
        }
        void OpenAssistant(bool listen) {
            if(flight!=null) {EditCommand();return;}
            if(expanded && page==Page.Agent && speech.Busy) {Talk();return;}
            if(chatGeneration!=null && listen) {StopReply();listen=false;}
            if(!IsVisible) {hidden=fullScreen=false;if(hideItem!=null) hideItem.Text="Скрыть островок";Show();}
            var active=GetForegroundWindow();
            if(active!=hwnd && active!=IntPtr.Zero) previousApp=active;
            commandTarget=previousApp;
            Activate();OpenPanel(Page.Agent);EditCommand();
            ChatPaint();
            if(listen && !VoicePack.Ready) AssistantStatus("Голос пока не установлен. Нажми микрофон для настройки.");
            if(listen && VoicePack.Ready && downloading==null) Talk();
            else Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate {if(page==Page.Agent) phraseBox.Focus();}));
        }
        void CancelAssistant() {
            CloseChatMenu(false);EndTour();ShowHistory(false);actionMode=false;
            speech.Cancel();
            StopFlight();
            planned=original=description=reviewBrain=null;
            ChatBook.Current.Draft=phraseBox.Text;
            draftBox.Clear();clarification.Clear();
            reviewTitle.Text=preview.Text="";localAction=null;
            UI.Show(reviewPage,false);UI.Show(commandPage,true);
            expression=Orbi.Mood.Ready;
            headerPlanet.Set(Model.Neural(BrainKey),expression,false);
            reviewBadge.Set(Model.Neural(BrainKey),expression,false);
        }
        void EditCommand() {
            bool stopped=flight!=null;
            StopFlight();
            localAction=null;reviewBrain=null;
            expression=Orbi.Mood.Ready;
            draftBox.Clear();clarification.Clear();
            UI.Show(reviewPage,false);UI.Show(commandPage,true);
            if(expanded && page==Page.Agent) Retarget();
            AssistantStatus(stopped?"Остановил задачу. Выполненные действия остаются в приложении.":null);
            phraseBox.Focus();phraseBox.CaretIndex=phraseBox.Text.Length;
        }
        async void Talk() {
            if (chatGeneration!=null || ai!=null || page!=Page.Agent) return;
            EndTour();
            if (speech.Busy) {
                if (speech.Recording) speech.Stop();
                else {speech.Cancel();AssistantStatus("Запись отменена.");}
                return;
            }
            if (downloading!=null) {downloading.Cancel();return;}
            if (!VoicePack.Ready) {
                if(!AskUser("Для речи нужны Vosk и русская модель. Скачаю 61 МБ с GitHub и сайта Vosk. Голос останется на ПК. После установки нажми микрофон, чтобы начать запись.","Скачать голос?")) return;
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
        void Review(string title,string body,string hint,string button,Orbi.Mood state,bool ask=false,bool resultCard=false) {
            CloseChatMenu(false);EndTour();UI.Show(commandPage,false);UI.Show(reviewPage,true);
            UI.Show(clarifyPanel,ask);UI.Show(preview,!ask);
            reviewTitle.Text=title;draftBox.Text=body;draftBox.ScrollToHome();
            preview.Text=hint;
            returnButton.Content=flight!=null?"Стоп":"Изменить";
            UI.Name(returnButton,flight!=null?"Остановить задачу":"Изменить команду");
            SetReviewLayout(button,ask,flight!=null || resultCard);
            applyPlan.IsEnabled=button.Length>0;
            UI.Name(applyPlan,button.Length>0?button:"Обработка");
            applyPlan.ToolTip=null;
            reviewStatus.Text=state==Orbi.Mood.Done?"Готово":state==Orbi.Mood.Review?(ask?"Жду ответа":"Жду подтверждения"):"Остановлено";
            expression=state;AnimateAgent();
            if(expanded && page==Page.Agent) Retarget();
            FocusReview(ask);
        }
        void Plan(string command,bool model) {
            if(speech.Busy || ai!=null || page!=Page.Agent) return;
            planned=command.Trim();original=phraseBox.Text;
            if(planned.Length==0) {AssistantStatus("Сначала напиши или произнеси команду.");return;}
            if(planned.Length>900) {AssistantStatus("Сократи фразу до 900 символов.");return;}
            bool pc=Model.PC(BrainKey);
            reviewBrain=BrainKey;
            localAction=null;description=null;
            var request=new TaskText(planned);
            if(model && request.Refusal) {
                AssistantStatus("Оставил всё как есть. Задача не запущена.");return;
            }
            if(request.UnclearSymbol) {
                AssistantStatus("Не начинаю задачу. Укажи одного адресата и точный текст сообщения.");return;
            }
            bool message=model && request.Addressed;
            if(message && !Model.Neural(BrainKey)) {OfferActions(planned);return;}
            var skill=model?null:Book.Lookup(planned);
            if(skill!=null) {
                if(skill.PC && !pc) {AssistantStatus("Для этого навыка нужен доступ к приложениям.");return;}
                if(!PrepareSkill(skill)) {AssistantStatus("Проверь шаги в разделе «Навыки».");return;}
            } else {
                // A task in a specific window must not turn into a global media key
                // or an island settings shortcut because Mini recognized one noun.
                string intent=message || model && Model.Neural(BrainKey) || PlaybackGoal.WindowRequest(planned)?null:Mini.Intent(planned);
                if(intent!=null) PrepareIsland(intent);
                if(description==null && model && Model.Neural(BrainKey)) {
                    if(!checking) StartFlight(planned);
                    return;
                }
                if(description==null && pc) description=DesktopActions.Describe(planned,commandTarget);
            }
            if(String.IsNullOrWhiteSpace(description)) {
                OfferActions(planned);
                return;
            }
            Review("Подтверди действие",description+"\n\n"+planned,"Проверь команду перед выполнением.","Выполнить",Orbi.Mood.Review);
        }
        void RunPlan() {
            if(!expanded || page!=Page.Agent || original!=phraseBox.Text || checking || reviewBrain!=BrainKey ||
                !applyPlan.IsEnabled || Observing || reviewPage.Visibility!=Visibility.Visible) return;
            if(flight!=null) {ApproveStep();return;}
            var action=localAction;
            try {
                if(action!=null) {
                    phraseBox.Clear();ChatBook.Current.Draft="";
                    action();if(page==Page.Agent && action!=new Action(EditCommand)) ClosePanel();
                    return;
                }
                if(!Model.PC(BrainKey)) return;
                var cmd=planned;var target=commandTarget;
                phraseBox.Clear();ChatBook.Current.Draft="";
                ClosePanel();
                string status=DesktopActions.Execute(cmd,target);
                if(!String.IsNullOrEmpty(status)) Banner("check","Ассистент",status,3.8);
                if(status=="Запускаю приложение.") Learn(Skill.OpenedApp(cmd));
            } catch(Exception) {
                if(page==Page.Agent) preview.Text="Действие недоступно.";
                else Balloon("Ассистент","Действие недоступно.");
            }
        }
    }
}
