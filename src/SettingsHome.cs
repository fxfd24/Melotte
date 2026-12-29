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
                UI.Panel(body,0,24,360,188,18,card);
                HomeLink(24,Section.Appearance,"grid","Внешний вид",styles[p.Appearance]+" · "+new[]{"85%","100%","115%"}[p.Scale]);
                HomeLink(71,Section.General,"gear","Основные",p.Hover?"Наведение":"Щелчок");
                HomeLink(118,Section.Player,"music","Музыка",MusicLooks[p.MusicLook]);
                HomeLink(165,Section.Performance,"bolt","Режим работы",host.Lite?"Lite":p.Performance==0?"Авто":"Обычный",true);
                UI.Text(body,"Айлби",8,228,340,13,UI.Grey,true);
                UI.Panel(body,0,252,360,141,18,card);
                HomeLink(252,Section.Models,"pulse","Модели",Model.Display(host.BrainKey));
                HomeLink(299,Section.Skills,"spark","Навыки",p.LearnSkills?"Обучение вкл.":"Обучение выкл.");
                HomeLink(346,Section.Shield,"shield","Защита эфира",host.shield==null?"":host.shield.Paused?"Пауза":"Включена",true);
                UI.Panel(body,0,413,360,94,18,card);
                HomeLink(413,Section.Updates,"drop","Обновления",host.release!=null && host.release.Available?"Есть новая версия":"");
                HomeLink(460,Section.About,"info","Об Атлейре",ReleaseInfo.Version,true);
            }
            void HomeLink(int y,Section destination,string icon,string text,string status,bool last=false) {
                var cell=UI.Box(null,0,0,360,47);cell.IsHitTestVisible=false;
                UI.Put(cell,UI.Icon(icon,19,cyan),15,14);
                UI.Text(cell,text,47,12,158,15.2,UI.White,true);
                UI.Text(cell,status,192,14,129,13,UI.Grey,false,TextAlignment.Right);
                var arrow=UI.Put(cell,UI.Icon("down",15,UI.Dim),332,16);
                arrow.RenderTransform=new RotateTransform(-90,7.5,7.5);
                if(!last) UI.Panel(cell,47,46,294,1,0,line);
                UI.Button(body,0,y,360,47,cell,text+(status.Length==0?"":" · "+status),delegate {Page(destination);},UI.Clear,14);
            }
        }
    }
}
