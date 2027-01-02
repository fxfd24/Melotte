using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Orbit {
    internal static partial class DesktopActions {
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int WindowStyle(IntPtr handle,int index);
        [DllImport("user32.dll",EntryPoint="GetWindow")] static extern IntPtr WindowRelation(IntPtr handle,uint command);
        // A regular app can draw its own title bar and publish no caption at
        // all. Never infer a name from arbitrary child UI or from that title.
        static bool TaskWindow(IntPtr window) {
            const int tool=0x80,noActivate=0x08000000,appWindow=0x40000,caption=0x00c00000;
            int extended=WindowStyle(window,-20);
            if((extended&(tool|noActivate))!=0) return false;
            if(GetWindowTextLength(window)>0) return true;
            if((extended&appWindow)==0 && ((WindowStyle(window,-16)&caption)!=caption ||
                WindowRelation(window,4)!=IntPtr.Zero)) return false; // GW_OWNER
            Frame box;
            return IsIconic(window) || GetWindowRect(window,out box) && box.Right-box.Left>=100 && box.Bottom-box.Top>=60;
        }
        // This is a hint, never a permission. In particular a popup class or the
        // island itself cannot replace the last application during activation.
        internal static IntPtr RootHint(IntPtr window) {
            if(window==IntPtr.Zero || OurWindow(window)) return IntPtr.Zero;
            var root=GetAncestor(window,2);
            return root==IntPtr.Zero || root==GetShellWindow() || OurWindow(root) ||
                !IsWindowVisible(root) || !IsWindowEnabled(root) || !TaskWindow(root) || Cloaked(root)?IntPtr.Zero:root;
        }
        internal static DeskApp[] ForPicker(IEnumerable<DeskApp> options,IntPtr current) {
            // Use the real process label rather than a shortcut, command or a model response.
            return options.Where(a=>a!=null && a.Window!=IntPtr.Zero && a.Pid!=0 && a.Started!=0 &&
                a.Process==a.Name && Usable(a.Process) && a.Path==null && a.Package==null)
                .GroupBy(a=>a.Window).Select(g=>g.First())
                .OrderByDescending(a=>a.Window==current).Take(100).ToArray();
        }
        internal static DeskApp ForegroundHint(IntPtr candidate) {
            var root=RootHint(candidate);
            if(root==IntPtr.Zero) return null;
            var info=Inspect(root,true);
            return info==null || !Usable(info.App)?null:Bound(info,root);
        }
        internal static List<DeskApp> RunningWindows(IntPtr current,CancellationToken cancel,uint limitToProcess=0) {
            var options=new List<DeskApp>();
            EnumWindows(delegate(IntPtr window,IntPtr unused) {
                if(cancel.IsCancellationRequested) return false;
                uint pid;
                if(limitToProcess!=0 && (GetWindowThreadProcessId(window,out pid)==0 || pid!=limitToProcess)) return true;
                var info=Inspect(window,true);
                if(info!=null && Usable(info.App) && !Cloaked(window)) options.Add(Bound(info,current));
                return options.Count<160;
            },IntPtr.Zero);
            cancel.ThrowIfCancellationRequested();
            return options;
        }
        internal static DeskApp[] ChooseWindows(IntPtr current,CancellationToken cancel) {
            return ForPicker(RunningWindows(current,cancel),current);
        }
        internal static bool StillAvailable(DeskApp app) {
            return app!=null && app.Window!=IntPtr.Zero && Matches(app,Inspect(app.Window,true),0);
        }
    }

    partial class Island {
        Button changeWindow;
        Canvas chooseArea;
        int choiceRevision;

        void RememberBeforeFocus(IntPtr candidate) {
            if(checking || flight!=null || candidate==IntPtr.Zero || candidate==hwnd ||
                DesktopActions.OurWindow(candidate)) return;
            // An inaccessible foreground must clear the old hint. Do not
            // silently fall back to an application used earlier in the day.
            previousWindow=DesktopActions.ForegroundHint(candidate);
        }
        IntPtr PreviousHandle() {
            return DesktopActions.StillAvailable(previousWindow)?previousWindow.Window:IntPtr.Zero;
        }
        void MakeWindowChoice() {
            changeWindow=UI.Button(reviewPage,221,56,139,36,"Другое окно","Выбрать другое окно",ChooseWindow,UI.Soft);
            chooseArea=UI.Box(reviewPage,0,101,360,264);
            UI.Show(changeWindow,false);UI.Show(chooseArea,false);
        }
        bool CanChoose(Flight run) {
            return run!=null && run==flight && run.Opening && !run.Compact && run.Permit==null &&
                run.Approval!=null && !run.Approval.Task.IsCompleted && run.Proposal!=null &&
                run.Proposal.Op==Operation.Open && !run.Stop.IsCancellationRequested;
        }
        void HideWindowChoice() {
            choiceRevision++;
            if(chooseArea==null) return;
            chooseArea.Children.Clear();
            UI.Show(chooseArea,false);UI.Show(changeWindow,false);UI.Show(draftPanel,true);
        }
        async void ChooseWindow() {
            var run=flight;
            if(!CanChoose(run)) return;
            int request=++choiceRevision;
            var token=run.Stop.Token;
            var hint=PreviousHandle();
            DrawWindowList(run,null,"Ищу открытые окна…");
            try {
                var windows=await Task.Run(()=>DesktopActions.ChooseWindows(hint,token),token);
                if(request!=choiceRevision || !CanChoose(run) || !run.Choosing) return;
                DrawWindowList(run,windows,windows.Length==0?
                    "Нет доступных окон. Открой приложение и обнови список. Системные и защищённые окна скрыты.":
                    "Выбери программу. Содержимое окна станет доступно только после твоего подтверждения.");
            } catch(OperationCanceledException) {
            } catch {
                if(request==choiceRevision && CanChoose(run) && run.Choosing)
                    DrawWindowList(run,new DeskApp[0],"Не удалось обновить список. Открой приложение и попробуй ещё раз.");
            }
        }
        void DrawWindowList(Flight run,DeskApp[] options,string note) {
            run.Choosing=true;
            applyPlan.IsEnabled=false;
            UI.Show(applyPlan,false);UI.Show(chooseArea,true);
            UI.Show(sightNote,false);UI.Show(sightChoice,false);
            UI.Show(draftPanel,false);UI.Show(preview,false);UI.Show(changeWindow,true);
            reviewTitle.Text="Выбери окно";
            reviewStatus.Text="Доступ ещё не выдан";
            changeWindow.Content="Обновить";
            changeWindow.IsEnabled=options!=null;
            UI.Name(changeWindow,"Обновить список окон");
            chooseArea.Children.Clear();
            UI.Text(chooseArea,note,5,0,350,13,UI.Grey).TextWrapping=TextWrapping.Wrap;
            int rows=options==null?0:options.Length;
            double height=Math.Min(205,rows*51);
            chooseArea.Height=56+height;
            var list=UI.Box(null,0,0,338,rows*51);
            list.VerticalAlignment=VerticalAlignment.Top;
            var scroll=UI.Put(chooseArea,new ScrollViewer {Width=360,Height=height,Content=list,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},0,56);
            UI.Name(scroll,"Открытые приложения");
            if(options!=null) {
                int i=0;
                foreach(var option in options) {
                    var item=option;
                    string suffix=item.Current?"Было открыто":options.Count(a=>a.Name==item.Name)>1?
                        "Окно "+(options.Take(i).Count(a=>a.Name==item.Name)+1):"";
                    var row=UI.Box(null,0,0,312,43);
                    UI.Text(row,item.Name,3,11,suffix==""?271:178,15,UI.White,true).TextTrimming=TextTrimming.CharacterEllipsis;
                    UI.Text(row,suffix,186,12,100,12.5,UI.Grey,false,TextAlignment.Right);
                    UI.Text(row,"›",289,3,20,24,Accent,false,TextAlignment.Right);
                    UI.Button(list,0,i++*51,338,45,row,item.Name+" "+suffix,delegate {
                        if(!CanChoose(run) || !run.Choosing) return;
                        if(!DesktopActions.StillAvailable(item)) {ChooseWindow();return;}
                        ProposeWindow(run,item,suffix);
                    },UI.Well,15);
                }
            }
            Canvas.SetTop(returnButton,172+height);
            returnButton.Width=360;reviewPage.Height=237+height;
            if(expanded && page==Page.Agent) Retarget();
            if(!checking && IsActive && options!=null) {
                if(list.Children.Count!=0) ((Button)list.Children[0]).Focus();
                else changeWindow.Focus();
            }
        }
        void ProposeWindow(Flight run,DeskApp item,string suffix) {
            if(!CanChoose(run) || !run.Choosing || item==null) return;
            run.Choosing=false;
            run.Proposal.App=item;
            run.Proposal.ResolvedName=true;
            var open=run.Proposal;
            string detail=ApprovalBody(open,run.ProposalGoal,"","");
            if(suffix.Length>0 && detail.StartsWith(open.Detail,StringComparison.Ordinal))
                detail=item.Name+"  ·  "+suffix+detail.Substring(open.Detail.Length);
            Review("Доступ к окну",detail,ApprovalNote(open,run.ProposalGoal),AuthorizeLabel(open,run.ProposalGoal),Orbi.Mood.Review);
        }
    }
}
