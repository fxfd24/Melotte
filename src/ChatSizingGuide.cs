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
        Choice SizeChoice(int i,bool suggested) {
            return Pick(chatFormats[i],delegate {
                SetChatDimensions(chatWidths[i],chatHeights[i]);
                Say("Размер окна теперь "+map.ChatW+" × "+map.ChatH+". Текст можно изменить отдельно.",
                    Menu("Размер текста","chatZoom"),Menu("Место на экране","position"));
            },false,true,suggested);
        }
        void ChatSizeGuide(string clean) {
            int recommended=Regex.IsMatch(clean,"шире|широк|расшир|больше|увелич|растян|крупн")?2:
                Regex.IsMatch(clean,"уже|узк|сузь|поменьше|меньше|уменьш")?0:
                Regex.IsMatch(clean,"верн|сбро|как было|стандарт|исходн|обычн")?1:-1;
            var options=new List<Choice>();
            string intro="Сейчас окно "+map.ChatW+" × "+map.ChatH+". ";
            if(recommended>=0) {
                intro+="Выбрать вариант «"+chatFormats[recommended]+"»? ";
                options.Add(SizeChoice(recommended,true));
            }
            for(int i=0;i<3;i++) if(i!=recommended) options.Add(SizeChoice(i,false));
            options.Add(Menu("Размер текста","chatZoom"));
            Say(intro+"Потяни за угол с тремя точками для точной настройки или выбери готовый размер в меню «…».",options.ToArray());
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
