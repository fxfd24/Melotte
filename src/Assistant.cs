using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading;

namespace Orbit {
    partial class Island {
        const double AssistantTall=488;
        Canvas assistant,commandPage,reviewPage;
        TextBlock agentHint,reviewTitle,preview,agentShortcut,placeholder;
        Button microphone,interpret,analyze,applyPlan,modeButton,skillButton,sample,returnButton;
        TextBox phraseBox,draftBox,clarification;
        Border draftPanel,clarifyPanel;
        Orbi planet;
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
            assistant=UI.Box(dashboard,17,54,360,420);
            UI.Symbol(assistant,0,0,32,"back","Назад",delegate {
                if(reviewPage.Visibility==Visibility.Visible) EditCommand();else Switch(lastPage);
            });
            UI.Text(assistant,"Орби",36,0,95,21,UI.White,true);
            agentShortcut=UI.Text(assistant,voiceKey?"Ctrl + Alt + Пробел":"Сочетание занято",104,8,152,12.5,UI.Grey,true,TextAlignment.Center);
            skillButton=UI.Button(assistant,265,0,95,32,"Навыки","Открыть навыки",delegate{OpenCenter(Section.Skills);},UI.Well);
            planet=UI.Put(assistant,new Orbi(),0,30);
            var planetButton=UI.Button(assistant,105,39,150,103,"","Орби. Выбрать режим и локальную модель",delegate{
                if(ai==null && !speech.Busy) OpenCenter(Section.Models);
            });
            planetButton.Opacity=0;
            modeButton=UI.Button(assistant,30,149,300,32,"Островок","Выбрать локальную модель или управлять другими приложениями",delegate{OpenCenter(Section.Models);},UI.Clear);
            modeButton.Foreground=Accent;modeButton.FontSize=14;
            commandPage=UI.Box(assistant,0,190,360,230);
            Border input;
            phraseBox=Edit(commandPage,0,72,900,"Введи задачу для Орби",out input);
            placeholder=UI.Text(commandPage,"",14,25,325,15,UI.Dim);
            phraseBox.TextChanged+=delegate{UI.Show(placeholder,phraseBox.Text.Length==0);};
            phraseBox.PreviewKeyDown+=delegate(object s,KeyEventArgs e) {
                if(e.Key==Key.Return) {e.Handled=true;Plan(phraseBox.Text,false);}
            };
            microphone=UI.Button(commandPage,0,81,180,36,"Голос","Распознавание речи на компьютере",Talk,UI.Well);
            interpret=UI.Button(commandPage,187,81,173,36,"Открыть Вселенную","Выбрать модель для приложений",delegate {
                if(ai!=null) ai.Cancel(); else OpenCenter(Section.Models);
            },Artwork.Ink("#242039"));
            interpret.Foreground=Artwork.Ink("#D8C6FF");
            agentHint=UI.Text(commandPage,"",5,125,350,13,UI.Grey);
            agentHint.TextWrapping=TextWrapping.Wrap;agentHint.Height=49;
            sample=UI.Button(commandPage,0,177,111,46,"Пример","Вставить пример задачи",delegate {
                Example(Model.Neural(BrainKey)?"Открой Telegram и отправь Роману «Привет, как дела?»":
                    Model.PC(BrainKey)?"Открой блокнот":"Засеки 12 минут");
            },UI.Soft);
            analyze=UI.Button(commandPage,118,177,242,46,"Проверить команду","Разобрать задачу",delegate{Plan(phraseBox.Text,false);},Accent);
            analyze.Foreground=UI.Dark;analyze.FontSize=15;
            reviewPage=UI.Box(assistant,0,190,360,230);
            reviewTitle=UI.Text(reviewPage,"",5,0,350,15,UI.White,true);
            draftBox=Edit(reviewPage,28,95,5000,"Что сделает помощник",out draftPanel);
            draftBox.IsReadOnly=true;
            draftBox.VerticalScrollBarVisibility=ScrollBarVisibility.Hidden;
            draftBox.VerticalContentAlignment=VerticalAlignment.Top;
            draftBox.Margin=new Thickness(10,8,10,6);
            preview=UI.Text(reviewPage,"",5,130,350,13,UI.Grey);
            preview.TextWrapping=TextWrapping.Wrap;preview.Height=41;
            clarification=Edit(reviewPage,128,42,200,"Ответь на вопрос Орби",out clarifyPanel);
            UI.Show(clarifyPanel,false);
            returnButton=UI.Button(reviewPage,0,177,111,46,"Изменить","Вернуться к фразе",EditCommand,UI.Soft);
            applyPlan=UI.Button(reviewPage,118,177,242,46,"Выполнить","Подтвердить действие",RunPlan,Accent);
            applyPlan.Foreground=UI.Dark;applyPlan.FontSize=15;
            UI.Show(reviewPage,false);
            AssistantStatus(null);
        }
        void Example(string phrase) {
            if(speech.Busy || ai!=null) return;
            phraseBox.Text=phrase;phraseBox.Focus();phraseBox.SelectAll();
        }
        Orbi.Mood expression;
        void AnimateAgent() {
            if(planet==null) return;
            planet.Set(Model.Neural(BrainKey),speech.Recording?Orbi.Mood.Listening:expression,
                !checking && Motion && expanded && page==Page.Agent && !Observing && IsVisible);
        }
        void AssistantStatus(string text) {
            bool pc=Model.PC(BrainKey),neural=Model.Neural(BrainKey);
            modeButton.Content=(neural?"Вселенная   ·   ":pc?"":"Островок   ·   ")+Model.Display(BrainKey)+"   ⌄";
            modeButton.Foreground=neural?UI.Colors[1]:Accent;
            modeButton.IsEnabled=skillButton.IsEnabled=sample.IsEnabled=ai==null && !speech.Busy;
            skillButton.Content=Book.Items.Count==0?"Навыки":"Навыки  ·  "+Book.Items.Count;
            placeholder.Text=neural?"Какую задачу поручить?":pc?"Например, «открой блокнот»":"Например, «засеки 12 минут»";
            microphone.Content=downloading!=null?"Отменить загрузку":speech.Recording?"●  Завершить запись":speech.Busy?"Отменить":
                VoicePack.Ready?"Говорить":"Скачать голос · 61 МБ";
            microphone.Foreground=speech.Recording?Artwork.Ink("#FFAA98"):Accent;
            interpret.Content=ai!=null?"Стоп":Lite?"Режимы Орби":neural?"Сменить модель":"Открыть Вселенную";
            interpret.IsEnabled=!speech.Busy;
            microphone.IsEnabled=ai==null;
            analyze.IsEnabled=phraseBox.IsEnabled=!speech.Busy && ai==null;
            analyze.Content=neural?"Поручить Орби":"Проверить команду";
            agentHint.Text=text??(Lite?"Режим Lite. Скажи «открой таблицы» или попроси поставить таймер.":neural?"Выберу приложение и покажу следующий шаг. Ты можешь остановить меня в любой момент.":
                pc?"Открою программу или переключу окно. Для задач в несколько шагов выбери модель.":
                "Я живу в островке. Управляю таймером, плеером и звуком. Для других приложений открой Вселенную.");
            AnimateAgent();
        }
        void OpenAssistant(bool listen) {
            if(flight!=null) {EditCommand();return;}
            if(expanded && page==Page.Agent && speech.Busy) {Talk();return;}
            if(!IsVisible) {hidden=fullScreen=false;hideItem.Text="Скрыть островок";Show();}
            var active=GetForegroundWindow();
            if(active!=hwnd && active!=IntPtr.Zero) previousApp=active;
            commandTarget=previousApp;
            Activate();OpenPanel(Page.Agent);EditCommand();
            if(listen && VoicePack.Ready && downloading==null) Talk();
            else Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate {if(page==Page.Agent) phraseBox.Focus();}));
        }
        void CancelAssistant() {
            speech.Cancel();
            StopFlight();
            planned=original=description=reviewBrain=null;
            phraseBox.Clear();draftBox.Clear();clarification.Clear();
            reviewTitle.Text=preview.Text="";localAction=null;
            UI.Show(reviewPage,false);UI.Show(commandPage,true);
            expression=Orbi.Mood.Ready;
            planet.Set(Model.Neural(BrainKey),expression,false);
        }
        void EditCommand() {
            bool stopped=flight!=null;
            StopFlight();
            localAction=null;reviewBrain=null;
            expression=Orbi.Mood.Ready;
            draftBox.Clear();clarification.Clear();
            UI.Show(reviewPage,false);UI.Show(commandPage,true);
            AssistantStatus(stopped?"Остановил задачу. Выполненные действия остаются в приложении.":null);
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
        void Review(string title,string body,string hint,string button,Orbi.Mood state,bool ask=false) {
            UI.Show(commandPage,false);UI.Show(reviewPage,true);
            UI.Show(clarifyPanel,ask);UI.Show(preview,!ask);
            reviewTitle.Text=title;draftBox.Text=body;draftBox.ScrollToHome();
            preview.Text=hint;
            returnButton.Content=flight!=null?"Стоп":"Изменить";
            UI.Name(returnButton,flight!=null?"Остановить задачу":"Изменить команду");
            applyPlan.Content=button;
            applyPlan.IsEnabled=button.Length>0;
            UI.Name(applyPlan,button.Length>0?button:"Обработка");
            expression=state;AnimateAgent();
            if(ask) {clarification.Clear();clarification.Focus();}
        }
        void Plan(string command,bool model) {
            if(speech.Busy || ai!=null || page!=Page.Agent) return;
            planned=command.Trim();original=phraseBox.Text;
            if(planned.Length==0) {AssistantStatus("Сначала напиши или произнеси команду.");return;}
            if(planned.Length>900) {AssistantStatus("Сократи фразу до 900 символов.");return;}
            bool pc=Model.PC(BrainKey);
            reviewBrain=BrainKey;
            localAction=null;description=null;
            var skill=model?null:Book.Lookup(planned);
            if(skill!=null) {
                if(skill.PC && !pc) {AssistantStatus("Для этого навыка нужен доступ к приложениям.");return;}
                if(!PrepareSkill(skill)) {AssistantStatus("Проверь шаги в разделе «Навыки».");return;}
            } else {
                string intent=Mini.Intent(planned);
                if(intent!=null) PrepareIsland(intent);
                if(description==null && Model.Neural(BrainKey)) {
                    if(!checking) StartFlight(planned);
                    return;
                }
                if(description==null && pc) description=DesktopActions.Describe(planned,commandTarget);
            }
            if(String.IsNullOrWhiteSpace(description)) {
                AssistantStatus(pc?"Для задач в несколько шагов открой Вселенную и выбери модель.":"Попробуй «таймер на 10 минут». Для работы с приложениями открой Вселенную.");
                return;
            }
            Review("Подтверди действие",description+"\n\n"+planned,"Проверь команду перед выполнением.","Выполнить",Orbi.Mood.Review);
        }
        void RunPlan() {
            if(!expanded || page!=Page.Agent || original!=phraseBox.Text || checking || reviewBrain!=BrainKey) return;
            if(flight!=null) {ApproveStep();return;}
            var action=localAction;
            try {
                if(action!=null) {
                    action();if(page==Page.Agent) ClosePanel();
                    return;
                }
                if(!Model.PC(BrainKey)) return;
                var cmd=planned;var target=commandTarget;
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
