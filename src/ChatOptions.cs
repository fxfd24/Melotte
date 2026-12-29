using System;
using System.Windows;
using System.Windows.Controls;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            bool confirmHistory;
            string storageError;

            void ChatPage() {
                Heading("Чат и история",null);
                var p=host.prefs;
                UI.Panel(body,0,0,360,104,17,card);
                UI.Text(body,"Размер окна",15,13,170,15,UI.White,true);
                UI.Text(body,host.map.ChatW+" × "+host.map.ChatH,190,14,154,14,UI.Grey,false,TextAlignment.Right);
                int selected=Array.FindIndex(chatWidths,w=>w==p.ChatWidth);
                if(selected>=0 && chatHeights[selected]!=p.ChatHeight) selected=-1;
                Segment(body,9,48,342,"Размер чата",chatFormats,selected,delegate(int i) {
                    host.SetChatDimensions(chatWidths[i],chatHeights[i]);Page(Section.Chat,false);
                },!confirmHistory,true);

                UI.Panel(body,0,116,360,128,17,card);
                UI.Text(body,"Размер текста",15,135,156,15,UI.White,true);
                var less=UI.Symbol(body,187,127,37,"minus","Уменьшить текст",null,UI.White,line,16);
                var reset=Btn(body,228,127,67,p.ChatZoom+"%",null,false,cyan,37);
                UI.Name(reset,"Вернуть размер текста 100%");
                var more=UI.Symbol(body,299,127,37,"plus","Увеличить текст",null,UI.White,line,16);
                var sample=UI.Text(body,"Так выглядит ответ Айлби",10,184,340,host.MessageSize,UI.White,false,TextAlignment.Center);
                Action<int> zoom=delegate(int value) {
                    host.ZoomChat(value);
                    reset.Content=p.ChatZoom+"%";sample.FontSize=host.MessageSize;
                    Canvas.SetTop(sample,201-Math.Round(host.MessageSize*.7));
                    less.IsEnabled=!confirmHistory && p.ChatZoom>80;more.IsEnabled=!confirmHistory && p.ChatZoom<160;
                    reset.IsEnabled=!confirmHistory;
                };
                less.Click+=delegate{zoom(p.ChatZoom-10);};
                reset.Click+=delegate{zoom(100);};
                more.Click+=delegate{zoom(p.ChatZoom+10);};
                zoom(p.ChatZoom);
                HistoryCard();
            }
            void HistoryCard() {
                var p=host.prefs;
                bool erase=p.SaveChats || host.ChatBook.Broken;
                var panel=UI.Box(body,0,256,360,confirmHistory?254:198);
                UI.Panel(panel,0,0,360,panel.Height,17,card);
                if(confirmHistory) {
                    UI.Text(panel,erase?"Удалить сохранённые чаты?":"Сохранять историю?",15,13,331,15.5,UI.White,true);
                    Paragraph(panel,15,45,331,84,host.StorageQuestion,14);
                    // A second click at the previous button's position can only cancel.
                    var cancel=Btn(panel,14,139,332,"Отмена",delegate{DismissHistory();},false,null,43);
                    if(!host.checking && IsVisible) cancel.Focus();
                    Btn(panel,14,194,332,erase?"Удалить с ПК":"Да, сохранять",delegate{
                        if(gone || active!=Section.Chat || !confirmHistory || erase!=(host.prefs.SaveChats || host.ChatBook.Broken)) return;
                        confirmHistory=false;
                        storageError=host.ApplyChatStorage(erase);
                        Page(active,false);
                    },!erase,erase?amber:null,43);
                    return;
                }
                UI.Text(panel,"История",15,13,120,15,UI.White,true);
                UI.Text(panel,host.ChatBook.Broken?"Ошибка чтения":p.SaveChats?"На этом ПК":"До выхода",
                    136,14,208,14,host.ChatBook.Broken?amber:cyan,true,TextAlignment.Right);
                string info=p.ReadFailed?"Нет доступа к настройкам. Сохранение отключено.":host.ChatBook.Broken?
                    "Не удалось открыть историю. Проверь доступ к файлу чатов и перезапусти Атлейру.":p.SaveChats?
                    "Переписка хранится в твоём профиле Windows. Черновики исчезнут при выходе.":
                    "Разговоры и черновики исчезнут, когда ты закроешь Атлейру.";
                Paragraph(panel,15,46,330,81,storageError??info,14,storageError==null?UI.Grey:amber);
                Btn(panel,14,139,332,erase?"Отключить и удалить с ПК":"Сохранять чаты на ПК",delegate {
                    confirmHistory=true;storageError=null;Page(active,false);
                },false,erase?amber:cyan,43).IsEnabled=!p.ReadFailed;
                var link=UI.Button(body,0,465,360,45,"Открыть историю","Открыть историю чатов",delegate {
                    host.SettingsChat();host.ShowHistory(true);
                },UI.Soft,15);
                link.FontSize=14;
            }
            bool DismissHistory() {
                if(!confirmHistory || active!=Section.Chat) return false;
                confirmHistory=false;Page(active,false);FocusHeader();return true;
            }
        }
    }
}
