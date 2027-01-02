using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;

namespace Orbit {
    // The local model can indicate a point. It cannot grant an action,
    // supply keystrokes or create a synthetic clickable control.
    static class PictureRequest {
        const RegexOptions flags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        const string appName=@"[\p{L}\d._-]+(?: +[\p{L}\d._-]+){0,3}?";
        const string cues=@"(?:покажи(?:те)?|укажи(?:те)?|где|найди|show me|where is|find|locate|нажми(?:те)?|кликни|click|press)";
        static readonly Regex address=new Regex(@"^\s*(?:(?:айлби|aylbi)[, ]+)?(?:(?:пожалуйста|please)[, ]+)?",flags);
        static readonly Regex hostFirst=new Regex(@"^(?:(?:в|in|inside) (?:приложении |программе )?"+appName+
            @"[, ]+|(?:открой|запусти|open|launch) "+appName+@"(?:,? (?:и|and) |, +))(?="+cues+@"\b)",flags);
        static string Request(TaskText task) {
            string text=address.Replace(task.Request,"");
            var host=hostFirst.Match(text);
            return host.Success && !task.Negated && !other.IsMatch(host.Value)?text.Substring(host.Length):text;
        }
        static readonly Regex look=new Regex(
            @"^\s*(?:(?:пожалуйста|please)[, ]+)?(?:покажи(?:те)?|укажи(?:те)?|где(?: здесь| тут| находится)?|найди (?:значок|иконку|кнопку)|помоги найти|show me|point (?:at|to)|locate|where is|find (?:the )?(?:icon|button)),?\s+",flags);
        static readonly Regex press=new Regex(
            @"^\s*(?:(?:пожалуйста|please)[, ]+)?(?:нажми(?:те)?|нажать|кликни(?:те)?|щ[её]лкни(?:те)?|выбери|click|press|select)\s+",flags);
        static readonly Regex other=new Regex(
            @"\b(?:затем|потом|далее|после|введи|пиши|набери|вставь|отправ[а-я]*|оплат[а-я]*|удал[а-я]*|куп[а-я]*|парол[а-я]*|терминал[а-я]*|установ[а-я]*|и нажми|и открой|delete|pay|buy|install|password|terminal|submit|send|type|after|then)\b",flags);
        internal static bool Indicate(TaskText task) {
            string text=Request(task);
            return (look.IsMatch(text) || Regex.IsMatch(text,@"^(?:найди|покажи)\s+(?:мне\s+)?(?:поиск|меню|значок|иконку|кнопку|вкладку)\b",flags)) &&
                !task.Refusal && !task.Addressed;
        }
        internal static bool Relevant(TaskText task) {
            return !task.Refusal && !task.Addressed && !task.Send && task.Recipient.Length==0 &&
                task.Payload.Length==0 && !task.ExplicitEnter && task.SearchQuote.Length==0 &&
                (!task.Negated || task.ReadOnly) && task.Request.Length<=400 && !other.IsMatch(task.Request) &&
                (Indicate(task) || press.IsMatch(Request(task)));
        }
        static readonly Regex frontPrefix=new Regex(@"^(?:в (?:этом|текущем|активном) окне|in (?:this|the (?:active|current)) window)\b",flags);
        internal static bool NamedHost(TaskText task) {
            string text=address.Replace(task.Request,"");
            return hostFirst.IsMatch(text) && !frontPrefix.IsMatch(text) ||
                Regex.IsMatch(task.Instruction,@"\b(?:в|через|in|inside|using)\s+(?!(?:этом|текущем|активном|this|the (?:active|current))\b)[\p{L}\d]",flags);
        }
        internal static bool UseFront(TaskText task) {
            if(!Relevant(task) || NamedHost(task)) return false;
            if(Regex.IsMatch(task.Instruction,@"\b(?:в (?:этом|текущем|активном) окне|на (?:мо[её]м )?экране|здесь|тут|in (?:this|the current|the active) window|on (?:my |the )?screen|here)\b",flags)) return true;
            // A plain "Where is the … button?" needs no app name. If the
            // request names another place, let ordinary app selection handle it.
            if(Regex.IsMatch(task.Instruction,@"\b(?:в|на сайте|внутри|через|in|inside|within|using)\b",flags)) return false;
            return Regex.IsMatch(Request(task),
                @"^\s*(?:(?:пожалуйста|please)[, ]+)?(?:(?:покажи(?:те)?|укажи(?:те)?|найди|нажми(?:те)?|кликни|где)(?:,? где)?(?: находится)? (?:на )?(?:кнопк[ауи]|значок|иконк[ауи]|вкладк[ауи]|ползунок|флажок|меню)\b|(?:show me|where is|find|click|press) (?:the )?[\p{L}\d -]{0,50}(?:button|icon|tab|slider|checkbox|menu)\b)",flags);
        }
        // "Где здесь кнопка поиска?" is already a request about the active
        // window. Ordinary questions, examples and quotations stay in chat.
        internal static bool FromChat(TaskText task) {
            if(!Relevant(task) || Regex.IsMatch(task.Request,@"[\r\n]")) return false;
            if(Regex.IsMatch(task.Request,@"[«»“”""]") &&
                (!Indicate(task) || !Regex.IsMatch(Request(task),@"\b(?:кнопк[ауи]|значок|иконк[ауи]|вкладк[ауи]|меню|button|tab|icon|menu) [«“""][\p{L}\d ._-]{1,60}[»”""]",flags))) return false;
            if(NamedHost(task))
                return Regex.IsMatch(task.Instruction,@"\b(?:кнопк[а-я]*|вкладк[а-я]*|значок|иконк[а-я]*|ползун[а-я]*|поиск|меню|button|tab|icon|menu|slider)\b",flags) &&
                    !Regex.IsMatch(task.Instruction,@"\b(?:пример|код|кода|теории|объясни|предложении|example|code|theory)\b",flags);
            return UseFront(task) &&
                Regex.IsMatch(task.Instruction,@"\b(?:в (?:этом|текущем|активном) окне|на (?:мо[её]м )?экране|кнопк[а-я]*|знач[оа]к[а-я]*|иконк[а-я]*|вкладк[а-я]*|ползун[а-я]*|флаж[а-я]*|меню|in (?:this|the current|the active) window|on (?:my |the )?screen|button|icon|tab|slider|checkbox|menu)\b",flags);
        }
        // A unique label is faster than loading the visual model. This
        // read-only shortcut also works when the user declines a picture.
        internal static ControlView NamedControl(WindowPermit permit,Scene view,string goal) {
            if(permit==null || !permit.Bound(view,goal) || view.Visual || view.Truncated || AgentPlan.Loading(view) ||
                !Indicate(permit.Text) || !Relevant(permit.Text) || permit.Playback!=null) return null;
            var matches=view.Controls.Where(c=>!c.Visual && (c.Clickable || c.Edit) && !c.Record && !c.Document &&
                permit.Text.Named(c.Name)).Take(2).ToArray();
            if(matches.Length!=1) return null;
            var item=matches[0];
            return item.Enabled && !String.IsNullOrEmpty(item.Key) && !item.Box.IsEmpty &&
                view.Bounds.Contains(item.Box)?item:null;
        }
        // Prefer live UIA for a named command. Keep disambiguation, disabled
        // controls and all typed data on their existing narrow paths.
        internal static bool ShouldLocate(WindowPermit permit,Scene view,string goal,string model,AgentPlan plan) {
            if(permit==null || !permit.CanLocate(view,goal,model) || !Relevant(permit.Text) || permit.Playback!=null) return false;
            if(Indicate(permit.Text)) return true;
            if(plan.Options.Count==1 && plan.Options[0].Op!=Operation.Ask && plan.Options[0].Op!=Operation.Stop) return false;
            return !view.Controls.Any(c=>!c.Visual && (c.Clickable || c.Edit) && permit.Text.Named(c.Name));
        }
        internal static bool VerifiedButton(WindowPermit permit,Scene view,ControlView item,string goal) {
            if(permit==null || !permit.CanLocate(view,goal,VisionModel.Key) || permit.Playback!=null ||
                !Relevant(permit.Text) || !press.IsMatch(Request(permit.Text)) || permit.Text.ReadOnly || permit.Text.Negated ||
                item==null || !view.Visual || !view.Controls.Contains(item) || !item.Clickable || !item.InvokableButton ||
                !item.Enabled || item.Edit || item.Selected || item.Record || item.Visual || item.Tab ||
                String.IsNullOrEmpty(item.Key) || !TaskText.SafeName(item.Name) || TaskText.SubmitButton(item) ||
                other.IsMatch(item.Name) || !view.Bounds.Contains(item.Box) || item.Box.IsEmpty) return false;
            // A matching UIA name and a review of that exact name are both
            // required. An icon alone can be pointed to but never clicked.
            return view.Controls.Count(c=>!c.Visual && c.Clickable && TaskText.Same(c.Name,item.Name))==1 &&
                view.Controls.Count(c=>!c.Visual && (c.Clickable || c.Edit) && c.Box.Contains(Center(item)))==1;
        }
        static Point Center(ControlView c) {
            return new Point(c.Box.Left+c.Box.Width/2,c.Box.Top+c.Box.Height/2);
        }
        internal static DeskAction Resolve(WindowPermit permit,Scene view,string goal,Point point,AgentPlan plan) {
            if(!view.Bounds.Contains(point)) return null;
            var hits=view.Controls.Where(c=>!c.Visual && (c.Clickable || c.Edit) && c.Box.Contains(point)).ToArray();
            if(hits.Length!=1 || !VerifiedButton(permit,view,hits[0],goal)) return null;
            var allowed=plan.Options.FirstOrDefault(a=>a.View==view && a.Item==hits[0] && a.Op==Operation.Click);
            if(allowed==null) return null;
            allowed.FromPicture=true;
            return allowed;
        }
    }
}
