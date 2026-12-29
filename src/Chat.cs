using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation;
using System.Windows.Threading;
using System.Threading;

namespace Orbit {
    partial class Island {
        Dialogues chats;
        Dialogues ChatBook {get {return chats??(chats=new Dialogues(checking?null:
            Path.Combine(Path.GetDirectoryName(Preferences.PathName),"chats.dat"),prefs.SaveChats));}}
        Canvas welcome,history,chatArea,composer;
        TextBlock modeLabel,heroNote,topNote;
        Border inputWell;
        Button actionToggle,sendChat,historyButton,createChat,chatWidgets,chatOptions,chatPin;
        Canvas chatHead,chatFace,modelFace;
        Button heroButton;
        Image welcomeSky,reviewSky;
        // A single, static illustration shares one decoded frame across both panels.
        // The only animated face in the open panel is the one in its header.
        static readonly Lazy<BitmapSource> skyArt = new Lazy<BitmapSource>(delegate {
            using(var stream=Embedded.Open("ChatSky")) {
                var image=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                image.Freeze();return image;
            }
        });
        static Image Sky(Canvas parent,double top) {
            var art=new Image {Source=skyArt.Value,Width=360,Height=112,IsHitTestVisible=false};
            RenderOptions.SetBitmapScalingMode(art,BitmapScalingMode.HighQuality);
            return UI.Put(parent,art,0,top);
        }
        TextBlock welcomeTitle;
        FrameworkElement modelChevron;
        readonly List<Button> tips=new List<Button>();
        readonly List<Action<double>> reflow=new List<Action<double>>();
        readonly List<Action<double>> historyLayout=new List<Action<double>>();
        StackPanel conversation;
        ScrollViewer transcript;
        CancellationTokenSource chatGeneration;
        ReplyView liveReply;
        string streamHint;
        bool replyStarted;
        Orbi.Mood ReplyExpression {get{return replyStarted?Orbi.Mood.Writing:Orbi.Mood.Planning;}}
        bool historyOpen,actionMode,following=true;
        static readonly Brush cardGlass=Artwork.Ink("#171B25"),sideInk=Artwork.Ink("#C0C9DE"),
            guideInk=Artwork.Ink("#D6CBFF"),chatEdge=Artwork.Ink("#606D83");

