using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        sealed class Flight {
            public readonly CancellationTokenSource Stop=new CancellationTokenSource();
            public TaskCompletionSource<string> Approval;
            public readonly List<string> Trail=new List<string>();
            public bool Ask,Compact,Escape,Opening,ReadImage,Briefed;
            public AgentOverlay Overlay;
            public void Cancel() {
                Stop.Cancel();ReleaseScreen();
                if(Approval!=null) Approval.TrySetCanceled();
            }
            public void ReleaseScreen() {
                if(Overlay==null) return;
                Overlay.Dispose();Overlay=null;
            }
            public DeskApp Window;
            public WindowPermit Permit;
            public int Step;
            public Orbi.Mood State=Orbi.Mood.Looking;
            public string LastInput="",LastTarget="";
        }
        Flight flight;
        Canvas working;
        TextBlock progressTitle,progressCaption,progressState;
        Orbi workPlanet;
        RingPointer workPointer;
        FrameworkElement workSignal;
        Button workStop;
        readonly MotionClock progressTimer=new MotionClock();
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
            workSignal=UI.Put(working,UI.Icon("pulse",20,Artwork.Ink("#94DCFF")),19,80);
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
                UI.Show(workSignal,flight.Briefed);
                if(flight.Briefed) EndProgress();
                else if(CursorMotion && !checking && IsVisible) {ProgressFrame(0);progressTimer.Start();}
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
            progressCaption.Text="Шаг "+Math.Min(run.Step,AgentPlan.Limit)+" из "+AgentPlan.Limit+(run.Escape?"   ·   Esc для остановки":"   ·   Действия");
            if(!run.Compact) CompactFlight(true);
            else SetProgressFace();
        }
        void CheckScreen() {
            var run=flight;
            if(run==null || run.Overlay==null || run.Overlay.Active) return;
            run.Cancel();
        }
        async Task ShowScreen(Flight run,DeskAction next) {
            var token=run.Stop.Token;
            token.ThrowIfCancellationRequested();
            var app=run.Window;
            if(run.Overlay==null) {
                if(!await Task.Run(()=>DesktopActions.Restore(app,token),token))
                    throw new InvalidDataException("Сменилось активное окно. Действие остановлено.");
                token.ThrowIfCancellationRequested();
                if(flight!=run || !Observing || !workPlanet.IsVisible) throw new OperationCanceledException();
                try {run.Overlay=new AgentOverlay(app.Window,dpi,map.Scale,workPlanet,CursorMotion,token);}
                catch(InvalidOperationException) {throw new InvalidDataException("Не получилось включить указатель. Действие остановлено.");}
            }
            if(next!=null) await run.Overlay.Aim(next);
            else {
                RECT box;
                if(!GetWindowRect(app.Window,out box) || box.Left>=box.Right || box.Top>=box.Bottom)
                    throw new InvalidDataException("Не вижу границы окна.");
                var inside=Rect.Intersect(AgentOverlay.DisplayOf(app.Window),new Rect(new Point(box.Left,box.Top),new Point(box.Right,box.Bottom)));
                if(inside.IsEmpty) throw new InvalidDataException("Окно за пределами экрана.");
                await run.Overlay.Aim(new Point(inside.X+inside.Width*.42,inside.Y+Math.Min(inside.Height*.3,50*dpi)));
            }
        }
        void StopFlight() {
            var run=flight;
            if(run==null) return;
            flight=null;ai=null;
            if(run.Escape) UnregisterHotKey(hwnd,101);
            run.Cancel();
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
            run.ReleaseScreen();
            run.Ask=ask;
            run.Approval=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            CompactFlight(false);
            Review(title,detail,note,button,Orbi.Mood.Review,ask);
            string reply=await run.Approval.Task;
            run.Approval=null;run.Briefed=true;
            if(run.Opening) {run.ReadImage=allowVision.IsChecked==true;run.Opening=false;}
            token.ThrowIfCancellationRequested();
            if(flight!=run || page!=Page.Agent || !expanded || reviewBrain!=BrainKey || original!=phraseBox.Text)
                throw new OperationCanceledException();
            Busy(run,"Проверяю окно…");
            await Task.Delay(Motion?260:40,token);
            for(int i=0;i<60 && Keyboard.IsKeyDown(Key.Return);i++) await Task.Delay(20,token);
            if(Keyboard.IsKeyDown(Key.Return)) throw new InvalidDataException("Отпусти Enter и повтори просьбу.");
            return reply;
        }
        static string ApprovalBody(DeskAction action,string goal,string target,string entered,WindowPermit permit=null) {
            if(permit!=null && permit.Submission(action) && permit.HasDraft) {
                var draft=permit.CheckedDraft(action.View);
                if(draft==null) throw new InvalidDataException("Черновик изменился. Отправка остановлена.");
                string name=permit.Text.Recipient;
                if(name.Length==0) name=action.View.VisibleSelection;
                if(name.Length==0) name=target;
                return action.View.App.Name+"  ·  "+(name.Length>0?name:action.View.Title)+
                    (name.Length>0 && action.View.Title!=name?"\n"+action.View.Title:"")+"\n\n«"+draft.Value+"»";
            }
            if(action.Op==Operation.Open) {
                var message=new TaskText(goal);
                if(message.Addressed) return action.Detail+"\nКому · "+message.Recipient+"\nТекст · «"+message.Payload+"»\n\n"+goal;
                return action.Detail+"\n\n"+goal;
            }
            if(action.Op==Operation.Scan) return action.View.App.Name+"\nПрочитать текст изображения окна средствами Windows? Снимок останется в памяти этого ПК.";
            if(action.Op==Operation.Ask) return action.Argument;
            string detail=action.Detail;
            if(action.MaySubmit && target.Length>0 && !detail.Contains(target)) detail+="\nПоследний выбор  ·  "+target;
            if(action.Op==Operation.Click && entered.Length>0) detail+="\nВведено  ·  «"+entered+"»";
            return detail;
        }
        static string ApprovalNote(DeskAction action,string goal=null) {
            if(action.Op==Operation.Open) return new TaskText(goal).ExactDraft?
                "Орби проверит окно, найдёт адресата и подготовит черновик. Для отправки спросит ещё раз.":
                "Орби сможет читать окно, искать и открывать точные совпадения. Ввод текста потребует подтверждения.";
            if(action.Op==Operation.Scan) return "Модель получит только подписи. Для нажатия потребуется отдельное разрешение.";
            if(action.MaySubmit) return "Проверь окно, адресата и текст. Это действие может отправить данные.";
            return "Проверь, в какое поле попадёт текст. Он может стать виден другим.";
        }
        static string AuthorizeLabel(DeskAction action,string goal=null) {
            switch(action.Op) {
                case Operation.Open:return new TaskText(goal).ExactDraft?"Подготовить":"Начать";
                case Operation.Type:return "Ввести текст";
                case Operation.Scan:return "Прочитать окно";
                case Operation.Ask:return "Продолжить";
                case Operation.Enter:return "Передать Enter";
                default:return "Разрешить нажатие";
            }
        }
        void ManualMessage(TaskText request,string reason) {
            // No clipboard access until a fresh click/Enter. No application
            // action is scheduled on return from this result card.
            string payload=request.Payload;
            localAction=delegate {Clipboard.SetText(payload);};
            Review("Закончи в приложении",reason+"\n\nКому · "+request.Recipient+"\nТекст · «"+payload+"»",
                request.Send?"Скопирую только текст. Проверь чат, вставь сообщение и отправь его самостоятельно.":
                    "Скопирую только текст. Проверь чат и вставь черновик. Отправлять его не буду.",
                "Скопировать",Orbi.Mood.Ready,false,true);
            returnButton.Content="К задаче";
            UI.Name(returnButton,"Вернуться к задаче");
        }
        async void StartFlight(string goal) {
            if(checking || flight!=null || !Model.Neural(BrainKey) || !expanded || page!=Page.Agent) return;
            var intent=new TaskText(goal);
            if(intent.HasSymbol && intent.Negated) {
                AssistantStatus("Не уверен, что ты хочешь сделать. Приложения не открывал.");
                return;
            }
            if(intent.HasSymbol && !intent.ExactDraft && intent.Send) {
                AssistantStatus("Укажи точное название. Например, «Отправь ❤️ в чат „Роман“».");
                return;
            }
            var run=flight=new Flight();
            ai=run.Stop;
            run.Escape=RegisterHotKey(hwnd,101,0x4000,0x1B);
            var token=run.Stop.Token;
            string key=BrainKey;
            var start=commandTarget;
            run.Step=1;AssistantStatus(null);
            Busy(run,"Ищу приложения…");
            string result="Достигнут предел шагов. Проверь результат в приложении.";
            bool finished=false,verified=false;
            string manual=null;
            try {
                var apps=await Task.Run(()=>DesktopActions.Discover(goal,start,token),token);
                DeskApp app=null;
                bool scan=false;
                int waiting=0,unready=0;
                var performed=new HashSet<string>();
                for(run.Step=1;run.Step<=AgentPlan.Limit || run.Permit!=null && run.Permit.Submitted;run.Step++) {
                    token.ThrowIfCancellationRequested();
                    Busy(run,app==null?"Выбираю программу…":"Читаю окно…");
                    Scene scene=null;
                    if(app!=null) {
                        if(run.Overlay==null) await ShowScreen(run,null);
                        scene=await Task.Run(delegate {
                            if(!DesktopActions.Restore(app,token)) throw new InvalidDataException("Сменилось активное окно. Продолжи вручную.");
                            return DesktopActions.Observe(app,scan,token,run.ReadImage);
                        },token);
                    }
                    token.ThrowIfCancellationRequested();
                    if(scene!=null && scene.Visual) scan=true;
                    if(run.Permit!=null && run.Permit.Submitted) {
                        // A single attempt is final, even when the result is ambiguous.
                        finished=verified=run.Permit.DraftCleared(scene);
                        result=finished?"Поле сообщения очистилось. Проверь статус отправки в приложении.":
                            "Проверь результат в приложении. Повторно отправлять не буду.";
                        break;
                    }
                    if(run.Permit!=null && run.Permit.HasDraft && run.Permit.Text.ExactDraft) {
                        if(run.Permit.CheckedDraft(scene)==null) {
                            result="Не удалось сверить введённый текст и адресата. Проверь черновик в приложении.";break;
                        }
                        if(!run.Permit.Text.Send) {
                            finished=verified=true;result="Черновик готов. Текст совпадает с твоей просьбой.";break;
                        }
                    }
                    if(run.Permit!=null) {
                        var reason=run.Permit.ManualReason(scene);
                        if(reason!=null) {
                            // Lists and text editors can appear after the title changes.
                            // Observe twice more before handing back an incomplete window.
                            if(++unready<=2 && run.Step<AgentPlan.Limit) {
                                Busy(run,"Жду поле сообщения…",Orbi.Mood.Waiting);
                                await Task.Delay(490,token);
                                continue;
                            }
                            manual=reason;break;
                        }
                        unready=0;
                    }
                    var plan=new AgentPlan(goal,run.Trail,apps,scene,run.Permit);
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
                    bool submit=run.Permit!=null && run.Permit.Submission(action) && run.Permit.HasDraft;
                    if(run.Permit!=null && action.Item!=null) run.Permit.CheckStep(action,goal);
                    bool review=action.Review(goal,run.Permit);
                    if(review) {
                        bool field=run.Permit!=null && run.Permit.ConfirmField(action);
                        if((submit || field) && run.Overlay!=null && run.Overlay.Active) {
                            Busy(run,field?"Показываю поле…":"Проверяю перед отправкой…",Orbi.Mood.Looking);
                            await run.Overlay.Aim(action,false);
                        }
                        run.Opening=action.Op==Operation.Open;
                        string title=action.Op==Operation.Ask?"Вопрос Орби":"Шаг "+run.Step+"   ·   "+(action.Op==Operation.Open?"Доступ к окну":action.Text);
                        if(submit) title="Отправить сообщение?";
                        if(field) title="Ввести в это поле?";
                        string reply=await Permission(run,title,ApprovalBody(action,goal,run.LastTarget,run.LastInput,run.Permit),
                            field?"У поля нет подписи. Проверь поле, которое показал Орби. Отправка потребует отдельного решения.":
                            submit?(action.Op==Operation.Enter?"Проверь адресата и текст. Орби нажмёт Enter в этом поле один раз.":
                                "Проверь адресата и текст. Орби нажмёт «Отправить» один раз."):ApprovalNote(action,goal),
                            submit?"Отправить":AuthorizeLabel(action,goal),action.Op==Operation.Ask);
                        if(action.Op==Operation.Ask) {
                            if(run.Permit!=null && run.Permit.HasDraft) {
                                result="Черновик остался в приложении. Проверь текст перед новой задачей.";break;
                            }
                            run.Trail.Add("Уточнение пользователя: "+AgentPlan.Short(reply,200));
                            if(intent.ExactDraft) {
                                // A follow-up must never turn a constrained message
                                // into an unrestricted task or authorize a different recipient.
                                if(new TaskText(reply).Negated) {result="Задача остановлена.";break;}
                            } else goal=planned+"\nУточнение: "+AgentPlan.Short(reply,200);
                            if(app!=null) run.Permit=new WindowPermit(app,goal,run.Permit.Vision,false);
                            continue;
                        }
                    }
                    if(action.Op==Operation.Scan) {run.Permit.AllowVision();scan=true;run.Trail.Add(action.Text);continue;}
                    string mark=action.Op+"|"+(action.Op==Operation.Open?action.App.Name:scene.App.Name+"|"+scene.Title+"|"+action.Item.Signature+"|"+action.Argument);
                    if(action.Op!=Operation.Up && action.Op!=Operation.Down && !performed.Add(mark)) {
                        result="Модель повторила прежний шаг. Остановился, чтобы не выполнить его дважды.";break;
                    }
                    double began=Now;
                    Busy(run,action.Text,Orbi.Mood.Acting);
                    if(action.Item!=null) await ShowScreen(run,action);
                    await Task.Run(delegate {DesktopActions.Act(action,review,goal,token,run.Permit);},token);
                    token.ThrowIfCancellationRequested();
                    if(action.Op==Operation.Open) {
                        app=action.App;run.Window=app;scan=false;run.LastTarget=run.LastInput="";
                        run.Permit=new WindowPermit(app,goal,run.ReadImage);
                        await ShowScreen(run,null);
                    } else run.Permit.Record(action);
                    if(action.Op==Operation.Type && !action.Item.Search) run.LastInput=action.Argument;
                    if(action.Op==Operation.Click) run.LastTarget=action.Item.Label;
                    run.Trail.Add(action.Trace);
                    // Share the existing settling delay with the activity indicator.
                    // A fast UI Automation call may finish before a single render.
                    int settle=action.Op==Operation.Open?(int)Math.Max(100,850-(Now-began)*1000):420;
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
                    run.ReleaseScreen();
                    if(IsVisible && expanded && page==Page.Agent && run.Window!=null &&
                        GetForegroundWindow()==run.Window.Window) Activate();
                    bool handBack=manual!=null && !token.IsCancellationRequested;
                    StopFlight();
                    AssistantStatus(null);
                    if(expanded && page==Page.Agent) {
                        if(handBack) ManualMessage(intent,manual);
                        else {
                            localAction=EditCommand;
                            Review(finished?"Ответ Орби":"Остановлено",result+(run.Trail.Count>0?"\n\nШаги\n"+String.Join("\n",run.Trail):""),
                                verified?"Окно приложения осталось открытым.":finished?"Это оценка модели. Сверь результат с приложением.":
                                    "Уже выполненные действия остаются в приложении.",
                                "Готово",finished?Orbi.Mood.Done:Orbi.Mood.Ready,false,true);
                            returnButton.Content="К задаче";
                        }
                    }
                }
                run.Stop.Dispose();
            }
        }
    }
}
