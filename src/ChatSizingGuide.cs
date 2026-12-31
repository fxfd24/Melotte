using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Orbit {
    partial class Island {
        Choice CenterButton() {
            return ChangeButton("В центр экрана",delegate {
                DockAt(.5,false);prefs.Floating=true;prefs.FloatX=prefs.FloatY=.5;
            },"Теперь я по центру экрана.",true);
        }
        void ChatSizeGuide(string clean) {
            Say("Потяни за угол с точками. Я запомню новый размер чата. Если передумаешь, нажми Esc, пока держишь угол.",
                Menu("Размер текста","chatZoom"),Menu("Положение островка","position"));
        }
        Choice TextChoice(int value,string label,bool suggested) {
            return Pick(label,delegate {
                ZoomChat(value);
                Say("Текст чата теперь "+prefs.ChatZoom+"%. Размер самого островка остался прежним.",
                    Menu("Размер окна","chatSize"),Menu("Размер текста","chatZoom"));
            },false,true,suggested);
        }
        void ChatTextGuide(string clean) {
            var match=Regex.Match(clean,@"\b(80|90|1[0-6]0)\b");
            int n=prefs.ChatZoom;
            int wanted=match.Success?Int32.Parse(match.Value):
                Regex.IsMatch(clean,"верн|сбро|обычн|исходн")?100:
                Regex.IsMatch(clean,"уменьш|мельче|меньше")?n-10:
                Regex.IsMatch(clean,"увелич|крупн|больше|мелк")?n+10:0;
            var options=new List<Choice>();
            bool offer=wanted>=80 && wanted<=160 && n!=wanted;
            string intro="Сейчас текст "+n+"%. ";
            if(offer) {
                intro+="Поставить "+wanted+"%? ";
                options.Add(TextChoice(wanted,wanted+"%",true));
            }
            if(n<160 && wanted!=n+10) options.Add(TextChoice(n+10,"Крупнее",false));
            if(n>80 && wanted!=n-10) options.Add(TextChoice(n-10,"Мельче",false));
            if(n!=100 && wanted!=100) options.Add(TextChoice(100,"Вернуть 100%",false));
            options.Add(Menu("Размер окна","chatSize"));
            Say(intro+"Зажми Ctrl и крути колесо мыши над чатом. Можно выбрать от 80 до 160% с шагом 10%. Ctrl + 0 вернёт 100%.",options.ToArray());
        }
    }
}