        bool AskUser(string message,string title) {
            if(checking) return false;
            dialog=true;
            try {return MessageBox.Show(this,message,title,MessageBoxButton.YesNo,MessageBoxImage.Question,
                MessageBoxResult.No)==MessageBoxResult.Yes;}
            finally {dialog=false;}
        }
        void ShowVoiceKey() {
            if(microphone!=null) microphone.ToolTip=voiceKey?"Голос · Ctrl + Alt + Пробел":"Голос. Сочетание Ctrl + Alt + Пробел уже занято";
        }
        void BuildChat() {
            historyOpen=false;menuShown=false;historyLayout.Clear();tips.Clear();
            var head=chatHead=UI.Box(commandPage,0,10,360,46);
            head.Background=UI.Clear;DragHandle(head,false);
            chatFold=UI.Symbol(head,324,3,39,prefs.Bottom?"down":"up","Свернуть  ·  Esc",ClosePanel,UI.Grey);
            UI.Text(head,"Айлби",49,-1,96,19.5,UI.White,true);
            topNote=UI.Text(head,"На этом ПК",50,24,107,12.5,Accent,true);
            historyButton=UI.Symbol(head,135,3,39,"history","История чатов",delegate{ShowHistory(!historyOpen);},UI.Grey);
            createChat=UI.Symbol(head,177,3,39,"plus","Новый чат",NewChat,UI.Grey);
            chatPin=UI.Symbol(head,219,3,39,"pin","Закрепить чат",delegate {pinned=!pinned;UpdatePin();ChatStatus(null);},UI.Grey);
            chatOptions=UI.Symbol(head,261,3,39,"more","Ещё  ·  инструменты и размер чата",ToggleChatMenu,UI.Grey,null,21);
            chatFace=UI.Box(head,-8,0,54,46);chatFace.Background=UI.Clear;
            headerPlanet=UI.Put(chatFace,new Orbi(true),-1,2);
            headerPlanet.RenderTransform=new ScaleTransform(.94,.94);
            headerPlanet.Set(Model.Neural(BrainKey),Orbi.Mood.Ready,false);
            PlanetHandle(chatFace,"Вернуться к сообщению");
            chatArea=UI.Box(commandPage,0,63,360,365);
            welcome=UI.Box(chatArea,0,0,360,365);
            welcomeSky=Sky(welcome,0);
            heroButton=UI.Button(welcome,100,2,160,103,"","Показать обзор возможностей Айлби",delegate{StartTour(false);});
            welcomeTitle=UI.Text(welcome,"Чем помочь?",0,108,360,25.5,UI.White,true,TextAlignment.Center);
            heroNote=UI.Text(welcome,"",0,147,360,14.5,sideInk,false,TextAlignment.Center);
            HintRow(186,"spark","Настрой всё под меня",Accent,delegate{Request("Настрой всё под меня");});
            HintRow(243,"cube","Хочу сделать 3D-модель",guideInk,delegate{Request("Хочу сделать 3D-модель");});
            HintRow(300,"pulse","Почему компьютер тормозит?",Artwork.Ink("#89E9C0"),delegate{Request("Почему компьютер тормозит?");});
            conversation=new StackPanel {Width=352,HorizontalAlignment=HorizontalAlignment.Center};
            transcript=UI.Put(chatArea,new ScrollViewer {Width=360,Height=364,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,Content=conversation,
                Background=UI.Clear,PanningMode=PanningMode.VerticalOnly},0,0);
            UI.Name(transcript,"Сообщения в чате");
            UI.ScrollRail(transcript);
            transcript.ScrollChanged+=delegate(object sender,ScrollChangedEventArgs e) {
                if(e.ExtentHeightChange==0 && e.ViewportHeightChange==0 && e.VerticalChange!=0 && !restoringScroll)
                    following=transcript.ScrollableHeight-transcript.VerticalOffset<18;
            };
            composer=UI.Box(commandPage,0,470,360,117);
            inputWell=UI.Panel(composer,0,0,360,117,22,Artwork.Ink("#171A23"));
            inputWell.BorderBrush=chatEdge;inputWell.BorderThickness=new Thickness(1);
            phraseBox=UI.Put(composer,new TextBox {Width=331,Height=57,Foreground=UI.White,Background=UI.Clear,CaretBrush=Accent,
                BorderThickness=new Thickness(0),FontSize=16,VerticalContentAlignment=VerticalAlignment.Center,MaxLength=3600,
                TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
                Padding=new Thickness(0,4,0,3)},15,4);
            UI.Name(phraseBox,"Сообщение Айлби. Enter отправляет, Shift и Enter для новой строки.");
            phraseBox.GotKeyboardFocus+=delegate {inputWell.BorderBrush=Accent;};
            phraseBox.LostKeyboardFocus+=delegate {inputWell.BorderBrush=chatEdge;};
            placeholder=UI.Text(composer,"Спроси или попроси настроить…",16,23,328,15,UI.Grey);
            phraseBox.Text=ChatBook.Current.Draft;
            UI.Show(placeholder,phraseBox.Text.Length==0);
            phraseBox.TextChanged+=delegate {
                UI.Show(placeholder,phraseBox.Text.Length==0);
                ChatBook.Current.Draft=phraseBox.Text;
                if(touring && phraseBox.Text.Length>0) EndTour();
            };
            phraseBox.PreviewKeyDown+=delegate(object s,KeyEventArgs e) {
                if(e.Key==Key.Return && (Keyboard.Modifiers&ModifierKeys.Shift)==0) {
                    e.Handled=true;
                    if(FreshReturn(e.IsRepeat,Keyboard.Modifiers,IsActive,phraseBox.IsEnabled)) SendChat();
                }
                else if(e.Key==Key.PageUp || e.Key==Key.PageDown) {
                    if(e.Key==Key.PageUp) transcript.PageUp();else transcript.PageDown();e.Handled=true;
                }
            };
            var pick=modelFace=UI.Box(null,0,0,134,40);pick.IsHitTestVisible=false;
            UI.Put(pick,UI.Icon("spark",18,Accent),9,11);
            modeLabel=UI.Text(pick,"",30,10,83,13.2,UI.White,true);
            modelChevron=UI.Put(pick,UI.Icon("down",15,UI.Grey),111,12);
            modeButton=UI.Button(composer,9,66,134,41,pick,"Выбрать модель",delegate{OpenCenter(Section.Models);},UI.Soft);
            actionToggle=UI.Button(composer,148,66,99,41,"Действия","Переключить чат и работу с ПК",ToggleActions,UI.Soft);
            microphone=UI.Symbol(composer,254,66,41,"mic","Микрофон",Talk,UI.White,UI.Soft);
            sendChat=UI.Symbol(composer,302,63,47,"send","Отправить",SendChat,UI.Dark,Accent,22);
            // Status borrows space only while there is something to report.
            agentHint=UI.Text(commandPage,"",3,428,354,13,UI.Grey);
            agentHint.TextWrapping=TextWrapping.Wrap;agentHint.Height=39;
            AutomationProperties.SetLiveSetting(agentHint,AutomationLiveSetting.Polite);

            history=UI.Box(commandPage,0,63,360,522);
            ShowVoiceKey();
            MakeGrips();
            MakeChatMenu();
            MakeTour();
            LayoutChat();
            ChatPaint();
        }
        void HintRow(double y,string icon,string label,Brush colour,Action act) {
            var c=UI.Box(null,0,0,360,50);
            c.IsHitTestVisible=false;
            UI.Put(c,UI.Icon(icon,21,colour),14,14);
            UI.Text(c,label,48,13,270,15.2,UI.White,true);
            UI.Put(c,UI.Icon("arrow",17,UI.Grey),326,16);
            tips.Add(UI.Button(welcome,0,y,360,50,c,label,act,cardGlass,16));
        }
        double hintUntil;
        void UpdateChatNote() {
            bool tiny=topNote.Width<89;
            topNote.Text=speech.Recording?(tiny?"Запись":"Идёт запись"):chatGeneration!=null?(replyStarted?"Пишу…":"Думаю…"):
                touring?"Обзор":actionMode?"Действия":shield!=null?(tiny?"Эфир":"Защита эфира"):Lite?"Atleyra Lite":tiny?"Локально":"На этом ПК";
        }
        void ChatStatus(string text) {
            bool streaming=chatGeneration!=null,recording=speech.Recording,voiceBusy=speech.Busy;
            bool available=!streaming && !voiceBusy && ai==null;
            bool cancel=streaming || voiceBusy;
            string name=Model.Display(BrainKey);
            modeLabel.Text=name=="Команды Windows"?"Windows":name;
            UI.Name(modeButton,"Выбрать модель. Сейчас "+name);
            heroNote.Text=actionMode?"Открывай программы и управляй окнами":Model.Neural(BrainKey)?"Общаемся на твоём компьютере":"Помогу настроить Atleyra под тебя";
            UpdateChatNote();
            placeholder.Text=recording?"Говори…":actionMode?"Что сделать на компьютере?":Model.Neural(BrainKey)?"Напиши Айлби…":"Спроси или попроси настроить…";
            UpdateActionLabel();
            actionToggle.Background=actionMode?Artwork.Ink("#40365F"):UI.Soft;
            actionToggle.Foreground=actionMode?guideInk:UI.White;
            UI.Name(actionToggle,actionMode?"Действия включены. Вернуться в чат":"Действия. Дать поручение на ПК");
            chatPin.Background=pinned?UI.Soft:UI.Clear;
            chatPin.Content=UI.Icon("pin",18,pinned?Accent:UI.Grey);
            UI.Name(chatPin,pinned?"Открепить чат":"Закрепить чат");
            microphone.Content=UI.Icon(recording||downloading!=null?"stop":"mic",18,recording?Artwork.Ink("#FFAA98"):UI.White);
            UI.Name(microphone,downloading!=null?"Отменить загрузку":recording?"Завершить запись":voiceBusy?"Отменить":
                VoicePack.Ready?"Говорить":"Скачать голос · 61 МБ");
            if(!voiceBusy && downloading==null) ShowVoiceKey();
            microphone.IsEnabled=!streaming && ai==null;
            sendChat.Content=UI.Icon(cancel?"stop":"send",22,UI.Dark);
            UI.Name(sendChat,streaming?"Остановить ответ":recording?"Завершить запись":voiceBusy?"Отменить":actionMode?"Проверить задачу":"Отправить сообщение");
            phraseBox.IsEnabled=available;
            modeButton.IsEnabled=actionToggle.IsEnabled=createChat.IsEnabled=historyButton.IsEnabled=available;
            if(ChatBook.Broken && String.IsNullOrEmpty(text)) text="Не удалось прочитать историю. Проверь настройки чатов.";
            if(text==null && streaming) text=streamHint;
            bool has=!String.IsNullOrWhiteSpace(text);
            agentHint.Text=text??"";
            agentHint.ToolTip=text;
            hintUntil=has && available && downloading==null?Now+6:0;
            bool resize=(agentHint.Visibility==Visibility.Visible)!=(has && !historyOpen);
            UI.Show(agentHint,has && !historyOpen);
            UI.Show(composer,!historyOpen);UI.Show(chatArea,!historyOpen);UI.Show(history,historyOpen);
            if(resize) LayoutChat();
            if(menuShown) SyncChatMenu();
        }

