using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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
        StackPanel conversation;
        ScrollViewer transcript;
        CancellationTokenSource chatGeneration;
        TextBox liveReply;
        string streamHint;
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
            var head=UI.Box(commandPage,0,10,360,46);
            head.Background=UI.Clear;DragHandle(head,false);
            var logoSmall=UI.Put(head,new Orbi(true),-8,5);
            logoSmall.RenderTransform=new ScaleTransform(.80,.80);
            logoSmall.Set(false,Orbi.Mood.Ready,false);
            UI.Button(head,-3,1,44,42,"","Показать возможности Орби",delegate{StartTour(false);});
            UI.Text(head,"Орби",44,-1,96,19.5,UI.White,true);
            topNote=UI.Text(head,"На этом ПК",45,24,107,12.5,Accent,true);
            historyButton=UI.Symbol(head,152,3,39,"history","История чатов",delegate{ShowHistory(!historyOpen);},UI.Grey);
            createChat=UI.Symbol(head,194,3,39,"plus","Новый чат",NewChat,UI.Grey);
            chatPin=UI.Symbol(head,236,3,39,"pin","Закрепить чат",delegate{pinned=!pinned;UpdatePin();ChatStatus(null);},UI.Grey);
            chatOptions=UI.Symbol(head,277,3,39,"gear","Настройки Orbit",delegate{Switch(Page.Options);},UI.Grey);
            UI.Symbol(head,320,3,39,prefs.Bottom?"down":"up","Свернуть  ·  Esc",ClosePanel,UI.Grey);
            chatArea=UI.Box(commandPage,0,63,360,365);
            welcome=UI.Box(chatArea,0,0,360,365);
            planet=UI.Put(welcome,new Orbi(),0,-6);
            UI.Button(welcome,100,2,160,103,"","Орби. Познакомиться с функциями",delegate{StartTour(false);});
            UI.Text(welcome,"Привет, я Орби",0,108,360,25.5,UI.White,true,TextAlignment.Center);
            heroNote=UI.Text(welcome,"",0,147,360,14.5,sideInk,false,TextAlignment.Center);
            HintRow(186,"spark","Настрой всё под меня",Accent,delegate{Request("Настрой всё под меня");});
            HintRow(243,"cube","Хочу сделать 3D-модель",guideInk,delegate{Request("Хочу сделать 3D-модель");});
            HintRow(300,"pulse","Почему компьютер тормозит?",Artwork.Ink("#89E9C0"),delegate{Request("Почему компьютер тормозит?");});
            conversation=new StackPanel {Width=352,HorizontalAlignment=HorizontalAlignment.Center};
            transcript=UI.Put(chatArea,new ScrollViewer {Width=360,Height=364,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,Content=conversation,
                Background=UI.Clear,PanningMode=PanningMode.VerticalOnly},0,0);
            UI.Name(transcript,"Сообщения в чате");
            var slider=UI.Panel(chatArea,358,0,2.5,32,1,Artwork.Ink("#626B81"));
            slider.IsHitTestVisible=false;UI.Show(slider,false);
            transcript.ScrollChanged+=delegate(object sender,ScrollChangedEventArgs e) {
                if(e.ExtentHeightChange==0 && e.VerticalChange!=0) following=transcript.ScrollableHeight-transcript.VerticalOffset<18;
                slider.Height=Math.Min(364,Math.Max(25,364*364/Math.Max(364,transcript.ExtentHeight)));
                Canvas.SetTop(slider,(364-slider.Height)*transcript.VerticalOffset/Math.Max(1,transcript.ScrollableHeight));
                UI.Show(slider,transcript.IsVisible && transcript.ScrollableHeight>1);
            };
            var dock=UI.Box(commandPage,0,429,360,38);
            chatWidgets=UI.Button(dock,0,0,89,34,"Виджеты","Виджеты островка",delegate{Switch(lastPage);},UI.Well);
            chatWidgets.Foreground=sideInk;
            UI.Button(dock,96,0,86,34,"Навыки","Посмотреть навыки",delegate{OpenCenter(Section.Skills);},UI.Well).Foreground=sideInk;
            UI.Button(dock,189,0,77,34,"Эфир","Защита эфира",delegate{Request("Настрой защиту эфира");},UI.Well).Foreground=sideInk;
            UI.Button(dock,273,0,87,34,"Обзор","Показать возможности",delegate{StartTour(false);},UI.Well).Foreground=Accent;
            composer=UI.Box(commandPage,0,470,360,117);
            inputWell=UI.Panel(composer,0,0,360,117,22,Artwork.Ink("#171A23"));
            inputWell.BorderBrush=chatEdge;inputWell.BorderThickness=new Thickness(1);
            phraseBox=UI.Put(composer,new TextBox {Width=331,Height=57,Foreground=UI.White,Background=UI.Clear,CaretBrush=Accent,
                BorderThickness=new Thickness(0),FontSize=16,VerticalContentAlignment=VerticalAlignment.Center,MaxLength=3600,
                TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
                Padding=new Thickness(0,4,0,3)},15,4);
            UI.Name(phraseBox,"Сообщение Орби. Enter отправляет, Shift и Enter для новой строки.");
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
                if(e.Key==Key.Return && (Keyboard.Modifiers&ModifierKeys.Shift)==0) {e.Handled=true;SendChat();}
                else if(e.Key==Key.PageUp || e.Key==Key.PageDown) {
                    if(e.Key==Key.PageUp) transcript.PageUp();else transcript.PageDown();e.Handled=true;
                }
            };
            var pick=UI.Box(null,0,0,134,40);pick.IsHitTestVisible=false;
            UI.Put(pick,UI.Icon("spark",18,Accent),9,11);
            modeLabel=UI.Text(pick,"",30,10,83,13.2,UI.White,true);
            UI.Put(pick,UI.Icon("down",15,UI.Grey),111,12);
            modeButton=UI.Button(composer,9,66,134,41,pick,"Выбрать модель",delegate{OpenCenter(Section.Models);},UI.Soft);
            actionToggle=UI.Button(composer,148,66,99,41,"Действия","Переключить чат и работу с ПК",ToggleActions,UI.Soft);
            microphone=UI.Symbol(composer,254,66,41,"mic","Микрофон",Talk,UI.White,UI.Soft);
            sendChat=UI.Symbol(composer,302,63,47,"send","Отправить",SendChat,UI.Dark,Accent,22);
            // Status replaces the shortcut row while a model is working.
            agentHint=UI.Text(commandPage,"",3,428,354,13,UI.Grey);
            agentHint.TextWrapping=TextWrapping.Wrap;agentHint.Height=39;
            AutomationProperties.SetLiveSetting(agentHint,AutomationLiveSetting.Polite);
            statusDock=dock;
            history=UI.Box(commandPage,0,63,360,522);
            ShowVoiceKey();
            MakeTour();
            ChatPaint();
        }
        Canvas statusDock;
        void HintRow(double y,string icon,string label,Brush colour,Action act) {
            var c=UI.Box(null,0,0,360,50);
            c.IsHitTestVisible=false;
            UI.Put(c,UI.Icon(icon,21,colour),14,14);
            UI.Text(c,label,48,13,270,15.2,UI.White,true);
            UI.Put(c,UI.Icon("arrow",17,UI.Grey),326,16);
            UI.Button(welcome,0,y,360,50,c,label,act,cardGlass,16);
        }
        double hintUntil;
        void ChatStatus(string text) {
            bool streaming=chatGeneration!=null,recording=speech.Recording,voiceBusy=speech.Busy;
            bool available=!streaming && !voiceBusy && ai==null;
            bool cancel=streaming || voiceBusy;
            string name=Model.Display(BrainKey);
            modeLabel.Text=name=="Команды Windows"?"Windows":name;
            UI.Name(modeButton,"Выбрать модель. Сейчас "+name);
            heroNote.Text=actionMode?"Открывай программы и управляй окнами":Model.Neural(BrainKey)?"Общаемся на твоём компьютере":"Помогу разобраться и настроить Orbit";
            topNote.Text=recording?"Идёт запись":streaming?"Отвечаю…":shield!=null?"Защита эфира":Lite?"Orbit Lite":actionMode?"Действия":"На этом ПК";
            placeholder.Text=recording?"Говори…":actionMode?"Что сделать на компьютере?":Model.Neural(BrainKey)?"Напиши Орби…":"Спроси или попроси настроить…";
            actionToggle.Content=actionMode?"✓ Действия":"Действия";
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
            UI.Show(statusDock,!has && !historyOpen);UI.Show(agentHint,has && !historyOpen);
            UI.Show(composer,!historyOpen);UI.Show(chatArea,!historyOpen);UI.Show(history,historyOpen);
        }

        void ChatPaint(bool toBottom=true) {
            var d=ChatBook.Current;
            bool empty=d.Messages.Count==0 && choices.Count==0;
            UI.Show(welcome,empty);UI.Show(transcript,!empty);
            conversation.Children.Clear();liveReply=null;
            foreach(var msg in d.Messages) {
                var cell=new StackPanel {Width=348,Margin=new Thickness(0,3,0,8)};
                if(!msg.User) {
                    var cap=new DockPanel {LastChildFill=false};
                    cap.Children.Add(new TextBlock {Text=msg.Source==""?"Орби":"Орби   ·   "+msg.Source,Foreground=Accent,FontSize=12.8,
                        FontWeight=FontWeights.SemiBold,MaxWidth=274,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(2,7,0,6)});
                    if(msg.Complete && msg.Text.Length>0) {
                        var tools=UI.Box(null,0,0,67,30);
                        DockPanel.SetDock(tools,Dock.Right);cap.Children.Add(tools);
                        UI.Symbol(tools,35,0,30,"copy","Копировать ответ",delegate {
                            if(!checking) try{Clipboard.SetText(msg.Text);AssistantStatus("Ответ скопирован.");}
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
                var output=new TextBox {Foreground=UI.White,Background=UI.Clear,IsReadOnly=true,BorderThickness=new Thickness(0),
                    Padding=new Thickness(0),FontSize=15.5,Text=msg.Text,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,
                    IsReadOnlyCaretVisible=false,IsTabStop=true,MinWidth=10};
                AutomationProperties.SetName(output,msg.User?"Твоё сообщение":"Ответ Орби");
                output.PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e) {
                    e.Handled=true;transcript.ScrollToVerticalOffset(transcript.VerticalOffset-e.Delta*.52);
                };
                if(!msg.Complete && !msg.User) liveReply=output;
                border.Child=output;cell.Children.Add(border);
                conversation.Children.Add(cell);
            }
            if(!empty) PaintChoices();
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
            EndTour();ClearChoices();
            ChatBook.Current=d;actionMode=false;
            phraseBox.Text=d.Draft;
            ShowHistory(false);ChatPaint();phraseBox.Focus();
        }
        void ShowHistory(bool show) {
            if(history==null) return;
            EndTour();historyOpen=show;
            history.Children.Clear();
            if(show) {
                UI.Text(history,"История",3,4,192,20,UI.White,true);
                UI.Button(history,244,0,112,35,"В чат","Вернуться к чату",delegate{ShowHistory(false);},UI.Soft).Foreground=Accent;
                UI.Text(history,prefs.SaveChats?"Сохранено в этом профиле Windows":"До выхода из Orbit   ·   только на этом ПК",3,43,352,13.5,sideInk);
                var list=new StackPanel {Width=348};
                foreach(var d in ChatBook.Items) {
                    var row=UI.Box(null,0,0,348,54);list.Children.Add(row);
                    UI.Button(row,0,0,302,48,new TextBlock {Text=d.Title,Width=273,FontSize=14,Foreground=UI.White,TextTrimming=TextTrimming.CharacterEllipsis},d.Title,delegate{StartDialogue(d);},
                        d==ChatBook.Current?Artwork.Ink("#30294A"):UI.Well,14);
                    UI.Symbol(row,309,6,36,"close","Удалить чат",delegate {
                        if(!AskUser("Удалить выбранный разговор с этого компьютера?","Удалить чат?"))return;
                        bool current=d==ChatBook.Current;
                        ChatBook.Forget(d);
                        if(current) {ClearChoices();phraseBox.Clear();}
                        ChatPaint();ShowHistory(true);SaveDialogues();
                    },UI.Grey,UI.Well,16);
                }
                if(list.Children.Count==0) UI.Text(history,"Здесь появятся твои разговоры.",0,202,350,15,UI.Grey,false,TextAlignment.Center);
                UI.Put(history,new ScrollViewer{Width=360,Height=376,Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Background=UI.Clear},0,76);
                UI.Button(history,0,466,360,47,prefs.SaveChats?"Выключить и удалить историю с диска":"Сохранять историю на этом ПК",
                    "Настроить сохранение истории чатов",ToggleChatStorage,UI.Soft).Foreground=Accent;
            }
            ChatStatus(null);AnimateAgent();
            if(!show && expanded && page==Page.Agent) phraseBox.Focus();
        }
        void ToggleChatStorage() {
            if(prefs.SaveChats || ChatBook.Broken) {
                if(!AskUser("Удалить сохранённые чаты из профиля? Открытые чаты останутся в памяти до выхода.","Отключить сохранение?")) return;
                if(!ChatBook.EraseSaved()){AssistantStatus("Не удалось удалить файл истории.");return;}
                prefs.SaveChats=false;
            } else {
                if(!AskUser("Сохранить текущие и следующие чаты на этом ПК под защитой учётной записи Windows? В истории до 24 разговоров, в каждом до 80 сообщений.","Сохранять историю?")) return;
                if(!ChatBook.Save()){ShowHistory(false);AssistantStatus("Проверь место на диске и доступ к папке OrbitIsland.");return;}
                prefs.SaveChats=true;
            }
            Save();ShowHistory(historyOpen);
        }
    }
}
