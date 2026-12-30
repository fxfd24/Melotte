using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Orbit {
    partial class Island {
        // Only explicit navigation. Neither a suggested response nor a pasted
        // quote starts listening on a network, captures a screen or saves a task.
        static string ToolHint(string text) {
            switch(text) {
                case "подключи телефон":return "phone";
                case "продолжить позже":return "later";
                case "поделись оформлением":return "look";
                case "собрать фото":return "group";
                default:return "";
            }
        }
        bool WidgetGuide(string input,string clean,bool keepDraft=false) {
            if(OfferTheme(input,keepDraft)) return true;
            if(input.Length>100 || input.IndexOfAny(new[]{'"','«','»','“','”','\r','\n'})>=0) return false;
            string term=Regex.Replace(clean,@"^(?:айлби |aylbi )?(?:пожалуйста )?(?:открой |покажи |настрой )?","");
            Section section;
            string title,explain;
            PhonePurpose? mode=null;
            switch(term) {
                case "телефон":case "подключи телефон":case "подключить телефон":case "пульт с телефона":
                case "как подключить телефон":case "связать телефон":case "qr код для телефона":
                    section=Section.Phone;title="Подключить телефон";mode=PhonePurpose.Personal;
                    explain="Выбери сеть и покажи QR своему телефону. Сверь код на обоих экранах. Пульт по умолчанию выключен.";break;
                case "гостевой qr":case "гостевой код":
                    section=Section.Phone;title="Гостевой QR";mode=PhonePurpose.Guest;
                    explain="Один гость сможет передать один файл. Ты решишь, сохранять его или нет. Доступа к пульту у гостя нет.";break;
                case "скинь сюда":case "собери фото":case "собрать фото":case "общий qr":case "qr для группы":
                    section=Section.Phone;title="Собрать фото";mode=PhonePurpose.Group;
                    explain="Покажи один QR группе. За 10 минут можно собрать до 20 фотографий и сохранить их одним PDF. Все снимки увидишь только ты.";break;
                case "момент":case "фрагмент на телефон":case "снимок на телефон":
                    section=Section.Phone;title="Подключить телефон";mode=PhonePurpose.Personal;
                    explain="Подключи свой телефон. Нажми «Фрагмент», выдели область и проверь снимок. С телефона можно вернуть рисунок поверх него.";break;
                case "сканер":case "сканер документов":case "сканировать документ":
                    section=Section.Phone;title="Подключить телефон";mode=PhonePurpose.Personal;
                    explain="Сфотографируй документ на телефоне, поправь углы и передай снимок. В Атлейре можно распознать текст или создать PDF.";break;
                case "презентация":case "пульт для презентации":
                    section=Section.Phone;title="Телефон и слайды";mode=PhonePurpose.Personal;
                    explain="Запусти один показ PowerPoint. Подключи телефон и выбери «Презентация». Доступ к заметкам включается отдельно.";break;
                case "продолжить позже":case "продолжу позже":case "сохранить задачу":case "отложи задачу":
                    section=Section.Desk;title="Продолжить позже";
                    explain="Выбери, что вернуть. Сохраню нужные окна, папки или ссылки. Затем предложу время напоминания.";break;
                case "мои задачи":case "отложенные задачи":case "вернуться к задаче":
                    section=Section.Desk;title="Мои задачи";explain="Открой задачу, чтобы вернуться к работе или перенести напоминание.";break;
                case "оформление":case "поделись оформлением":case "мой сетап":case "ссылка на оформление":case "фоны островка":
                    section=Section.Studio;title="Оформление";
                    explain="Здесь можно выбрать фон и цвет, поделиться своим видом или примерить чужой по ссылке. Город и файлы останутся на ПК.";break;
                case "прогноз на пять дней":case "прогноз на 5 дней":case "прогноз погоды":
                    section=Section.Forecast;title="Прогноз";explain="Открой прогноз на пять дней. Если погода выключена, ты сможешь выбрать город.";break;
                case "таймер сна":case "таймер для музыки":
                    section=Section.Sleep;title="Таймер сна";
                    explain="В последнюю минуту убавлю общий звук и поставлю плеер на паузу. ПК останется включён. Таймер можно отменить.";break;
                case "сад целей":case "мои цели":
                    section=Section.Goals;title="Сад целей";explain="Отмечай по шагу в день. Пропустишь день — росток подождёт.";break;
                case "клавиши островка":case "горячие клавиши атлейры":
                    section=Section.Shortcuts;title="Быстрые клавиши";explain="Выбери сочетание для нужного раздела. Убрать его можно здесь же.";break;
                case "игра созвездие":case "игру созвездие":case "созвездие":
                    section=Section.Game;title="Созвездие";explain="Меняй звёзды местами, пока линии не перестанут пересекаться. Ход можно отменить.";break;
                default:return false;
            }
            Ask(input,keepDraft);
            Say(explain,NextChoice(title,delegate {
                OpenCenter(section);
                if(!InSettings || center.Current!=section) return;
                if(mode.HasValue) center.ChoosePurpose(mode.Value);
                if(section==Section.Desk && title=="Продолжить позже") center.BeginNote();
            }));
            return true;
        }
        sealed partial class Center {
            internal void ChoosePurpose(PhonePurpose selected) {
                if(active==Section.Phone && phoneStep==PhoneStep.Start && !HoldPhone) {purpose=selected;PhoneShow(PhoneStep.Start);}
            }
            internal void BeginNote() {
                if(active==Section.Desk && deskStep==DeskStep.List && !host.Agenda.Broken && host.Agenda.tasks.Count<6) StartDesk();
            }
        }
        void CheckWidgetGuide() {
            foreach(string prompt in new[]{"Подключи телефон","Скинь сюда","Продолжить позже","Покажи мой сетап","Таймер сна","Прогноз погоды"}) {
                NewChat();Request(prompt);
                Assert(choices.Count==1 && !InSettings && !actionMode && flight==null && weatherFetch==null && sleepMusic==null,
                    "Tool suggestion only "+prompt);
                Choose(choices.Single());
                Assert(InSettings && !center.HoldPhone && flight==null && weatherFetch==null && sleepMusic==null,"No implicit grant "+prompt);
                CheckSettingsPage(center.Current);
                if(prompt=="Продолжить позже") SettingsBack();
                SettingsBack();Assert(IsChat && !InSettings,"Return to chat");
            }
            NewChat();Request("Создай тему с фиолетовыми горами и снегом");
            Assert(choices.Count==1 && !InSettings && !actionMode && flight==null,"Offer local art without applying");
            Choose(choices.Single());CheckSettingsPage(Section.Studio);
            ClickSetting("Отмена");SettingsBack();Assert(IsChat && !InSettings,"Back to chat from art");
            Assert(!WidgetGuide("«Таймер сна»","таймер сна") && !WidgetGuide("Не подключай телефон","не подключай телефон"),"Reject quoted or negated commands");
            NewChat();
        }
    }
}
