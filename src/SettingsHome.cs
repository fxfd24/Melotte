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
                UI.Text(body,p.ReadFailed?"Настройки временные":"Островок",8,60,346,13,UI.Grey,true);
                UI.Panel(body,0,83,360,156,18,card);
                HomeLink(83,Section.Appearance,"grid","Внешний вид",styles[p.Appearance]+" · "+new[]{"85%","100%","115%"}[p.Scale]);
                HomeLink(122,Section.Startup,"power","При запуске",host.StartupSummary());
                HomeLink(161,Section.General,"gear","Основные",p.Hover?"Наведение":"Щелчок");
                HomeLink(200,Section.Player,"music","Музыка",MusicLooks[p.MusicLook],true);
                UI.Text(body,"Айлби",8,251,340,13,UI.Grey,true);
                UI.Panel(body,0,274,360,164,18,card);
                HomeLink(274,Section.Chat,"chat","Чат и история",p.SaveChats?"На этом ПК":"До выхода",false,41);
                HomeLink(315,Section.Models,"pulse","Модели",Model.Neural(host.BrainKey)?Model.Display(host.BrainKey):"Выбрать",false,41);
                ComingSoon(356,"spark","Навыки");
                ComingSoon(397,"shield","Защита эфира");
                updateButton=UI.Button(body,0,461,176,46,null,"Обновления",delegate {Page(Section.Updates);},card,23);
                RefreshUpdateButton();
                var about=UI.Box(null,0,0,176,46);about.IsHitTestVisible=false;
                UI.Put(about,UI.Icon("info",17,UI.Grey),13,14.5);
                UI.Text(about,"Об Атлейре",38,12.5,91,14,UI.White,true);
                UI.Text(about,ReleaseInfo.Version,118,14,45,12.3,UI.Grey,false,TextAlignment.Right);
                UI.Button(body,184,461,176,46,about,"Об Атлейре · "+ReleaseInfo.Version,delegate {Page(Section.About);},card,23);
            }
            Button updateButton;
            void RefreshUpdateButton() {
                if(updateButton==null || active!=Section.Home) return;
                bool newer=host.release!=null && host.release.Available;
                bool ready=newer && host.prepared==host.release.Number;
                bool busy=host.updateFetch!=null || host.updateCheck!=null;
                bool current=host.checkedCurrent && !newer;
                string hint=busy?"Проверяю":ready?"Готово к установке":newer?"Доступна версия "+host.release.Number:
                    current?"Установлена последняя версия":Distribution.Store?"Microsoft Store":"Проверить наличие";
                var tone=busy?UI.Grey:ready || current?green:newer?cyan:UI.Grey;
                var cell=UI.Box(null,0,0,176,46);cell.IsHitTestVisible=false;
                UI.Put(cell,UI.Icon(busy?"more":ready || current?"check":newer?"drop":"reset",18,tone),16,14);
                UI.Text(cell,"Обновления",43,12.5,113,14,UI.White,true);
                if(newer) UI.Panel(cell,152,20,7,7,4,tone);
                UI.Name(updateButton,"Обновления · "+hint);
                updateButton.Content=cell;
            }
            void ComingSoon(int y,string icon,string name) {
                var view=UI.Box(body,0,y,360,41);
                UI.Name(view,name+" · В разработке");
                UI.Put(view,UI.Icon(icon,18,UI.Dim),15,11.5);
                UI.Text(view,name,47,9,171,15,UI.Grey,true);
                UI.Panel(view,221,8,124,25,12.5,UI.Tone("#282532","#ECE7FC"));
                UI.Text(view,"В разработке",221,11.5,124,12.2,UI.Tone("#D7C5FB","#59358F"),true,TextAlignment.Center);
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
