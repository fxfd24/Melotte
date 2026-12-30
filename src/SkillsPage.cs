using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            Skill editing;
            internal void RefreshSkills() {
                if(gone || active!=Section.Skills) return;
                double y=skillsList==null?0:skillsList.VerticalOffset;
                Page(Section.Skills,false);
                if(skillsList!=null) skillsList.ScrollToVerticalOffset(y);
            }
            void SkillsPage() {
                Heading("Навыки","Повторяй привычные действия. Запускай их по имени после подтверждения.");
                var book=host.Book;
                bool on=host.prefs.LearnSkills;
                var top=Card(body,40,130,on?UI.Tone("#153035","#D5ECEC"):card);
                UI.Put(top,UI.Icon("spark",25,on?cyan:UI.Grey),17,18);
                UI.Text(top,on?"Обучение включено":"Учиться на повторах",53,17,400,18,UI.White,true);
                Btn(top,502,13,121,on?"Отключить":"Включить",delegate{
                    if(on && host.writing!=null) host.writing.Cancel();
                    book.BreakChain();
                    host.prefs.LearnSkills=!on;host.Save();RefreshSkills();
                },!on);
                Paragraph(top,18,57,602,69,"После трёх повторов Айлби запомнит таймер, громкость или запуск Блокнота, Калькулятора и Проводника. Фразы из чата, диктовка и личные файлы в навыки не входят.",14);
                UI.Text(body,"Мои навыки   ·   "+book.Items.Count,4,191,336,19,UI.White,true);
                if(book.Items.Count>0) {
                    var items=new StackPanel();
                    foreach(var skill in book.Items) {
                        var s=skill;
                        bool edit=editing==s;
                        var row=UI.Box(null,0,0,640,123);items.Children.Add(row);
                        UI.Panel(row,0,0,640,114,17,card);
                        var header=UI.Text(row,s.Name,17,12,430,17,s.Enabled?UI.White:UI.Grey,true);
                        header.ToolTip=s.Name;header.IsHitTestVisible=true;
                        UI.Text(row,s.Detail,17,40,605,14,UI.Grey);
                        if(edit) {
                            UI.Show(header,false);
                            var input=UI.Put(row,new TextBox {Text=s.Name,FontSize=15,Width=432,Height=30,MaxLength=40,
                                Foreground=UI.White,Background=line,CaretBrush=cyan,BorderThickness=new Thickness(0),
                                Padding=new Thickness(6,4,6,0)},14,8);
                            UI.Name(input,"Название навыка");
                            Action save=delegate {
                                if(!book.Name(s,input.Text,false)) {
                                    host.SettingsNotice("Выбери другое имя от 2 до 40 знаков. Подойдут буквы, цифры, дефис, пробел и %.","Имя навыка");return;
                                }
                                editing=null;RefreshSkills();
                            };
                            input.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter){e.Handled=true;save();}};
                            Btn(row,465,9,107,"Сохранить",save,true,null,31);
                            UI.Symbol(row,588,8,33,"close","Отмена",delegate{editing=null;RefreshSkills();},UI.Grey);
                            input.Loaded+=delegate{input.Focus();input.SelectAll();};
                        } else {
                            Btn(row,468,9,154,"Переименовать",delegate{editing=s;RefreshSkills();},false,UI.Grey,30);
                        }
                        if(s.PC && !Model.PC(host.BrainKey)) Btn(row,14,68,155,"Выбрать режим",delegate{Page(Section.Models);},false,amber);
                        else Btn(row,14,68,139,"Показать план",delegate{
                            if(!String.IsNullOrWhiteSpace(host.phraseBox.Text) && !Confirm("Заменить текущий черновик названием навыка?","Показать план?")) return;
                            host.SettingsChat();
                            host.phraseBox.Text="Навык "+s.Name;host.Plan(host.phraseBox.Text,false);
                        },true).IsEnabled=s.Enabled && !edit;
                        Btn(row,179,68,125,s.Enabled?"Отключить":"Включить",delegate{
                            s.Enabled=!s.Enabled;book.Save();RefreshSkills();
                        },false,s.Enabled?UI.Grey:cyan);
                        UI.Text(row,s.ByModel?"Имя от модели":s.PC?"Режим ПК":"Островок",322,76,151,14,UI.Dim);
                        Btn(row,509,68,113,"Удалить",delegate{
                            if(!Confirm("Удалить навык «"+s.Name+"»?","Удалить навык?")) return;
                            book.Forget(s);editing=null;RefreshSkills();host.AssistantStatus(null);
                        },false,amber);
                    }
                    skillsList=List(body,items,233,260);
                } else {
                    skillsList=null;
                    var hint=Card(body,237,229);
                    UI.Text(hint,"Как создать первый навык",20,18,590,19,UI.White,true);
                    Paragraph(hint,21,59,594,66,"Включи обучение. Поставь громкость на 20% и запусти таймер на 25 минут. Повтори эту пару три раза. Между шагами оставляй не больше двух минут.");
                    UI.Panel(hint,18,136,604,72,16,UI.Tone("#202C38","#DBE6F4"));
                    UI.Put(hint,UI.Icon("spark",27,cyan),36,158);
                    UI.Text(hint,"Фокус на 25 минут",79,146,449,16,UI.White,true);
                    UI.Text(hint,"Громкость 20%    ·    Таймер на 25 мин",79,173,490,14,UI.Grey);
                    UI.Text(hint,"Пример",516,159,91,14,cyan);
                }
                string pending=book.Patterns>0?"Ожидают повтора   ·   "+book.Patterns+"\n":"";
                Paragraph(body,4,512,439,54,book.Error?"Ошибка памяти. Проверь доступ к папке OrbitIsland.":pending+"Память навыков защищена учётной записью Windows.",14,book.Error?amber:UI.Grey);
                Btn(body,465,516,175,"Очистить память",delegate{
                    if(!Confirm("Все навыки и счётчики повторов будут удалены, обучение выключится. Продолжить?","Очистить память?")) return;
                    if(host.writing!=null) host.writing.Cancel();
                    host.prefs.LearnSkills=false;host.Save();book.Clear();editing=null;RefreshSkills();host.AssistantStatus(null);
                },false,amber);
            }
        }
    }
}
