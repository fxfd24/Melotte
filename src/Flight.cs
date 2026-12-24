using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Threading;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        sealed class Flight {
            public readonly CancellationTokenSource Stop=new CancellationTokenSource();
            public TaskCompletionSource<string> Approval;
            public readonly List<string> Trail=new List<string>();
            public bool Ask,Compact,Escape;
            public int Step;
            public Orbi.Mood State=Orbi.Mood.Looking;
            public string LastInput="",LastTarget="";
        }
        Flight flight;
        Canvas working;
        TextBlock progressTitle,progressCaption,progressState;
        Orbi workPlanet;
        RingPointer workPointer;
        Button workStop;
        readonly DispatcherTimer progressTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(33)};
        double progressEpoch;
        bool Observing {get{return flight!=null && flight.Compact;}}
        void MakeProgress() {
            progressTimer.Stop();progressTimer.Tick-=AdvanceProgress;progressTimer.Tick+=AdvanceProgress;
            working=UI.Box(dashboard,17,0,360,136);
            var head=UI.Box(working,0,9,360,46);
            head.Background=UI.Clear;DragHandle(head,false);
            workPlanet=UI.Put(head,new Orbi(true),-9,2);
            workPlanet.RenderTransform=new ScaleTransform(.94,.94);
            UI.Text(head,"Орби",49,-1,154,19.5,UI.White,true);
            progressState=UI.Text(head,"Смотрю",50,24,189,12.5,Accent,true);
            AutomationProperties.SetLiveSetting(progressState,AutomationLiveSetting.Polite);
            workStop=UI.Button(head,271,4,89,38,"■   Стоп","Остановить задачу",EditCommand,Artwork.Ink("#482637"));
            workStop.Foreground=Artwork.Ink("#FFB1BE");
            UI.Panel(working,0,60,360,60,18,Artwork.Ink("#161A26"));
            UI.Panel(working,11,72,36,36,18,Artwork.Ink("#30294A"));
            progressTitle=UI.Text(working,"",57,66,286,15,UI.White,true);
            progressCaption=UI.Text(working,"",57,92,286,12.5,UI.Grey);
            workPointer=UI.Put(working,new RingPointer(Accent){Width=360,Height=136,Opacity=0},0,0);
            UI.Show(working,false);
        }
        void ProgressFrame(double phase) {
            workPointer.Frame(workPlanet,new Point(19.2,31.68+workPlanet.Lift*.412),new Point(21.3,80),phase,.77,26.35/.77);
            if(!CursorMotion) workPlanet.Departure=0;
        }
        void AdvanceProgress(object sender,EventArgs e) {
            if(!Observing || !IsVisible || !working.IsVisible) {EndProgress();return;}
            double t=CursorMotion?(Now-progressEpoch)/.78:1;
            ProgressFrame(Math.Min(1,t));
            if(t>=1) progressTimer.Stop();
        }
        void EndProgress() {
            progressTimer.Stop();
            workPointer.Reset(workPlanet);
        }
        void SetProgressFace() {
            if(workPlanet==null) return;
            workPlanet.Set(Model.Neural(BrainKey),Observing?flight.State:Orbi.Mood.Ready,
                FaceMotion && expanded && page==Page.Agent && Observing && IsVisible);
        }
        void CompactFlight(bool compact) {
            if(flight!=null) flight.Compact=compact;
            UI.Show(panelHead,page!=Page.Agent);
            if(compact) {
                EndTour();
                progressEpoch=Now;
                if(CursorMotion && !checking && IsVisible) {ProgressFrame(0);progressTimer.Start();}
                else ProgressFrame(1);
            } else EndProgress();
            UI.Show(working,compact);
            UI.Show(assistant,!compact && page==Page.Agent);
            if(expanded && page==Page.Agent) Retarget();
            AnimateAgent();
        }
        void Busy(Flight run,string text,Orbi.Mood state=Orbi.Mood.Looking) {
            if(flight!=run) return;
            run.State=state;progressTitle.Text=text;
            progressState.Text=state==Orbi.Mood.Planning?"Думаю":state==Orbi.Mood.Acting?"Делаю":
                state==Orbi.Mood.Waiting?"Жду изменений":"Смотрю";
            progressCaption.Text="Шаг "+run.Step+" из "+AgentPlan.Limit+(run.Escape?"   ·   Esc для остановки":"   ·   Действия");
            if(!run.Compact) CompactFlight(true);
            else SetProgressFace();
        }
        void StopFlight() {
            var run=flight;
            if(run==null) return;
            flight=null;ai=null;
            if(run.Escape) UnregisterHotKey(hwnd,101);
            run.Stop.Cancel();
            if(run.Approval!=null) run.Approval.TrySetCanceled();
            CompactFlight(false);
        }
        void ApproveStep() {
            var run=flight;
            if(run==null || run.Approval==null || run.Compact || !applyPlan.IsEnabled) return;
            string answer=run.Ask?clarification.Text.Trim():"OK";
            if(answer.Length==0) {clarification.Focus();return;}
            applyPlan.IsEnabled=false;
            run.Approval.TrySetResult(answer);
        }
        async Task<string> Permission(Flight run,string title,string detail,string note,string button,bool ask=false) {
            var token=run.Stop.Token;
            token.ThrowIfCancellationRequested();
            run.Ask=ask;
            run.Approval=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            CompactFlight(false);
            Review(title,detail,note,button,Orbi.Mood.Review,ask);
            if(ask) {Activate();clarification.Focus();}
            string reply=await run.Approval.Task;
            run.Approval=null;
            token.ThrowIfCancellationRequested();
            if(flight!=run || page!=Page.Agent || !expanded || reviewBrain!=BrainKey || original!=phraseBox.Text)
                throw new OperationCanceledException();
            Busy(run,"Проверяю окно…");
            await Task.Delay(Motion?310:30,token);
            return reply;
        }
        static string ApprovalBody(DeskAction action,string goal,string target,string entered) {
            if(action.Op==Operation.Open) return action.Detail+"\n\n"+goal;
            if(action.Op==Operation.Scan) return action.View.App.Name+"\nПрочитать текст изображения окна средствами Windows? Снимок останется в памяти этого ПК.";
            if(action.Op==Operation.Ask) return action.Argument;
            string detail=action.Detail;
            if(action.MaySubmit && target.Length>0 && !detail.Contains(target)) detail+="\nПоследний выбор  ·  "+target;
            if(action.Op==Operation.Click && entered.Length>0) detail+="\nВведено  ·  «"+entered+"»";
            return detail;
        }
        static string ApprovalNote(DeskAction action) {
            if(action.Op==Operation.Open) return "Локальная модель прочитает видимые элементы этого окна. Esc или «Стоп» прервёт работу.";
            if(action.Op==Operation.Scan) return "Модель получит только подписи. Для нажатия потребуется отдельное разрешение.";
            if(action.MaySubmit) return "Проверь окно, адресата и текст. Это действие может отправить данные.";
            return "Проверь, в какое поле попадёт текст. Он может стать виден другим.";
        }
        static string AuthorizeLabel(DeskAction action) {
            switch(action.Op) {
                case Operation.Open:return "Начать в приложении";
                case Operation.Type:return "Ввести текст";
                case Operation.Scan:return "Прочитать окно";
                case Operation.Ask:return "Продолжить";
                case Operation.Enter:return "Нажать Enter";
                default:return "Разрешить нажатие";
            }
        }
        async void StartFlight(string goal) {
            if(checking || flight!=null || !Model.Neural(BrainKey) || !expanded || page!=Page.Agent) return;
            var run=flight=new Flight();
            ai=run.Stop;
            run.Escape=RegisterHotKey(hwnd,101,0x4000,0x1B);
            var token=run.Stop.Token;
            string key=BrainKey;
            var start=commandTarget;
            run.Step=1;AssistantStatus(null);
            Busy(run,"Ищу приложения…");
            string result="Достигнут предел шагов. Проверь результат в приложении.";
            bool finished=false;
            try {
                var apps=await Task.Run(()=>DesktopActions.Discover(goal,start,token),token);
                DeskApp app=null;
                bool scan=false;
                int waiting=0;
                var performed=new HashSet<string>();
                for(run.Step=1;run.Step<=AgentPlan.Limit;run.Step++) {
                    token.ThrowIfCancellationRequested();
                    Busy(run,app==null?"Выбираю программу…":"Читаю окно…");
                    Scene scene=null;
                    if(app!=null) {
                        scene=await Task.Run(delegate {
                            if(!DesktopActions.Restore(app,token)) throw new InvalidDataException("Сменилось активное окно. Продолжи вручную.");
                            return DesktopActions.Observe(app,scan,token);
                        },token);
                    }
                    token.ThrowIfCancellationRequested();
                    var plan=new AgentPlan(goal,run.Trail,apps,scene);
                    Busy(run,"Выбираю следующий шаг…",Orbi.Mood.Planning);
                    int step=run.Step;
                    var log=new Progress<string>(text=>{
                        if(flight==run && run.Compact && run.Step==step && run.State==Orbi.Mood.Planning) progressTitle.Text=text;
                    });
                    var action=await plan.Next(Brain,key,log,token);
                    token.ThrowIfCancellationRequested();
                    if(action==null) {result="Модель не выбрала допустимый шаг. Уточни задачу.";break;}
                    if(action.Op==Operation.Done) {
                        result=action.Argument;finished=true;break;
                    }
                    if(action.Op==Operation.Wait) {
                        if(++waiting>2) {result="Изменений не видно. Проверь приложение.";break;}
                        Busy(run,"Жду ответа приложения…",Orbi.Mood.Waiting);
                        run.Trail.Add(action.Text);await Task.Delay(900,token);continue;
                    }
                    waiting=0;
                    bool review=action.Review(goal);
                    if(review) {
                        string title=action.Op==Operation.Ask?"Вопрос Орби":"Шаг "+run.Step+"   ·   "+(action.Op==Operation.Open?"Доступ к окну":action.Text);
                        string reply=await Permission(run,title,ApprovalBody(action,goal,run.LastTarget,run.LastInput),ApprovalNote(action),
                            AuthorizeLabel(action),action.Op==Operation.Ask);
                        if(action.Op==Operation.Ask) {
                            run.Trail.Add("Уточнение пользователя: "+AgentPlan.Short(reply,200));
                            goal=planned+"\nУточнение: "+AgentPlan.Short(reply,200);
                            continue;
                        }
                    }
                    if(action.Op==Operation.Scan) {scan=true;run.Trail.Add(action.Text);continue;}
                    string mark=action.Op+"|"+(action.Op==Operation.Open?action.App.Name:scene.App.Name+"|"+scene.Title+"|"+action.Item.Signature+"|"+action.Argument);
                    if(action.Op!=Operation.Up && action.Op!=Operation.Down && !performed.Add(mark)) {
                        result="Модель повторила прежний шаг. Остановился, чтобы не выполнить его дважды.";break;
                    }
                    double began=Now;
                    Busy(run,action.Text,Orbi.Mood.Acting);
                    await Task.Run(delegate {DesktopActions.Act(action,review,goal,token);},token);
                    token.ThrowIfCancellationRequested();
                    if(action.Op==Operation.Open) {
                        app=action.App;scan=false;run.LastTarget=run.LastInput="";
                    }
                    if(action.Op==Operation.Type && !action.Item.Search) run.LastInput=action.Argument;
                    if(action.Op==Operation.Click) run.LastTarget=action.Item.Label;
                    run.Trail.Add(action.Trace);
                    // Share the existing settling delay with the activity indicator.
                    // A fast UI Automation call may finish before a single render.
                    int settle=action.Op==Operation.Open?850:520;
                    int hold=(int)Math.Max(0,350-(Now-began)*1000);
                    if(hold>0) await Task.Delay(hold,token);
                    Busy(run,"Проверяю результат…");
                    await Task.Delay(settle-hold,token);
                }
            } catch(OperationCanceledException) {result="Задача остановлена.";}
            catch(InvalidDataException ex){result=ex.Message;}
            catch(Exception){result="Не могу проверить следующий шаг. Убедись, что модель доступна и окно открыто.";}
            finally {
                if(flight==run) {
                    StopFlight();
                    AssistantStatus(null);
                    if(expanded && page==Page.Agent) {
                        localAction=EditCommand;
                        Review(finished?"Ответ Орби":"Остановлено",result+(run.Trail.Count>0?"\n\nШаги\n"+String.Join("\n",run.Trail):""),
                            finished?"Это оценка модели. Сверь результат с приложением.":"Уже выполненные действия остаются в приложении.",
                            "Готово",finished?Orbi.Mood.Done:Orbi.Mood.Ready);
                        returnButton.Content="К задаче";
                    }
                }
                run.Stop.Dispose();
            }
        }
    }
}