        void ChatPaint(bool toBottom=true) {
            var d=ChatBook.Current;
            bool empty=d.Messages.Count==0 && choices.Count==0;
            UI.Show(welcome,empty);UI.Show(transcript,!empty);
            conversation.Children.Clear();reflow.Clear();liveReply=null;
            scrollGeneration++;restoringScroll=false;
            foreach(var msg in d.Messages) {
                var cell=new StackPanel {Width=348,Margin=new Thickness(0,3,0,8)};
                TextBlock caption=null;
                if(!msg.User) {
                    var cap=new DockPanel {LastChildFill=false};
                    cap.Children.Add(caption=new TextBlock {Text=msg.Source==""?"Айлби":"Айлби   ·   "+Brand.ModelLabel(msg.Source),Foreground=Accent,FontSize=12.8,
                        FontWeight=FontWeights.SemiBold,MaxWidth=274,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(2,7,0,6)});
                    if(msg.Complete && msg.Text.Length>0) {
                        var tools=UI.Box(null,0,0,67,30);
                        DockPanel.SetDock(tools,Dock.Right);cap.Children.Add(tools);
                        UI.Symbol(tools,35,0,30,"copy","Копировать ответ",delegate {
                            if(!checking) try{Clipboard.SetText(ReplyMarkup.Plain(msg.Text));AssistantStatus("Ответ скопирован.");}
                            catch(Exception){AssistantStatus("Буфер обмена занят. Попробуй ещё раз.");}
                        },UI.Grey,null,15);
                        if(msg==d.Messages.Last() && msg.Card=="model" && Model.Neural(BrainKey))
                            UI.Symbol(tools,0,0,30,"reset","Ответить заново",RepeatLast,UI.Grey,null,16);
                    }
                    cell.Children.Add(cap);
                }
                var border=new Border {CornerRadius=msg.User?new CornerRadius(17,17,5,17):new CornerRadius(4),
                    Background=msg.User?Artwork.Ink("#30294A"):UI.Clear,MaxWidth=msg.User?319:345,
                    Padding=msg.User?new Thickness(13,9,13,10):new Thickness(1,2,2,3),
                    HorizontalAlignment=msg.User?HorizontalAlignment.Right:HorizontalAlignment.Left};
                ReplyView answer=msg.User?null:new ReplyView(msg.Text,!msg.Complete,Accent);
                Control output=answer;
                if(msg.User) output=new TextBox {Foreground=UI.White,Background=UI.Clear,IsReadOnly=true,BorderThickness=new Thickness(0),
                    Padding=new Thickness(0),FontSize=15.5,Text=msg.Text,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,
                    IsReadOnlyCaretVisible=false,IsTabStop=true,MinWidth=10};
                AutomationProperties.SetName(output,msg.User?"Твоё сообщение":"Ответ Айлби");
                output.PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e) {
                    e.Handled=true;transcript.ScrollToVerticalOffset(transcript.VerticalOffset-e.Delta*.52);
                };
                if(!msg.Complete && !msg.User) liveReply=answer;
                border.Child=output;cell.Children.Add(border);
                reflow.Add(delegate(double w) {
                    cell.Width=w-12;
                    if(caption!=null) caption.MaxWidth=w-86;
                    border.MaxWidth=msg.User?Math.Min(w-41,w*.89):w-15;
                    if(answer==null) output.FontSize=MessageSize;
                    else {answer.Width=border.MaxWidth-3;answer.SizeText(MessageSize);}
                });
                conversation.Children.Add(cell);
            }
            if(!empty) PaintChoices();
            ReflowMessages();
            ChatStatus(null);
            AnimateAgent();
            if(toBottom){following=true;ScrollChat();}
        }
        void ScrollChat() {
            if(checking) {transcript.ScrollToEnd();return;}
            Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{if(following) transcript.ScrollToEnd();}));
        }
        void SaveDialogues() {
            if(prefs.SaveChats && !ChatBook.Save()) AssistantStatus("Не удалось сохранить историю. Она доступна до выхода.");
        }
        void NewChat() {
            if(chatGeneration!=null || ai!=null || speech.Busy) return;
            StartDialogue(new Dialogue());
        }
        void StartDialogue(Dialogue d) {
            CloseChatMenu(false);EndTour();ClearChoices();
            ChatBook.SwitchTo(d);actionMode=false;
            phraseBox.IsUndoEnabled=false;
            phraseBox.Text=d.Draft;
            phraseBox.IsUndoEnabled=true;
            phraseBox.CaretIndex=phraseBox.Text.Length;
            ShowHistory(false);ChatPaint();phraseBox.Focus();
        }
        void ShowHistory(bool show) {
            if(history==null) return;
            CloseChatMenu(false);EndTour();historyLayout.Clear();historyOpen=show;
            history.Children.Clear();
            if(show) {
                UI.Text(history,"История",3,4,192,20,UI.White,true);
                var back=UI.Button(history,244,0,112,35,"В чат","Вернуться к чату",delegate{ShowHistory(false);},UI.Soft);back.Foreground=Accent;
                var note=UI.Text(history,prefs.SaveChats?"Чаты на ПК   ·   черновики до выхода":"До выхода из Atleyra   ·   только на этом ПК",3,43,352,13.5,sideInk);
                var list=new StackPanel {Width=348};
                foreach(var d in ChatBook.History) {
                    var row=UI.Box(null,0,0,348,54);list.Children.Add(row);
                    var open=UI.Button(row,0,0,302,48,new TextBlock {Text=d.Title,Width=273,FontSize=14,Foreground=UI.White,TextTrimming=TextTrimming.CharacterEllipsis},d.Title,delegate{StartDialogue(d);},
                        d==ChatBook.Current?Artwork.Ink("#30294A"):UI.Well,14);
                    var remove=UI.Symbol(row,309,6,36,"close","Удалить чат",delegate {
                        if(!AskUser("Удалить выбранный разговор с этого компьютера?","Удалить чат?"))return;
                        bool current=d==ChatBook.Current;
                        ChatBook.Forget(d);
                        if(current) StartDialogue(ChatBook.Current);
                        ChatPaint();ShowHistory(true);SaveDialogues();
                    },UI.Grey,UI.Well,16);
                    historyLayout.Add(delegate(double w){
                        row.Width=w-20;open.Width=w-66;
                        ((TextBlock)open.Content).Width=w-98;Canvas.SetLeft(remove,w-59);
                    });
                }
                var empty=UI.Text(history,"Здесь появятся твои разговоры.",0,202,350,15,UI.Grey,false,TextAlignment.Center);
                UI.Show(empty,list.Children.Count==0);
                var scroll=UI.Put(history,new ScrollViewer{Width=360,Height=376,Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Background=UI.Clear},0,76);
                UI.ScrollRail(scroll);
                var storage=UI.Button(history,0,466,360,47,prefs.SaveChats?"Выключить и удалить историю с диска":"Сохранять историю на этом ПК",
                    "Настроить сохранение истории чатов",ToggleChatStorage,UI.Soft);
                storage.Foreground=Accent;
                historyLayout.Add(delegate(double w){
                    Canvas.SetLeft(back,w-116);note.Width=w-6;list.Width=w-20;empty.Width=w;
                    scroll.Width=w;scroll.Height=history.Height-138;
                    storage.Width=w;Canvas.SetTop(storage,history.Height-47);
                    Canvas.SetTop(empty,history.Height*.47);
                });
                LayoutChat();
            }
            ChatStatus(null);AnimateAgent();
            if(!show && expanded && page==Page.Agent) phraseBox.Focus();
        }
        string StorageQuestion {
            get {
                return prefs.SaveChats || ChatBook.Broken?
                    "Переписка на диске будет удалена. Открытые чаты останутся до выхода из Атлейры.":
                    "Сохранить текущие и следующие чаты в профиле Windows? До 24 разговоров по 80 сообщений. Черновики остаются в памяти до выхода.";
            }
        }
        // Both entry points require their own explicit decision. Opening the
        // settings card or looking at a conversation never implies consent.
        string ApplyChatStorage(bool erase) {
            if(prefs.ReadFailed) return "Нет доступа к настройкам. Сохранение чатов отключено.";
            if(erase) {
                if(!ChatBook.EraseSaved()) return "Не удалось удалить файл истории.";
            } else if(!ChatBook.Save()) return "Проверь место на диске и доступ к папке OrbitIsland.";
            prefs.SaveChats=!erase;
            Save();return null;
        }
        void ToggleChatStorage() {
            bool erase=prefs.SaveChats || ChatBook.Broken;
            if(!prefs.ReadFailed && !AskUser(StorageQuestion,erase?"Отключить сохранение?":"Сохранять историю?")) return;
            var problem=ApplyChatStorage(erase);
            if(problem!=null) {ShowHistory(false);AssistantStatus(problem);return;}
            ShowHistory(historyOpen);
        }
    }
}
