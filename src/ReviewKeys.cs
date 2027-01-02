using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Orbit {
    partial class Island {
        TextBlock sightNote;
        Button sightChoice;
        string openingLabel;
        int decision;
        bool OfferVision {
            get {
                if(flight==null || !flight.Opening) return false;
                var task=new TaskText(flight.ProposalGoal);
                return task.Fields==null && task.RequestedTab=="" &&
                    (flight.Proposal==null || !flight.Proposal.OpensOnly(flight.ProposalGoal));
            }
        }

        void MakeReviewKeys() {
            MakeWindowChoice();
            sightNote=UI.Text(reviewPage,"",5,0,239,13.2,UI.White);
            sightNote.TextWrapping=TextWrapping.Wrap;
            sightChoice=UI.Button(reviewPage,245,0,115,34,"","",delegate {
                if(!OfferVision || !applyPlan.IsEnabled) return;
                flight.WithoutImage=!flight.WithoutImage;
                UpdateSightLine();
            });
            sightChoice.FontSize=12.8;
            sightChoice.ToolTip=null;
            UI.Show(sightNote,false);UI.Show(sightChoice,false);
            KeyboardNavigation.SetTabNavigation(reviewPage,KeyboardNavigationMode.Cycle);
            // IsDefault also exposes the primary action to accessibility clients.
            // The preview handler below owns Return so that a held key cannot approve a new step.
            applyPlan.IsDefault=true;
            System.Windows.Automation.AutomationProperties.SetAcceleratorKey(applyPlan,"Enter");
            System.Windows.Automation.AutomationProperties.SetAcceleratorKey(returnButton,"Esc");
        }

        void UpdateSightLine() {
            bool off=flight.WithoutImage;
            bool download=!off && flight.Sight==WindowSight.Download;
            sightNote.Text=off?"Только элементы Windows\nБез снимков и загрузок":
                download?"Снимок окна только на ПК\nЗрение · 641 МиБ с Hugging Face":
                flight.Sight==WindowSight.Picture?"Снимок только этого окна\nАйлби увидит его на этом ПК":
                "Распознаю текст на снимке\nэтого окна средствами Windows";
            sightChoice.Content=off?"Со снимком":"Без снимка";
            UI.Name(sightChoice,off?"Разрешить снимок этого окна после подтверждения":"Продолжить без снимка окна и загрузок");
            ApplyLabel(download?"Скачать и начать":openingLabel);
        }

        void SetReviewLayout(string label,bool ask,bool compact) {
            // Keep the approved window visible when the user checks a step.
            // Preserve a scrollable text area for a long goal or message.
            bool vision=OfferVision;
            HideWindowChoice();
            bool choose=flight!=null && flight.Opening && flight.Permit==null && flight.Proposal!=null;
            reviewTitle.Width=choose?213:352;
            UI.Show(changeWindow,choose);
            UI.Show(applyPlan,true);
            returnButton.Width=111;
            changeWindow.IsEnabled=true;changeWindow.Content="Другое окно";
            UI.Name(changeWindow,"Выбрать другое окно");
            UI.Show(reviewSky,!compact);
            UI.Show(sightNote,vision);UI.Show(sightChoice,vision);
            reviewTitle.Height=Double.NaN;reviewTitle.MaxHeight=52;
            Canvas.SetTop(reviewTitle,compact?59:185);
            reviewTitle.Measure(new Size(352,Double.PositiveInfinity));
            double content=compact?(reviewTitle.DesiredSize.Height<=29?97:117):243;
            Canvas.SetTop(draftPanel,content);
            // Measure explicit lines and wrapping at the real editor width.
            // A plain character count clips a short multi-paragraph request.
            draftBox.Measure(new Size(354,Double.PositiveInfinity));
            draftPanel.Height=compact?Math.Min(209,Math.Max(93,Math.Ceiling(draftBox.DesiredSize.Height)+11)):182;
            double note=content+draftPanel.Height+11;
            Canvas.SetTop(preview,note);preview.Height=compact?62:85;
            Canvas.SetTop(clarifyPanel,note);
            Canvas.SetTop(sightNote,note+65);
            Canvas.SetTop(sightChoice,note+66);
            double buttons=compact?note+(vision?115:ask?70:74):531;
            Canvas.SetTop(returnButton,buttons);Canvas.SetTop(applyPlan,buttons);
            reviewPage.Height=compact?buttons+66:AssistantTall;
            openingLabel=label;
            if(vision) UpdateSightLine();else ApplyLabel(label);
        }
        void ApplyLabel(string label) {
            UI.Name(applyPlan,label.Length>0?label:"Обработка");
            var contentRow=UI.Box(null,0,0,214,32);
            contentRow.IsHitTestVisible=false;
            UI.Text(contentRow,label,0,5,157,14.4,UI.Dark,true,TextAlignment.Center);
            UI.Panel(contentRow,161,3,51,26,8,Artwork.Ink("#21071528"));
            UI.Text(contentRow,"Enter",161,7,51,12,UI.Dark,true,TextAlignment.Center);
            applyPlan.Content=contentRow;
        }

        void FocusReview(bool ask) {
            int id=++decision;
            if(ask) clarification.Clear();
            if(checking || !IsVisible || hwnd==IntPtr.Zero) return;
            var owner=flight;
            var foreground=GetForegroundWindow();
            // The previous foreground can be the window just inspected. Never
            // take focus back if the user moved to a different application.
            if(foreground!=hwnd && !DesktopActions.OurWindow(foreground) &&
                (owner==null || owner.Window==null || owner.Window.Window!=foreground)) return;
            if(!IsActive) Activate();
            Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate {
                if(id!=decision || owner!=flight || !IsActive || !expanded || page!=Page.Agent ||
                    !reviewPage.IsVisible || Observing || !applyPlan.IsEnabled) return;
                if(ask) clarification.Focus();else applyPlan.Focus();
            }));
        }

        static bool FreshReturn(bool repeat,ModifierKeys mods,bool active,bool enabled) {
            return !repeat && mods==ModifierKeys.None && active && enabled;
        }
        bool ReviewKey(KeyEventArgs e) {
            if((e.Key==Key.System?e.SystemKey:e.Key)!=Key.Return || !expanded || page!=Page.Agent) return false;
            if(Observing) {e.Handled=true;return true;}
            if(reviewPage.Visibility!=Visibility.Visible) return false;
            if(flight!=null && flight.Choosing) {
                if(!e.IsRepeat && IsActive && Keyboard.Modifiers==ModifierKeys.None &&
                    Keyboard.FocusedElement is Button && Keyboard.FocusedElement!=applyPlan) return false;
                e.Handled=true;return true;
            }
            if(!FreshReturn(e.IsRepeat,Keyboard.Modifiers,IsActive,applyPlan.IsEnabled)) {
                e.Handled=true;return true;
            }
            // Respect keyboard navigation to Back, Stop and Close.
            var other=Keyboard.FocusedElement as Button;
            if(other!=null && other!=applyPlan && reviewPage.IsAncestorOf(other)) return false;
            e.Handled=true;
            RunPlan();
            return true;
        }
    }
}
