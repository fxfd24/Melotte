using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace Orbit {
    partial class Island {
        // Only a question authored in this turn can become a draft. The link
        // is not a conversational choice, so "yes" stays in the conversation.
        string handoff;
        static bool CanOfferTask(string prompt) {
            if(prompt.Length>900) return false;
            string text=Mini.Clean(prompt);
            return Regex.IsMatch(text,@"\b(можешь|сможешь|умеешь|поможешь|помоги|помочь|способен|сумеешь|получится)\b") &&
                Regex.IsMatch(text,@"\b(нажать|ввести|заполнить|заполнять|найти в|открыть|перенести|скопировать|вставить|переключить|прокрутить|отправить)\b") &&
                Regex.IsMatch(text,@"\b(в|из|на|окн\w*|программ\w*|приложени\w*|файл\w*|таблиц\w*|документ\w*|данные|поле|форму|кнопк\w*|письм\w*|сообщени\w*)\b") &&
                !Regex.IsMatch(text,@"\b(не (?:надо|нужно|хочу|открывай|запускай)|только (?:объясни|расскажи|ответь)|без действий)\b");
        }
        void SuggestHandoff(string prompt) {
            if(!actionMode && CanOfferTask(prompt)) handoff=prompt;
        }
        void DismissHandoff() {
            if(handoff==null) return;
            handoff=null;ChatPaint(false);
        }
        bool MayPrepareTask(string prompt) {
            if(phraseBox.Text.Length==0 || phraseBox.Text.Trim()==prompt) return true;
            AssistantStatus("В поле уже есть текст. Освободи его перед переносом вопроса.");
            phraseBox.Focus();return false;
        }
        void PaintHandoff() {
            if(handoff==null || !Model.Neural(BrainKey) || actionMode) return;
            string prompt=handoff;
            int request=turn;
            var thread=ChatBook.Current;
            string model=BrainKey;
            var row=UI.Box(null,0,0,237,37);row.HorizontalAlignment=HorizontalAlignment.Left;
            var link=UI.Button(row,0,0,237,37,"Перенести в «Действия»   ↗","Подставить свой вопрос в «Действия» для проверки",delegate {
                if(handoff!=prompt || turn!=request || thread!=ChatBook.Current || model!=BrainKey ||
                    chatGeneration!=null || ai!=null || speech.Busy || historyOpen || !IsChat || actionMode) return;
                if(!MayPrepareTask(prompt)) return;
                DismissHandoff();PrepareTask(prompt);
            },UI.Clear,10);
            link.HorizontalAlignment=HorizontalAlignment.Left;
            link.Foreground=Accent;link.FontSize=14;
            link.ToolTip="Перенести исходный вопрос в поле ввода. Программы пока не откроются.";
            conversation.Children.Add(row);
        }
    }
}
