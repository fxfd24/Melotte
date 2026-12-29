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
                UI.Text(body,p.ReadFailed?"Настройки временные. Проверь доступ к файлу.":"Островок",8,0,346,13,p.ReadFailed?amber:UI.Grey,true);
                UI.Panel(body,0,24,360,176,18,card);
                HomeLink(24,Section.Appearance,"grid","Внешний вид",styles[p.Appearance]+" · "+new[]{"85%","100%","115%"}[p.Scale]);
                HomeLink(68,Section.General,"gear","Основные",p.Hover?"Наведение":"Щелчок");
                HomeLink(112,Section.Player,"music","Музыка",MusicLooks[p.MusicLook]);
                HomeLink(156,Section.Performance,"bolt","Режим работы",host.Lite?"Lite":p.Performance==0?"Авто":"Обычный",true);
                UI.Text(body,"Айлби",8,210,340,13,UI.Grey,true);
                UI.Panel(body,0,234,360,176,18,card);
                HomeLink(234,Section.Chat,"chat","Чат и история",p.SaveChats?"На этом ПК":"До выхода");
                HomeLink(278,Section.Models,"pulse","Модели",Model.Display(host.BrainKey));
                HomeLink(322,Section.Skills,"spark","Навыки",p.LearnSkills?"Обучение вкл.":"Обучение выкл.");
                HomeLink(366,Section.Shield,"shield","Защита эфира",host.shield==null?"":host.shield.Paused?"Пауза":"Включена",true);
                UI.Panel(body,0,426,360,88,18,card);
                HomeLink(426,Section.Updates,"drop","Обновления",host.release!=null && host.release.Available?"Есть новая версия":"");
                HomeLink(470,Section.About,"info","Об Атлейре",ReleaseInfo.Version,true);
            }
            void HomeLink(int y,Section destination,string icon,string text,string status,bool last=false,int h=44) {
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
