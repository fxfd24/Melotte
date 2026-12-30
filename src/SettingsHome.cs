using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit {
    partial class Island {
        sealed partial class Center {
            void HomePage() {
                Heading("Настройки",null);
                var p=host.prefs;
                string[] styles={"Айлби","Погода","Часы"};
                HomeAction(0,Section.Phone,"device","Телефон");
                HomeAction(184,Section.Tools,"grid","Виджеты");
                UI.Text(body,p.ReadFailed?"Настройки временные":"Островок",8,56,346,13,p.ReadFailed?amber:UI.Grey,true);
                UI.Panel(body,0,76,360,180,18,card);
                HomeLink(76,Section.Appearance,"grid","Внешний вид",styles[p.Appearance]+" · "+new[]{"85%","100%","115%"}[p.Scale],false,36);
                HomeLink(112,Section.Startup,"power","При запуске",host.StartupSummary(),false,36);
                HomeLink(148,Section.General,"gear","Основные",p.Hover?"Наведение":"Щелчок",false,36);
                HomeLink(184,Section.Player,"music","Музыка",MusicLooks[p.MusicLook],false,36);
                HomeLink(220,Section.Performance,"bolt","Режим работы",host.Lite?"Lite":p.Performance==0?"Авто":"Обычный",true,36);
                UI.Text(body,"Айлби",8,258,340,13,UI.Grey,true);
                UI.Panel(body,0,280,360,144,18,card);
                HomeLink(280,Section.Chat,"chat","Чат и история",p.SaveChats?"На этом ПК":"До выхода",false,36);
                HomeLink(316,Section.Models,"pulse","Модели",Model.Display(host.BrainKey),false,36);
                HomeLink(352,Section.Skills,"spark","Навыки",p.LearnSkills?"Обучение вкл.":"Обучение выкл.",false,36);
                HomeLink(388,Section.Shield,"shield","Защита эфира",host.shield==null?"":host.shield.Paused?"Пауза":"Включена",true,36);
                UI.Panel(body,0,436,360,78,18,card);
                HomeLink(436,Section.Updates,"drop","Обновления",host.release!=null && host.release.Available?"Есть новая версия":"");
                HomeLink(475,Section.About,"info","Об Атлейре",ReleaseInfo.Version,true);
            }
            void HomeAction(int x,Section target,string icon,string name) {
                var view=UI.Box(null,0,0,172,48);
                UI.Put(view,UI.Icon(icon,20,cyan),20,14);
                UI.Text(view,name,51,12,119,16,UI.White,true);
                UI.Button(body,x,0,176,48,view,name,delegate {Page(target);},UI.Tone("#1B2734","#E3EAF9"),16);
            }
            void HomeLink(int y,Section destination,string icon,string text,string status,bool last=false,int h=39) {
                var cell=UI.Box(null,0,0,360,h);cell.IsHitTestVisible=false;
                UI.Put(cell,UI.Icon(icon,19,cyan),15,(h-19)/2.0);
                UI.Text(cell,text,47,(h-22)/2.0,158,15.2,UI.White,true);
                UI.Text(cell,status,192,(h-18)/2.0,129,13,UI.Grey,false,TextAlignment.Right);
                var arrow=UI.Put(cell,UI.Icon("down",15,UI.Dim),332,(h-15)/2.0);
                arrow.RenderTransform=new RotateTransform(-90,7.5,7.5);
                if(!last) UI.Panel(cell,47,h-1,294,1,0,line);
                UI.Button(body,0,y,360,h,cell,text+(status.Length==0?"":" · "+status),delegate {Page(destination);},UI.Clear,14);
            }
        }
    }
}
