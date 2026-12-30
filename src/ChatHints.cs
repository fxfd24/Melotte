using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Orbit {
    // Only reviewed, local guides belong here. CheckChatHints exercises every
    // entry through its real button. History and model output never add entries.
    sealed class ChatHint {
        public readonly string Topic,Icon,Label;
        public readonly bool Full;
        ChatHint(string topic,string icon,string label,bool full=false) {
            Topic=topic;Icon=icon;Label=label;Full=full;
        }
        public static readonly ChatHint[] Ready={
            new ChatHint("setup","spark","Настрой всё под меня"),
            new ChatHint("music","music","Как сменить вид плеера?"),
            new ChatHint("weather","cloud","Покажи погоду в островке"),
            new ChatHint("position","pointer","Как переместить островок?"),
            new ChatHint("colour","spark","Измени цвет островка"),
            new ChatHint("scale","grid","Настрой масштаб островка"),
            new ChatHint("design","timer","Скрой часы на островке"),
            new ChatHint("history","history","Настрой историю чатов"),
            new ChatHint("voice","mic","Настрой диктовку"),
            new ChatHint("chatSize","chat","Как расширить чат?"),
            new ChatHint("lag","pulse","Почему компьютер тормозит?"),
            new ChatHint("creative","cube","Посоветуй софт для 3D"),
            new ChatHint("updates","drop","Настрой обновления"),
            new ChatHint("phone","device","Подключи телефон"),
            new ChatHint("later","history","Продолжить позже"),
            new ChatHint("look","spark","Поделись оформлением"),
            new ChatHint("group","pc","Собрать фото"),
            new ChatHint("models","pc","Подбери модель для ПК",true),
            new ChatHint("motion","bolt","Настрой анимации",true)
        };
    }

    sealed class HintDeck {
        internal const int Rows=3;
        internal readonly ChatHint[] Visible=new ChatHint[Rows];
        internal readonly bool Lite;
        readonly Random random;
        readonly List<ChatHint> left=new List<ChatHint>();
        ChatHint[] start;
        int row;
        internal HintDeck(bool lite,Random source) {
            Lite=lite;random=source;Refresh();
        }
        // Finish a bag before repeating an entry. At a refill also exclude
        // every card still visible at the start of this operation.
        ChatHint Draw(ChatHint[] previous) {
            if(left.Count==0) left.AddRange(ChatHint.Ready.Where(h=>!Lite || !h.Full));
            var candidates=left.Where(h=>!previous.Contains(h) && !Visible.Contains(h)).ToArray();
            var choice=candidates[random.Next(candidates.Length)];
            left.Remove(choice);
            return choice;
        }
        internal void Refresh() {
            var previous=(ChatHint[])Visible.Clone();
            for(int i=0;i<Rows;i++) Visible[i]=Draw(previous);
            row=0;
        }
        internal int Next {get{return row;}}
        internal void Advance() {
            // A refill during a three-row fade must not immediately put
            // the outgoing first suggestion back into the second row.
            if(row==0) start=(ChatHint[])Visible.Clone();
            Visible[row]=Draw(start);row=(row+1)%Rows;
        }
    }

    partial class Island {
        const double HintSeconds=7;
        HintDeck hintDeck;
        Button otherHints,fadingHint;
        double nextHint;
        static Brush mintHint {get{return UI.Tone("#89E9C0","#006036");}}

        void BuildHints() {
            CancelHintFade();
            if(hintDeck==null || hintDeck.Lite!=Lite)
                hintDeck=new HintDeck(Lite,checking?new Random(73):new Random());
            tips.Clear();
            otherHints=UI.Symbol(welcome,0,0,36,"reset","Другие подсказки",RefreshHints,UI.Grey);
            for(int i=0;i<HintDeck.Rows;i++) {
                var button=UI.Button(welcome,0,0,360,50,null,"",null,cardGlass,16);
                tips.Add(button);
                button.Click+=delegate {UseHint(button);};
                button.MouseEnter+=delegate {HoldHints();};
                button.GotKeyboardFocus+=delegate {HoldHints();};
                PaintHint(i);
            }
            nextHint=Now+HintSeconds;
        }
        void ShowHints() {
            bool show=!touring && !actionMode;
            UI.Show(otherHints,show);
            foreach(var b in tips) UI.Show(b,show);
        }
        void PaintHint(int i) {
            var hint=hintDeck.Visible[i];
            var face=UI.Box(null,0,0,360,50);
            face.IsHitTestVisible=false;
            UI.Put(face,UI.Icon(hint.Icon,21,i==0?Accent:i==1?guideInk:mintHint),14,14);
            UI.Text(face,hint.Label,48,13,270,15.2,UI.White,true);
            UI.Put(face,UI.Icon("arrow",17,UI.Grey),326,16);
            tips[i].Content=face;
            UI.Name(tips[i],hint.Label);
        }
        bool CanUseHints {
            get {return IsChat && !historyOpen && !menuShown && !touring && !dialog && !actionMode &&
                welcome.Visibility==Visibility.Visible && chatGeneration==null && ai==null && flight==null &&
                !speech.Busy && downloading==null && !pendingCity && ChatBook.Current.Messages.Count==0 && choices.Count==0;}
        }
        void UseHint(Button b) {
            int index=tips.IndexOf(b);
            if(index<0 || !CanUseHints) return;
            HoldHints();
            var hint=hintDeck.Visible[index];
            string clean=Mini.Clean(hint.Label);
            // Dispatch only to this built-in guide. A same-named learned
            // shortcut must not turn a suggestion into an executable task.
            if(GuideTopic(hint.Label,clean)!=hint.Topic) return;
            Guide(hint.Label,clean,true);
            phraseBox.Focus();
        }
        void RefreshHints() {
            if(!CanUseHints) return;
            HoldHints();
            hintDeck.Refresh();
            for(int i=0;i<tips.Count;i++) PaintHint(i);
            LayoutWelcome(chatArea.Width,chatArea.Height);
        }
        void HoldHints() {
            CancelHintFade();nextHint=Now+HintSeconds;
        }
        void CancelHintFade() {
            if(fadingHint==null) return;
            var old=fadingHint;fadingHint=null;
            old.BeginAnimation(OpacityProperty,null);
        }
        bool HintsIdle {
            get {return CanUseHints && phraseBox.Text.Length==0 && !movingWindow && !menuOpen &&
                !otherHints.IsMouseOver && !welcome.IsKeyboardFocusWithin &&
                !tips.Any(b=>b.IsMouseOver || b.IsPressed || b.IsMouseCaptured);}
        }
        void TickHints(double now,bool animate) {
            if(!animate || !HintsIdle) {
                CancelHintFade();nextHint=now+HintSeconds;return;
            }
            if(fadingHint!=null || now<nextHint) return;
            var old=fadingHint=tips[hintDeck.Next];
            var fade=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(160));
            fade.Completed+=delegate {
                if(old!=fadingHint) return;
                FinishHintFade(Motion && IsVisible);
            };
            old.BeginAnimation(OpacityProperty,fade);
        }
        void FinishHintFade(bool animate) {
            var old=fadingHint;
            HoldHints();
            if(old==null || !animate || !HintsIdle) return;
            int index=hintDeck.Next;
            hintDeck.Advance();PaintHint(index);
            LayoutWelcome(chatArea.Width,chatArea.Height);
            old.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(210)){
                FillBehavior=FillBehavior.Stop
            });
        }
    }
}
