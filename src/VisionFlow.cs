using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Orbit {
    partial class Island {
        // The first window card is the only setup step. The signed-in desktop,
        // unrelated windows and chat itself are never a source of screenshots.
        async Task EnsureSight(Flight run,string key) {
            var stop=run.Stop.Token;
            stop.ThrowIfCancellationRequested();
            var store=Models;
            if(key!=VisionModel.Key || !run.ShowPicture || !run.ReadImage || run.WithoutImage || checking ||
                run.Permit==null || !run.Permit.Picture || run.Overlay==null || !run.Overlay.Active)
                throw new InvalidDataException("Проверь доступ к окну.");
            if(store.CanShowWindow(key)) return;
            if(run.Sight!=WindowSight.Download || modelDownload!=null)
                throw new InvalidDataException("Зрение сейчас недоступно. Запусти задачу без снимка.");
            Busy(run,"Загружаю зрение…",Orbi.Mood.Planning);
            var progress=new Progress<string>(text=>{
                if(flight==run && run.Compact && run.State==Orbi.Mood.Planning && modelDownload!=null)
                    progressTitle.Text=text;
            });
            using(var owner=CancellationTokenSource.CreateLinkedTokenSource(stop)) {
                modelDownload=owner;
                try {
                    await Task.Run(delegate {store.InstallProjector(progress,owner.Token);},owner.Token);
                    owner.Token.ThrowIfCancellationRequested();
                } catch(OperationCanceledException) {throw;}
                catch(InvalidDataException) {throw;}
                catch(Exception) {
                    stop.ThrowIfCancellationRequested();
                    throw new InvalidDataException("Не получилось скачать зрение. Проверь интернет или выбери «Без снимка».");
                } finally {
                    if(modelDownload==owner) modelDownload=null;
                }
            }
            stop.ThrowIfCancellationRequested();
            if(flight!=run || !Observing || !expanded || page!=Page.Agent || BrainKey!=key ||
                original!=phraseBox.Text || !store.CanShowWindow(key) || !run.Permit.Picture ||
                run.Overlay==null || !run.Overlay.Active) throw new OperationCanceledException();
        }

        async Task<DeskAction> PointToControl(Flight run,Scene view,ControlView control,string goal,string key) {
            var stop=run.Stop.Token;
            var fresh=await Task.Run(()=>DesktopActions.Observe(view.App,false,stop),stop);
            stop.ThrowIfCancellationRequested();
            var pending=new DeskAction {Item=control,View=view};
            var item=DesktopActions.Validate(pending,fresh);
            if(flight!=run || BrainKey!=key || run.Overlay==null || !run.Overlay.Active)
                throw new OperationCanceledException();
            if(PictureRequest.NamedControl(run.Permit,fresh,goal)!=item ||
                !AgentOverlay.DisplayOf(view.App.Window).Contains(item.Box))
                throw new InvalidDataException("Положение кнопки изменилось. Ничего не нажимал.");
            Busy(run,"Показываю на экране…");
            await run.Overlay.Aim(new Point(item.Box.Left+item.Box.Width/2,item.Box.Top+item.Box.Height/2));
            await Task.Delay(2200,stop);
            return new DeskAction {Op=Operation.Done,Observed=true,
                Argument="Показал «"+item.Name+"». Ничего не нажимал."};
        }

        // Always start from the granted live instance. The second local check
        // does not generate another prediction and cannot change the point.
        async Task<DeskAction> FindInWindow(Flight run,Scene view,DeskApp[] apps,string goal,string key,IProgress<string> progress) {
            var stop=run.Stop.Token;
            var permit=run.Permit;
            run.Looked=true;
            // A native hit or a canceled task should not fetch an optional
            // module. Finish any authorized download before capturing pixels.
            await EnsureSight(run,key);
            Busy(run,"Рассматриваю окно…",Orbi.Mood.Planning);
            using(var first=await Task.Run(()=>DesktopActions.ApprovedPicture(view,permit,goal,key,stop),stop)) {
                stop.ThrowIfCancellationRequested();
                var point=await Brain.Locate(first.Picture,key,progress,stop);
                stop.ThrowIfCancellationRequested();
                if(point==null || point.Missing)
                    return new DeskAction {Op=Operation.Stop,Argument="Не смог уверенно найти нужное место. Ничего не нажимал."};
                Busy(run,"Сверяю с окном…");
                using(var second=await Task.Run(()=>DesktopActions.ApprovedPicture(view,permit,goal,key,stop),stop)) {
                    stop.ThrowIfCancellationRequested();
                    if(flight!=run || BrainKey!=key || run.Overlay==null || !run.Overlay.Active)
                        throw new OperationCanceledException();
                    var current=second.Picture;
                    if(!first.Picture.Unchanged(current,point))
                        throw new InvalidDataException("Область окна изменилась. Ничего не нажимал.");
                    var at=point.At(current.Bounds);
                    if(!current.View.Bounds.Contains(at) || !AgentOverlay.DisplayOf(view.App.Window).Contains(at))
                        throw new InvalidDataException("Не вижу цель целиком. Ничего не нажимал.");
                    var available=new AgentPlan(goal,run.Trail,apps,current.View,permit);
                    var button=PictureRequest.Resolve(permit,current.View,goal,at,available);
                    if(button==null && PictureRequest.Indicate(permit.Text)) {
                        var hint=current.Hint(point,stop).At(current.Bounds);
                        if(current.View.Bounds.Contains(hint) && AgentOverlay.DisplayOf(view.App.Window).Contains(hint)) at=hint;
                    }
                    current.Validate(key);
                    Busy(run,button==null?"Показываю на экране…":"Сверь кнопку…");
                    await run.Overlay.Aim(at);
                    await Task.Delay(button==null?2200:650,stop);
                    current.Validate(key);
                    if(button!=null) {button.ReviewedSpot=first.Picture.Reviewed;return button;}
                    bool show=PictureRequest.Indicate(permit.Text);
                    return new DeskAction {Op=show?Operation.Done:Operation.Stop,Observed=show,
                        Argument=show?"Показал предполагаемое место указателем. Ничего не нажимал.":
                            "Показал возможную цель. Не смог подтвердить кнопку в Windows, поэтому ничего не нажимал."};
                }
            }
        }
    }
}
