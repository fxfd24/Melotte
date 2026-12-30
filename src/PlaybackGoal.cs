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
        const string OnlyWindow=@"^(?:(?:этом|этой|текущем|текущей|открытом|открытой|активном|активной|этом открытом|the|this|current) )?(?:браузере|окне|плеере|приложении|вкладке|сайте|странице|browser|window|tab|player)$";
        public readonly bool Play;
        readonly string page,place;
        public bool InPlace { get {return page=="" && (place=="" || Regex.IsMatch(place,OnlyWindow));} }
        public bool UseForeground {
            get {
                if(page=="" && (place=="" || Regex.IsMatch(place,@"^(?:этом|этой|текущем|текущей|активном|активной|this|current) ") && InPlace)) return true;
                // "Open tab X" refers to the previous foreground window. A
                // named host still goes through ordinary application selection.
                string target=page!=""?page:place;
                return Regex.IsMatch(target,@"^(?:вкладку|вкладке|tab) .+") && !Regex.IsMatch(target,@" (?:в|через|in) ");
            }
        }
        public string Button {get{return Play?"Воспроизвести":"Пауза";}}
        PlaybackGoal(bool play,string page,string place) {Play=play;this.page=page;this.place=place;}
        public static bool WindowRequest(string task) {
            var text=Mini.Clean(task);
            if(!External.IsMatch(text) || Local.IsMatch(text) || Regex.IsMatch(text,@"\b(таймер|звучание|громкость|настройки|дизайн|вид|режим|обложку|кнопки|значок|остров\w*)\b")) return false;
            var goal=Read(task);
            return goal==null || goal.place!="" || goal.page!="";
        }
        public static PlaybackGoal Read(string task) {
            if(String.IsNullOrWhiteSpace(task) || task.Length>180 || Regex.IsMatch(task,@"[^\p{L}\d «»„“”""',.!?\-]")) return null;
            // Only a comma after a navigation command can join two actions.
            // In "Пожалуйста, включи музыку" it is just punctuation.
            var clean=Mini.Clean(Regex.IsMatch(task,@"\b(?:открой|перейди|зайди|open|visit)\s",RegexOptions.IgnoreCase)?
                Regex.Replace(task,@",\s*(?=включи|запусти|play\b)", " и ",RegexOptions.IgnoreCase):task);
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
            foreach(var host in new[]{name,Mini.Clean(app.Process??""),"браузере","браузер","browser"}.Where(s=>s.Length>1)) {
                if(label==host) return "";
                foreach(var pre in new[]{"в ","через ","in "}) {
                    if(label.StartsWith(pre+host+" ",StringComparison.Ordinal)) label=label.Substring(pre.Length+host.Length+1);
                    if(label.EndsWith(" "+pre+host,StringComparison.Ordinal)) label=label.Substring(0,label.Length-1-pre.Length-host.Length);
                }
            }
            return Regex.Replace(label,@"^(?:сайт |вкладку |вкладке |страницу |site |tab )","");
        }
        internal static bool SameName(string label,string target) {
            if(String.IsNullOrWhiteSpace(label) || target.Length<2) return false;
            string clean=Mini.Clean(label);
            return clean==target || target.Length>=5 && (target.EndsWith("у",StringComparison.Ordinal) || target.EndsWith("е",StringComparison.Ordinal)) &&
                clean==target.Substring(0,target.Length-1)+"а";
        }
        public bool Titled(Scene view) {
            string wanted=Destination(view.App);
            return wanted=="" || Regex.Split(view.Title??"",@"\s+[|—–-]\s+").Any(s=>SameName(s,wanted));
        }
        public bool Here(Scene view) {
            var matches=MatchingTabs(view);
            if(matches.Length>1) return false;
            if(matches.Length==1 && matches[0].Selectable) return matches[0].Selected;
            return Titled(view);
        }
        public ControlView[] MatchingTabs(Scene view) {
            string wanted=Destination(view.App);
            if(!TaskText.SafeName(wanted)) return new ControlView[0];
            return view.Controls.Where(c=>c.Tab && !c.Visual && SameName(c.Name,wanted)).ToArray();
        }
        public bool CanSelect(Scene view,ControlView tab) {
            if(!tab.Tab || !tab.Selectable || tab.Selected || tab.Activates || tab.Edit || tab.Record || !tab.Clickable ||
                !tab.Enabled || view.Truncated || view.Visual || Here(view) || !InView(view,tab)) return false;
            var matches=MatchingTabs(view);
            return matches.Length==1 && matches[0]==tab;
        }

        // Exact accessible captions. Longer labels such as "Play and buy",
        // list items, shortcuts and text recognized in an image are not buttons.
        static readonly Regex RoleName=new Regex(@"\A(?:(?<start>воспроизвести|воспроизведение|начать воспроизведение|включить музыку|слушать|играть|продолжить воспроизведение|play|resume|start playback|play music)|пауза|приостановить|приостановить воспроизведение|поставить на паузу|pause|pause playback)(?:\s*\((?:пробел|space|k)\))?\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static readonly Regex Previous=new Regex(@"^(?:предыдущ(?:ий трек|ая песня|ая запись|ая композиция)|previous(?: track| song)?)$",RegexOptions.IgnoreCase);
        static readonly Regex Next=new Regex(@"^(?:следующ(?:ий трек|ая песня|ая запись|ая композиция)|next(?: track| song)?)$",RegexOptions.IgnoreCase);
        internal static int Role(ControlView c) {
            if(c==null || !c.Enabled || c.Visual || !c.Clickable || c.Record || c.Edit || c.Tab || c.Selectable || String.IsNullOrEmpty(c.Name)) return 0;
            var match=RoleName.Match(c.Name.Trim());
            return !match.Success?0:match.Groups["start"].Success?1:-1;
        }
        public bool Desired(ControlView c) {return Role(c)==(Play?1:-1);}
        // Individual tracks often have identical Play buttons. Recognize a
        // transport strip only from two actual sibling buttons in the same row.
        static bool Before(Rect a, Rect b) {
            // Browsers round each side of adjacent CSS boxes out to a physical
            // pixel. Ignore a one-pixel seam but never stacked controls.
            return a.Right<=b.Left+1 && Math.Min(a.Bottom,b.Bottom)-Math.Max(a.Top,b.Top)>=Math.Min(a.Height,b.Height)/2;
        }
        static bool InStrip(Scene view,ControlView item) {
            if(!item.InvokableButton || String.IsNullOrEmpty(item.ParentKey)) return false;
            var siblings=view.Controls.Where(c=>c.InvokableButton && !c.Visual && c.ParentKey==item.ParentKey &&
                c.Box.Width>=3 && c.Box.Height>=3 && c.Box.Top<item.Box.Bottom && c.Box.Bottom>item.Box.Top).ToArray();
            return siblings.Any(c=>Before(c.Box,item.Box) && Previous.IsMatch(c.Name??"")) &&
                siblings.Any(c=>Before(item.Box,c.Box) && Next.IsMatch(c.Name??""));
        }
        public static ControlView[] Controls(Scene view) {
            var buttons=view.Controls.Where(c=>Role(c)!=0).ToArray();
            if(buttons.Length<=1) return buttons;
            var players=buttons.Where(c=>InStrip(view,c)).ToArray();
            return players.Length==1?players:buttons;
        }
        public static bool Unique(Scene view,ControlView c) {
            var buttons=Controls(view);
            return buttons.Length==1 && buttons[0]==c;
        }
        static bool InView(Scene view, ControlView c) {
            return !String.IsNullOrEmpty(c.Key) && !c.Box.IsEmpty &&
                c.Box.Width>=3 && c.Box.Height>=3 && view.Bounds.Contains(new Point(c.Box.X+c.Box.Width/2,c.Box.Y+c.Box.Height/2));
        }
        public bool CanPress(Scene view,ControlView c) {
            return !view.Visual && !view.Truncated && c.InvokableButton && Desired(c) && Here(view) &&
                Unique(view,c) && InView(view,c);
        }
    }
}
