using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        // Only locally constructed choices can run code. A choice is bound to
        // the current turn. It isn't serialized or parsed from model output.
        sealed class Choice {
            public string Label,ProposedDraft;
            public Action Run;
            public bool Keep,CanAnswer,AcceptYes;
        }
        readonly List<Choice> choices=new List<Choice>();
        bool pendingCity;
        int turn;
        void ClearChoices() {
            turn++;choices.Clear();pendingCity=false;handoff=null;
            CancelChatCity();
        }
        Choice Pick(string label,Action action,bool keep=false,bool canAnswer=false,bool acceptYes=false,string proposedDraft=null) {
            return new Choice {Label=label,Run=action,Keep=keep,CanAnswer=canAnswer,AcceptYes=acceptYes,ProposedDraft=proposedDraft};
        }
        Choice NextChoice(string label,Action action) {return Pick(label,action,true,true);}
        Choice SectionButton(string label,Section choice) {
            return NextChoice(label,delegate {OpenCenter(choice);});
        }
        void PaintChoices() {
            foreach(var option in choices) {
                var cell=UI.Box(null,0,0,348,47);
                var color=option==choices[0]?Accent:sideInk;
                var face=UI.Box(null,0,0,346,42);face.IsHitTestVisible=false;
                var text=UI.Text(face,option.Label,15,10,298,14.4,color,true);
                var arrow=UI.Put(face,UI.Icon("arrow",17,color),312,12);
                var btn=UI.Button(cell,0,0,346,42,face,option.Label,delegate {Choose(option);},UI.Soft,14);
                reflow.Add(delegate(double w) {
                    cell.Width=w-12;face.Width=btn.Width=w-14;text.Width=w-62;
                    Canvas.SetLeft(arrow,w-48);
                });
                conversation.Children.Add(cell);
            }
            PaintHandoff();
        }
        void Choose(Choice option) {
            if(option==null || !choices.Contains(option) || chatGeneration!=null || ai!=null || speech.Busy || historyOpen) return;
            if(option.ProposedDraft!=null && !MayPrepareTask(option.ProposedDraft)) return;
            CloseChatMenu(false);EndTour();
            // The navigation choices remain usable on returning from a section.
            if(!option.Keep) {ClearChoices();ChatPaint();}
            option.Run();
        }
        void Say(string text,params Choice[] buttons) {
            var d=ChatBook.Current;
            ChatBook.Touch(d);
            d.Add(new Message(false,text,"Aylbi Mini","guide"));
            ClearChoices();choices.AddRange(buttons);
            ChatPaint();SaveDialogues();
        }
        void Ask(string text,bool keepDraft=false) {
            var d=ChatBook.Current;
            ChatBook.Touch(d);
            d.Add(new Message(true,text));
            ClearChoices();if(!keepDraft) phraseBox.Clear();
        }
        void Request(string text) {
            if(chatGeneration!=null || speech.Busy || ai!=null || historyOpen) return;
            EndTour();
            string keep=phraseBox.Text;
            phraseBox.Text=text;actionMode=false;SendChat();
            if(keep.Length!=0 && phraseBox.Text.Length==0) phraseBox.Text=keep;
        }
        void ToggleActions() {
            if(chatGeneration!=null || speech.Busy || ai!=null) return;
            EndTour();DismissHandoff();actionMode=!actionMode;
            if(actionMode && !Model.PC(BrainKey)) {
                actionMode=false;OfferActions(phraseBox.Text.Trim());return;
            }
            AssistantStatus(actionMode?(Model.Neural(BrainKey)?
                "Для задачи Айлби увидит список программ и выбранное окно. Действия требуют подтверждения.":
                "Команды Windows. Например, «Открой Калькулятор»."):"Снова в чате. Айлби не видит окна.");
            if(actionMode) CueActions();
            phraseBox.Focus();
        }
        void OfferActions(string prompt) {
            actionMode=false;
            EndTour();
            if(Model.Neural(BrainKey)) {
                Say("Это похоже на задачу для ПК. В режиме «Действия» я смогу изучить список программ и выбранное окно. Перед важными шагами попрошу подтверждение.",
                    Pick("Подготовить задачу",delegate {PrepareTask(prompt);},proposedDraft:prompt),
                    Pick("Только обсудить",delegate {if(prompt.Length>0) Reply(prompt);}));
            } else if(prompt.Length<=900 && new TaskText(prompt).Addressed) {
                if(forcedLite) {
                    Say("Чтобы подготовить сообщение в окне, открой обычную версию Атлейры и выбери локальную модель. В Lite я могу открыть приложение.");
                    return;
                }
                Say(Lite?"Для сообщений внутри приложений включи обычный режим и выбери локальную модель.":
                    "Чтобы найти чат и подготовить сообщение, выбери локальную модель. Текст просьбы останется в поле ввода.",
                    Pick(Lite?"Режим работы":"Выбрать модель",delegate {
                        if(phraseBox.Text.Length==0) phraseBox.Text=prompt;
                        OpenCenter(Lite?Section.Performance:Section.Models);
                    },proposedDraft:prompt));
            } else if(prompt.Length<=900 && (PlaybackGoal.WindowRequest(prompt) ||
                PlaybackGoal.Read(prompt)!=null || BrainKey=="rules" && prompt.Length>0)) {
                SuggestActionModel(prompt);
            } else {
                Say((BrainKey=="rules"?"Такая команда не входит в базовый набор. ":"")+
                    "Что нужно делать? Открывать программы и переключать окна я умею без загрузок. Для работы внутри приложений понадобится модель.",
                    Pick("Команды Windows",delegate {
                        if(BrainKey!="rules") SelectBrain("rules",true);
                        actionMode=true;phraseBox.Text=prompt;CueActions();
                        AssistantStatus("Включил команды Windows. Проверь фразу и нажми Enter.");phraseBox.Focus();
                    },proposedDraft:prompt),Pick("Подобрать модель для ПК",delegate {SuggestActionModel(prompt);},proposedDraft:prompt),
                    Pick("Как это работает?",delegate{StartTour(false);},true));
            }
        }
        void PrepareTask(string prompt) {
            actionMode=true;phraseBox.Text=prompt;CueActions();
            AssistantStatus(prompt.Length==0?"Опиши задачу. Перед доступом к окну я спрошу.":"Проверь задачу. По Enter Айлби начнёт выбирать программу.");phraseBox.Focus();
        }
        void SuggestActionModel(string prompt) {
            if(Lite) {
                if(forcedLite) Say("В Lite я открываю программы. Для действий внутри окна нужна обычная версия Атлейры и локальная модель.");
                else Say("Для действий внутри окна включи обычный режим и выбери локальную модель.",SectionButton("Режим работы",Section.Performance));
                return;
            }
            if(prompt.Length>900) {Say("Сократи задачу до 900 символов. Текст остался в поле ввода.");return;}
            var store=Models;
            if(!checking) store.Machine.RefreshMemory();
            var best=store.ForActions();
            var buttons=new List<Choice>();
            string info="Для работы в окне нужна локальная модель. ";
            if(best!=null) {
                info+=(store.Ready(best)?"На ПК уже есть ":"Предлагаю ")+best.name+". "+
                    store.Machine.Fit(best)+" · около "+Hardware.Format(best.Need)+" памяти.\n\n"+
                    (best.key=="Qwen3.5-2B"?"Это облегчённый вариант. В сложных задачах он чаще ошибается. ":"")+
                    "После выбора проверь задачу. Доступ к окну я запрошу отдельно.";
                buttons.Add(ChatModelButton(best,prompt,true));
            } else info+="Проверь свободную память и место на диске. Можно выбрать модель вручную.";
            buttons.Add(Pick("Все модели",delegate {
                if(phraseBox.Text.Length==0) phraseBox.Text=prompt;
                OpenCenter(Section.Models);
            },proposedDraft:prompt));
            buttons.Add(Pick("Не сейчас",delegate {AssistantStatus("Задача не запущена.");}));
            Say(info,buttons.ToArray());
        }
        static readonly Regex TaskStart=new Regex(@"^(?:" + Brand.Agent + @" )?(?:пожалуйста )?(?:открой|запусти|включи программу|переключись|сверни|разверни|отправь|напиши (?:в|через|[^ ]+ (?:в|через))|заполни|перейди в|найди (?:в|на пк)|нажми|вставь)\b");
        void SendChat() {
            if(chatGeneration!=null) {StopReply();return;}
            if(speech.Busy) {Talk();return;}
            if(ai!=null || historyOpen || reviewPage.Visibility==Visibility.Visible) return;
            EndTour();
            string input=phraseBox.Text.Trim();
            if(input.Length==0) {AssistantStatus("Напиши сообщение или нажми микрофон.");phraseBox.Focus();return;}
            if(actionMode) {Plan(input,true);return;}
            // A quoted payload is data, even when it names a tour, a skill or a timer.
            if(input.Length<=900 && (new TaskText(input).Addressed || PlaybackGoal.WindowRequest(input) ||
                !Lite && !media.Available && PlaybackGoal.Read(input)!=null)) {
                Ask(input);OfferActions(input);return;
            }
            string clean=Mini.Clean(input);
            if(choices.Count!=0 || pendingCity) {
                if(AnswerChoice(clean)) return;
            }
            if(pendingCity && input.Length<=70 && City.ValidQuery(input)) {
                Ask(input);ChatFindCity(input);return;
            }
            if(Book.Lookup(input)!=null) {Plan(input,false);return;}
            if(Guide(input,clean)) return;
            bool neural=Model.Neural(BrainKey);
            if((!neural || ClearLocalCommand(clean)) && ClassicIntent(Mini.Intent(input))) {
                Plan(input,false);return;
            }
            if(input.Length<=900 && TaskStart.IsMatch(clean) && !clean.StartsWith("напиши код")) {
                if(BrainKey=="rules" && DesktopActions.Describe(input,commandTarget)!=null) Plan(input,false);
                else {Ask(input);OfferActions(input);}
                return;
            }
            Ask(input);
            if(!neural) {SuggestModel(input);return;}
            Reply(input);
        }
        void SuggestModel(string prompt) {
            if(Lite) {
                Say("В Lite я настраиваю Atleyra и понимаю короткие команды. Для свободного разговора нужна обычная версия и локальная модель.",
                    SectionButton("Режим работы",Section.Performance),Pick("Настроить Atleyra",SetupHome,true));
                return;
            }
            var store=Models;
            var hw=store.Machine;
            var suggested=Model.Find(hw.Recommended);
            var ready=Model.All.Where(m=>hw.Fits(m) && store.Ready(m)).OrderByDescending(m=>m==suggested).FirstOrDefault();
            var m1=ready??suggested;
            var options=new List<Choice>();
            string intro=prompt.Length==0?"Для длинных задач и общения нужна локальная модель.":
                "Я пока работаю на Aylbi Mini. Для свободного разговора подключи локальную модель.";
            if(m1!=null) {
                intro+="\n\n"+(ready!=null?"Уже установлена ": "Для этого ПК подойдёт ")+m1.name+
                    ". "+hw.Fit(m1)+" · около "+Hardware.Format(m1.Need)+" памяти. Модель может ошибаться.";
                if(ready!=null || store.Space(m1)) options.Add(ChatModelButton(m1,prompt));
                else intro+=" На диске мало места.";
                var small=Model.Find("Qwen3-0.6B");
                if(ready==null && small!=null && small!=m1 && small.Size<m1.Size && hw.Fits(small) && store.Space(small))
                    options.Add(ChatModelButton(small,prompt));
            } else intro+=" Сейчас мало свободной памяти. Сначала закрой тяжёлые программы.";
            options.Add(SectionButton("Все модели  ·  "+Model.All.Length,Section.Models));
            Say(intro,options.ToArray());
        }
        Choice ChatModelButton(Model model,string prompt,bool forTask=false) {
            bool installed=Models.Ready(model);
            return Pick(installed?"Включить "+model.name:(forTask?"Скачать":model.name)+"  ·  "+Hardware.Bytes(Models.Missing(model)),
                delegate {
                    if(installed && Models.Ready(model) && !Lite && Models.Machine.Fits(model)) {
                        SelectBrain(model.key,true);
                        if(forTask) PrepareTask(prompt);
                        else if(prompt.Length==0) Say("Выбрана "+model.name+". Что обсудим?");
                        else Reply(prompt);
                    } else BeginChatDownload(model,prompt,forTask);
                },!forTask,proposedDraft:forTask?prompt:null);
        }
        void StopReply() {
            if(chatGeneration==null) return;
            chatGeneration.Cancel();
            streamHint="Останавливаю…";AssistantStatus(null);
        }
        void RepeatLast() {
            var list=ChatBook.Current.Messages;
            if(chatGeneration!=null || ai!=null || speech.Busy || !Model.Neural(BrainKey) || list.Count<2 ||
                list.Last().Card!="model" || !list[list.Count-2].User) return;
            list.RemoveAt(list.Count-1);
            Reply(list.Last().Text);
        }
        void BeginWriting() {
            if(replyStarted || chatGeneration==null || chatGeneration.IsCancellationRequested) return;
            replyStarted=true;streamHint=null;AssistantStatus(null);
        }
        async void Reply(string prompt) {
            if(!Model.Neural(BrainKey) || chatGeneration!=null || speech.Busy || ai!=null || checking) return;
            ClearChoices();
            var d=ChatBook.Current;
            // If the user chose discussion after a local suggestion, keep the question once.
            int last=d.Messages.Count-1;
            if(last>0 && d.Messages[last].Card=="guide" && d.Messages[last-1].User && d.Messages[last-1].Text==prompt)
                d.Messages.RemoveAt(last);
            if(d.Messages.Count==0 || !d.Messages.Last().User || d.Messages.Last().Text!=prompt) Ask(prompt);
            var payload=d.Context(prompt);
            string key=BrainKey;
            var cts=chatGeneration=new CancellationTokenSource();
            var answer=new Message(false,"…",Model.Display(key),"model") {Complete=false};
            d.Add(answer);
            streamHint="Подключаю модель на этом ПК…";ChatPaint();
            var status=new Progress<string>(text=>{
                if(chatGeneration!=cts || cts.IsCancellationRequested || replyStarted) return;
                streamHint=text;ChatStatus(null);
            });
            var stream=new Progress<string>(text=>{
                if(chatGeneration!=cts || cts.IsCancellationRequested) return;
                answer.Text=text;
                if(liveReply!=null) {liveReply.RenderText(text,true);if(following) ScrollChat();}
                if(!replyStarted && !String.IsNullOrWhiteSpace(text)) BeginWriting();
            });
            try {
                answer.Text=await Brain.Chat(key,payload,status,stream,cts.Token);
                cts.Token.ThrowIfCancellationRequested();
                if(d==ChatBook.Current && key==BrainKey && answer.Text.Length>0) SuggestHandoff(prompt);
            } catch(Exception e) {
                answer.Card="interrupted";
                if(cts.IsCancellationRequested) answer.Text=(answer.Text=="…"?"":answer.Text+"\n\n")+"Ответ остановлен.";
                else {
                    answer.Text=e is InvalidDataException?e.Message:e is OperationCanceledException?
                        "Модель долго не отвечает. Попробуй более лёгкую.":
                        "Не удалось запустить ответ. Проверь память и выбранную модель.";
                    if(d==ChatBook.Current && key==BrainKey) {
                        choices.Add(Pick("Повторить запрос",delegate{Reply(prompt);}));
                        choices.Add(SectionButton("Выбрать модель",Section.Models));
                    }
                }
            } finally {
                answer.Complete=true;
                chatGeneration=null;replyStarted=false;cts.Dispose();streamHint=null;
                if(d==ChatBook.Current) {ChatPaint(following);SaveDialogues();}
                if(expanded && page==Page.Agent && IsActive && !historyOpen) phraseBox.Focus();
            }
        }
    }
}
