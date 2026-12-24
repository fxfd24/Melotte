using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        readonly bool forcedLite,smallDevice;
        bool Lite {get{return forcedLite || prefs.Performance==1 || prefs.Performance==0 && smallDevice;}}
        string BrainKey {get{return Lite && prefs.Brain!="rules"?"mini":prefs.Brain;}}
        string ModeLabel {get{return (Lite?"Orbit Lite    ":"Orbit    ")+ReleaseInfo.Version;}}
        void ChoosePerformance(int choice) {
            if(forcedLite || choice<0 || choice>2) return;
            bool old=Lite;
            prefs.Performance=choice;
            Save();
            if(old==Lite) return;
            if(Lite) {
                if(modelDownload!=null) modelDownload.Cancel();
                if(writing!=null) writing.Cancel();
                if(ai!=null) ai.Cancel();
                if(brain!=null) brain.Stop();
                meterTick.Stop();
                if(animating) {
                    animating=false;CompositionTarget.Rendering-=RenderFrame;Settle();
                }
            }
            Title=Lite?"Orbit Lite":"Orbit";
            night=Artwork.Night(Lite?1:3);
            Book.BreakChain();
            MakeContent();Retarget();
        }
        sealed partial class Center {
            readonly TextBlock modeLabel;
            void PerformancePage() {
                Heading("Режим работы",host.Lite?"Сейчас работает Orbit Lite. Меньше фоновой нагрузки, все расчёты на этом ПК.":
                    "Сейчас работает обычный Orbit. Изменения применяются сразу.");
                var labels=new[]{"Автоматически","Lite","Обычный"};
                var details=new[]{
                    "Включать Lite, если доступно меньше 6 ГБ оперативной памяти или у процессора не больше двух логических ядер.",
                    "Один поток для расчётов, меньше обновлений экрана, статичный Орби. Доступны Mini, команды Windows и таблицы.",
                    "Анимации, индикатор звука и до четырёх потоков для расчётов. Для управления окнами можно выбрать большую модель."
                };
                for(int i=0;i<3;i++) {
                    int n=i;
                    bool on=host.forcedLite?i==1:host.prefs.Performance==i;
                    var row=Card(body,42+115*i,105,on?Artwork.Ink("#153439"):card);
                    UI.Put(row,UI.Icon(i==0?"pulse":i==1?"bolt":"spark",21,on?cyan:UI.Grey),17,18);
                    UI.Text(row,labels[i],52,13,340,17,UI.White,true);
                    Paragraph(row,52,40,405,60,details[i],14);
                    var b=Btn(row,477,32,144,on?"Выбран":"Выбрать",delegate {
                        if(sheetTask!=null) {MessageBox.Show(this,"Дождись завершения работы с книгой или останови её.","Таблицы");return;}
                        if(host.forcedLite) return;
                        if(sheetBook!=null && !sheetBook.Demo && (n==1 || n==0 && host.smallDevice)!=sheetBook.Lite &&
                            !Confirm("При смене режима закроется предпросмотр книги. Сохрани копию во вкладке «Таблицы», если нужен результат. Продолжить?","Смена режима")) return;
                        if(host.Lite && (n==2 || n==0 && !host.smallDevice) && Model.Neural(host.prefs.Brain) &&
                            !Confirm("После перехода снова будет доступна выбранная ранее модель для приложений. Продолжить?","Вернуть модель?")) return;
                        host.ChoosePerformance(n);
                        modeLabel.Text=host.ModeLabel;
                        if(sheetBook!=null && host.Lite!=sheetBook.Lite) ResetTables();
                        Page(Section.Performance,false);
                    },!on && !host.forcedLite,on?green:null,40);
                    b.IsEnabled=!on && !host.forcedLite;
                }
                var strip=Card(body,403,144);
                UI.Text(strip,host.forcedLite?"Запущен Orbit Lite":"Работает без видеокарты",18,16,600,17,UI.White,true);
                Paragraph(strip,18,47,600,60,host.forcedLite?
                    (Release.LightEdition?"Для больших моделей нужна полная версия. Настройки и навыки сохранятся при переходе.":"Для смены режима перезапусти Orbit без параметра --lite."):
                    "На слабых ПК начни с таблиц. Расчёт, проверка и сохранение копии .xlsx работают без Excel, интернета и дополнительных моделей.",14);
                if(Release.LightEdition) Btn(strip,17,96,206,"Полная версия",delegate{Link(Release.Home);},false,cyan,34);
                else Btn(strip,17,96,206,"Открыть таблицы",delegate{Page(Section.Tables);},false,cyan,34);
            }
        }
    }
}
