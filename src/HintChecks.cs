using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Orbit {
    partial class Island {
        void CheckHintDeck(bool lite) {
            var pool=ChatHint.Ready.Where(h=>!lite || !h.Full).ToArray();
            Assert(pool.Length>=2*HintDeck.Rows && pool.Select(h=>h.Topic).Distinct().Count()==pool.Length &&
                pool.Select(h=>h.Label).Distinct().Count()==pool.Length,"Enough unique tested hints");
            var deck=new HintDeck(lite,new Random(541));
            var refreshing=new HintDeck(lite,new Random(130));
            for(int rotation=0;rotation<100;rotation++) {
                var previous=refreshing.Visible.ToArray();
                for(int row=0;row<HintDeck.Rows;row++) {
                    refreshing.Advance();
                    Assert(previous.Except(refreshing.Visible).Count()==row+1,"No reappearing hints across a refill");
                }
            }
            var cycle=new HashSet<ChatHint>();
            var sizes=new Random(987);
            for(int i=0;i<1200;i++) {
                var old=deck.Visible.ToArray();
                bool all=i==0 || sizes.Next(5)==0;
                int next=deck.Next;
                if(i!=0) {if(all) deck.Refresh();else deck.Advance();}
                Assert(deck.Visible.Distinct().Count()==HintDeck.Rows &&
                    (i==0 || deck.Visible.Except(old).Count()==(all?HintDeck.Rows:1)),"Rotating visible hints");
                for(int j=0;j<HintDeck.Rows;j++) if(all || j==next) {
                    var item=deck.Visible[j];
                    Assert(pool.Contains(item) && cycle.Add(item),"No repeats before all available hints are dealt");
                    if(cycle.Count==pool.Length) cycle.Clear();
                }
            }
        }
        void CheckChatHints() {
            CheckHintDeck(false);CheckHintDeck(true);
            var brainBefore=prefs.Brain;
            OpenPanel(Page.Agent);EditCommand();NewChat();
            var old=hintDeck.Visible.ToArray();
            Assert(HintsIdle,"Fresh welcome is ready");
            Snapshot("starter-set-a");
            otherHints.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!hintDeck.Visible.Intersect(old).Any() && ChatBook.Current.Messages.Count==0,
                "Other hints changes all three without asking a question");
            Snapshot("starter-set-b");
            old=hintDeck.Visible.ToArray();
            NewChat();
            Assert(!hintDeck.Visible.Intersect(old).Any(),"New chat gets a new set");
            old=hintDeck.Visible.ToArray();
            ClosePanel();OpenPanel(Page.Agent);
            Assert(!hintDeck.Visible.Intersect(old).Any(),"Reopening a blank chat offers different examples");
            old=hintDeck.Visible.ToArray();
            TickHints(nextHint+1,false);
            Assert(fadingHint==null && hintDeck.Visible.SequenceEqual(old),"No automatic changes on a static screen");
            TickHints(nextHint-.25,true);
            Assert(fadingHint==null,"Read time before first fade");
            TickHints(nextHint+.25,true);
            Assert(fadingHint==tips[0],"Only the first free row starts fading");
            HoldHints();FinishHintFade(true);
            Assert(fadingHint==null && hintDeck.Visible.SequenceEqual(old) && tips[0].Opacity==1,
                "Taking focus cancels an in-flight transition");
            TickHints(nextHint+.25,true);
            phraseBox.Text="Черновик";
            FinishHintFade(true);TickHints(nextHint+1,true);
            Assert(!HintsIdle && fadingHint==null && hintDeck.Visible.SequenceEqual(old),"Typing stops the change");
            phraseBox.Clear();ToggleChatMenu();TickHints(nextHint+.25,true);
            Assert(fadingHint==null,"Menu holds hints");CloseChatMenu(false);
            ShowHistory(true);TickHints(nextHint+.25,true);
            Assert(fadingHint==null,"History holds hints");ShowHistory(false);
            StartTour(false);TickHints(nextHint+.25,true);
            Assert(fadingHint==null && otherHints.Visibility!=Visibility.Visible,"No hints under tour");EndTour();
            for(int j=0;j<HintDeck.Rows;j++) {
                TickHints(nextHint+.25,true);FinishHintFade(true);
                Assert(old[j]!=hintDeck.Visible[j] && old.Except(hintDeck.Visible).Count()==j+1,"One card at a time");
                tips[j].BeginAnimation(OpacityProperty,null);
            }
            Assert(ChatBook.Current.Messages.Count==0 && !actionMode && flight==null,"Hints have no side effects");
            actionMode=true;ChatStatus(null);tips[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!HintsIdle && tips.All(t=>t.Visibility!=Visibility.Visible) && ChatBook.Current.Messages.Count==0,
                "No starter commands during a PC task");
            actionMode=false;ChatStatus(null);
            var modes=Lite?new[]{"mini","rules"}:new[]{"mini","rules","Qwen3.5-4B"};
            foreach(string mode in modes) {
                prefs.Brain=mode;
                var tested=new HashSet<ChatHint>();
                int wanted=ChatHint.Ready.Count(h=>!Lite || !h.Full);
                for(int n=0;n<wanted*3 && tested.Count<wanted;n++) {
                    NewChat();
                    int i=Array.FindIndex(hintDeck.Visible,h=>!tested.Contains(h));
                    if(i<0) continue;
                    var item=hintDeck.Visible[i];tested.Add(item);
                    var button=tips[i];
                    var face=(Canvas)button.Content;
                    var label=(TextBlock)face.Children[1];
                    Assert(AutomationProperties.GetName(button)==item.Label && label.Text==item.Label,
                        "Visible and accessible text agree");
                    var measured=new TextBlock {Text=label.Text,FontFamily=label.FontFamily,
                        FontWeight=label.FontWeight,FontSize=14};
                    measured.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
                    Assert(measured.DesiredSize.Width<=WindowMap.MinWidth-34-84,"Narrow hint: "+item.Label);
                    string clean=Mini.Clean(item.Label);
                    Assert(GuideTopic(item.Label,clean)==item.Topic && RelevantToOrbit(item.Topic,clean),
                        "Hint available through chat: "+item.Label);
                    phraseBox.Text="Неотправленный текст";phraseBox.Select(0,3);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var messages=ChatBook.Current.Messages;
                    Assert(messages.Count==2 && messages.First().User && messages.First().Text==item.Label &&
                        !messages.Last().User && choices.Count>0 && !touring && !actionMode && !InSettings &&
                        ai==null && flight==null && chatGeneration==null && downloading==null && !speech.Busy &&
                        phraseBox.Text=="Неотправленный текст" && phraseBox.SelectedText=="Нео","Guide only: "+item.Label+" / "+mode);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(messages.Count==2 && !HintsIdle,"No stale second activation");
                    phraseBox.Clear();
                }
                Assert(tested.Count==wanted,"Every reviewed button clicked in "+mode);
            }
            prefs.Brain=brainBefore;NewChat();
        }
    }
}
