using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        readonly bool forcedLite,smallDevice;
        bool Lite {get{return forcedLite || prefs.Performance==1 || prefs.Performance==0 && smallDevice;}}
        string BrainKey {get{return Lite && prefs.Brain!="rules"?"mini":prefs.Brain;}}
        string ModeLabel {get{return (Lite?"Atleyra Lite    ":"Atleyra    ")+ReleaseInfo.Version;}}
        void ChoosePerformance(int choice) {
            if(forcedLite || choice<0 || choice>2) return;
            bool old=Lite;
            prefs.Performance=choice;
            Save();
            if(old==Lite) return;
            ClearChoices();actionMode=false;
            if(Lite) {
                StopReply();
                if(modelDownload!=null) modelDownload.Cancel();
                if(writing!=null) writing.Cancel();
                if(ai!=null) ai.Cancel();
                if(brain!=null) brain.Stop();
                meterTick.Stop();
                if(animating) {
                    animating=false;CompositionTarget.Rendering-=RenderFrame;Settle();
                }
            }
            Title=Lite?"Atleyra Lite":"Atleyra";
            night=Artwork.Night(Lite?1:3);
            Book.BreakChain();
            MakeContent();Retarget();
        }
        sealed partial class Center {
            void PerformancePage() {
                Heading("Режим работы",host.Lite?"Сейчас работает Атлейра Lite":"Сейчас работает обычная Атлейра");
                var labels=new[]{"Автоматически","Lite","Обычный"};
                var details=new[]{
                    "Включать Lite, если меньше 6 ГБ памяти или у процессора не больше двух ядер.",
                    "Меньше фоновой нагрузки. Мини и команды Windows работают без загрузок.",
                    "Анимации, индикатор звука и каталог моделей для чата и работы в окнах."
                };
                for(int i=0;i<3;i++) {
                    int n=i;
                    bool on=host.forcedLite?i==1:host.prefs.Performance==i;
                    var row=UI.Box(null,0,0,360,104);row.IsHitTestVisible=false;
                    UI.Put(row,UI.Icon(i==0?"pulse":i==1?"bolt":"spark",20,on?cyan:UI.Grey),14,14);
                    UI.Text(row,labels[i],46,12,250,16,on?cyan:UI.White,true);
                    if(on) UI.Put(row,UI.Icon("check",18,cyan),321,14);
                    Paragraph(row,15,44,330,55,details[i],14);
                    var b=UI.Button(body,0,36+i*113,360,104,row,labels[i]+(on?" · выбрано":""),delegate {
                        if(host.forcedLite || on) return;
                        if(host.Lite && (n==2 || n==0 && !host.smallDevice) && Model.Neural(host.prefs.Brain) &&
                            !Confirm("После перехода снова будет доступна выбранная ранее модель для приложений. Продолжить?","Вернуть модель?")) return;
                        host.ChoosePerformance(n);Page(Section.Performance,false);
                    },on?UI.Tone("#153039","#CCEDEB"):card,17);
                    b.IsEnabled=on || !host.forcedLite;
                }
                Paragraph(body,6,386,348,77,host.forcedLite?
                    (Release.LightEdition?"Для больших моделей нужна полная версия. Настройки и навыки сохранятся.":"Для смены режима перезапусти Атлейру без параметра --lite."):
                    "Встроенная Мини работает без видеокарты. Для свободного диалога выбери локальную модель.",14);
                if(Release.LightEdition) Btn(body,0,466,360,"Полная версия ↗",delegate{Link(Release.Home);},false,cyan,42);
                else Btn(body,0,466,360,"Выбрать модель",delegate{Page(Section.Models);},false,cyan,42);
            }
        }
    }
}
