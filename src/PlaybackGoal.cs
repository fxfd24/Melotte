using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;

namespace Orbit {
    // A requested state, never an application, URL or sequence of clicks.
    // Only parse user-authored text. An observation cannot create this grant.
    sealed class PlaybackGoal {
        const string Prefix=@"^(?:"+Brand.Agent+@" )?(?:пожалуйста |please )?";
        const string Start=@"(?:(?:включи|вруби|запусти|возобнови|продолжи|начни|включить) (?:мне )?(?:музыку|воспроизведение|просмотр видео|видео|трек|песню|аудио|проигрывание)|(?:play|resume|start) (?:music|playback|video|audio)|play)";
        const string Pause=@"(?:(?:поставь|поставить) (?:(?:музыку|видео|трек|песню|аудио) )?на паузу|приостанови (?:музыку|воспроизведение|видео|трек|аудио)|пауза|pause(?: music| playback| video| audio)?)";
        static readonly Regex Transport=new Regex(Prefix+
            @"(?:(?:открой|перейди на|зайди на|open|visit) (?<page>[\p{L}\d ]{2,80}?) (?:и|and) )?"+
            @"(?:(?:в|на|in) (?<where>[\p{L}\d ]{2,60}?) )?"+
            @"(?:(?<play>"+Start+")|"+Pause+@")(?: (?:в|на|in) (?<where>[\p{L}\d ]{2,60}))?(?: пожалуйста| please)?$");
        static readonly Regex External=new Regex(Prefix+
            @"(?:открой|включи|запусти|начни|возобнови|продолжи|поставь|приостанови|откройте|open|play|pause) .*\b(?:музык[ауе]|плеер\w*|воспроизведение|паузу|аудио|видео|music|player|playback)\b");
        static readonly Regex Local=new Regex(Prefix+@"(?:открой|покажи|запусти|включи) (?:наш |мини )?(?:музыку|плеер)(?: "+Brand.App+@")?(?: пожалуйста)?$");
        static readonly Regex Unsupported=new Regex(@"\b(?:и|но|не|без|потом|затем|после|если|когда|или|удал\w*|отправ\w*|куп\w*|скача\w*|установ\w*|оплат\w*|разреш\w*|введи|нажми|and|or|if|not|then|delete|pay|allow|install|send|buy)\b");
        const string OnlyWindow=@"^(?:(?:этом|текущем|открытом|активном|этом открытом|the|this|current) )?(?:браузере|окне|плеере|приложении|вкладке|сайте|странице|browser|window|tab|player)$";
        public readonly bool Play;
        readonly string page,place;
        public bool InPlace { get {return page=="" && (place=="" || Regex.IsMatch(place,OnlyWindow));} }
        public bool UseForeground {get{return page=="" && (place=="" || Regex.IsMatch(place,@"^(?:этом|этой|текущем|текущей|this|current) ") && InPlace);}}
        public string Button {get{return Play?"Воспроизвести":"Пауза";}}
        PlaybackGoal(bool play,string page,string place) {Play=play;this.page=page;this.place=place;}
        public static bool WindowRequest(string task) {
            var text=Mini.Clean(task);
            if(!External.IsMatch(text) || Local.IsMatch(text) || Regex.IsMatch(text,@"\b(таймер|звучание|громкость|настройки|дизайн|вид|режим|обложку|кнопки|значок|остров\w*)\b")) return false;
            var goal=Read(task);
            return goal==null || goal.place!="" || goal.page!="";
        }
        public static PlaybackGoal Read(string task) {
            if(String.IsNullOrWhiteSpace(task) || task.Length>180 || Regex.IsMatch(task,@"[^\p{L}\d «»""',.!?\-]")) return null;
            var clean=Mini.Clean(Regex.Replace(task,@",\s*(?=включи|запусти|play\b)", " и ",RegexOptions.IgnoreCase));
            var m=Transport.Match(clean);
            if(!m.Success || m.Groups["where"].Captures.Count>1) return null;
            string page=m.Groups["page"].Value,place=m.Groups["where"].Value;
            if(page!="" && place!="" || Unsupported.IsMatch(page+" "+place)) return null;
            return new PlaybackGoal(m.Groups["play"].Success,page,place);
        }
        // A transport button on the wrong tab is not progress. Strip only an
        // explicitly named host application, then require a title or selected tab.
        internal string Destination(DeskApp app) {
            string label=page.Length>0?page:place;
            if(InPlace) return "";
            var name=Mini.Clean(app.Name);
            foreach(var host in new[]{name,"браузере","браузер","browser"}.Where(s=>s.Length>1)) {
                if(label==host) return "";
                foreach(var pre in new[]{"в ","через ","in "}) {
                    if(label.StartsWith(pre+host+" ",StringComparison.Ordinal)) label=label.Substring(pre.Length+host.Length+1);
                    if(label.EndsWith(" "+pre+host,StringComparison.Ordinal)) label=label.Substring(0,label.Length-1-pre.Length-host.Length);
                }
            }
            return Regex.Replace(label,@"^(?:сайт |вкладку |страницу |site |tab )","");
        }
        internal static bool SameName(string label,string target) {
            if(String.IsNullOrWhiteSpace(label) || target.Length<2) return false;
            string clean=Mini.Clean(label);
            return clean==target || target.Length>=5 && target.EndsWith("у",StringComparison.Ordinal) &&
                clean==target.Substring(0,target.Length-1)+"а";
        }
        public bool Here(Scene view) {
            string wanted=Destination(view.App);
            if(wanted=="") return true;
            return Regex.Split(view.Title??"",@"\s+[|—–-]\s+").Any(s=>SameName(s,wanted)) ||
                view.Controls.Any(c=>c.Tab && c.Selected && !c.Visual && SameName(c.Name,wanted));
        }

        // Exact accessible captions. Longer labels such as "Play and buy",
        // list items, shortcuts and text recognized in an image are not buttons.
        static readonly Regex RoleName=new Regex(@"\A(?:(?<start>воспроизвести|начать воспроизведение|включить музыку|слушать|играть|продолжить воспроизведение|play|resume|start playback|play music)|пауза|приостановить|приостановить воспроизведение|поставить на паузу|pause|pause playback)(?:\s*\((?:пробел|space|k)\))?\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        internal static int Role(ControlView c) {
            if(c==null || !c.Enabled || c.Visual || !c.Clickable || c.Record || c.Edit || c.Tab || c.Selectable || String.IsNullOrEmpty(c.Name)) return 0;
            var match=RoleName.Match(c.Name.Trim());
            return !match.Success?0:match.Groups["start"].Success?1:-1;
        }
        public bool Desired(ControlView c) {return Role(c)==(Play?1:-1);}
        public static ControlView[] Controls(Scene view) {return view.Controls.Where(c=>Role(c)!=0).ToArray();}
        public bool CanPress(Scene view,ControlView c) {
            return !view.Visual && !view.Truncated && c.InvokableButton && Desired(c) && Here(view) &&
                Controls(view).Length==1 && !String.IsNullOrEmpty(c.Key) && !c.Box.IsEmpty &&
                c.Box.Width>=3 && c.Box.Height>=3 && view.Bounds.Contains(new Point(c.Box.X+c.Box.Width/2,c.Box.Y+c.Box.Height/2));
        }
    }
}
