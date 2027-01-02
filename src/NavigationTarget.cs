using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Orbit {
    sealed partial class TaskText {
        internal readonly string RequestedTab="";
        static readonly Regex tabAction=new Regex(
            @"^\s*(?:(?:айлби|aylbi)[, ]+)?(?:(?:пожалуйста|please)[, ]+)?(?:(?:открой|выбери|переключись на|перейди на) вкладку|(?:select|open|switch to) (?:the )?tab)\s+",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        string ParseTab(string request,MatchCollection literals) {
            if(request.Length>140 || ReadOnly || Negated || Send || ExplicitEnter || Refusal ||
                literals.Count>1 || Regex.IsMatch(request,@"[\p{Cc}\p{Cf}]")) return "";
            var start=tabAction.Match(request);
            if(!start.Success) return "";
            string name=request.Substring(start.Length).Trim();
            if(literals.Count==1) {
                var match=literals[0];
                if(match.Index!=start.Length || !Regex.IsMatch(request.Substring(match.Index+match.Length),@"^\s*[.!]?\s*$"))
                    return "";
                name=Quoted(match);
            } else if(Regex.IsMatch(name,@"\b(?:в|на|и|затем|далее|the|of|in|and|then)\b",RegexOptions.IgnoreCase)) return "";
            return SafeName(name) && !DesktopActions.PrivateLabel(name)?name:"";
        }
    }

    sealed partial class WindowPermit {
        string switchedKey,switchedParent;
        internal void RememberTab(ControlView item) {
            switchedKey=item.Key;
            switchedParent=item.ParentKey;
        }
        // Only a native TabItem with SelectionItemPattern. Never invoke a web
        // link or synthesize a click on a title that merely looks like a tab.
        internal ControlView TargetTab(Scene page) {
            if(Text.RequestedTab=="" || !Bound(page,Text.Request) || page.Truncated || page.Visual) return null;
            var matches=page.Controls.Where(c=>c.Tab && TaskText.Same(c.Name,Text.RequestedTab)).Take(2).ToArray();
            if(matches.Length!=1) return null;
            var item=matches[0];
            if(!item.Enabled || !item.Clickable || !item.Selectable || item.InvokableButton || item.Activates ||
                item.Visual || item.Record || item.Edit || item.Box.IsEmpty || item.Box.Width<=0 || item.Box.Height<=0 ||
                !page.Bounds.Contains(item.Box) || String.IsNullOrEmpty(item.Key) || String.IsNullOrEmpty(item.ParentKey)) return null;
            if(Switched && (switchedKey!=item.Key || switchedParent!=item.ParentKey)) return null;
            return item;
        }
        bool CanSelectRequestedTab(DeskAction step,string goal) {
            return !Switched && step.Op==Operation.Click && !step.FromPicture && Bound(step.View,goal) &&
                step.Item!=null && !step.Item.Selected && step.Item==TargetTab(step.View);
        }
        internal bool Switched {get{return switchedKey!=null;}}
    }

    sealed partial class AgentPlan {
        DeskAction SelectNamedTab(DeskApp[] apps,WindowPermit permit) {
            if(view==null) {
                var active=apps.Where(a=>a.Current && a.Window!=IntPtr.Zero).ToArray();
                return active.Length==1?Decision(Operation.Open,"",null,active[0]):
                    Decision(Operation.Ask,"В каком окне выбрать вкладку?");
            }
            var tab=permit==null?null:permit.TargetTab(view);
            if(tab==null) return Decision(Operation.Stop,"Не вижу одной доступной вкладки с таким названием.");
            if(tab.Selected) return Decision(Operation.Done,"Выбрана вкладка «"+tab.Name+"».");
            return permit.Switched?Decision(Operation.Stop,"Не смог подтвердить переключение. Повторять не буду."):
                Decision(Operation.Click,"",tab);
        }
    }

    // When the user specifies both a section and a destination, the last noun
    // need not be the destination. Never classify edits or submissions as a trip.
    sealed class NavigationTarget {
        const string label=@"[\p{L}\d]+(?: [\p{L}\d]+){0,5}?";
        const string verb=@"(?:открой|зайди в|перейди (?:в|к)|open|go to)";
        static readonly Regex via=new Regex(@"^"+verb+@" (?:раздел |вкладку |the )?(?<end>"+label+@") (?:через|via|through) (?:раздел |the )?(?<via>"+label+@")$");
        static readonly Regex relative=new Regex(@"^(?<end>"+label+@") (?:находится|лежит|есть) (?:в|на) (?<via>"+label+@") открой (?:его|ее|их)$");
        static readonly Regex inside=new Regex(@"^(?:show me|open|find|go to|покажи|открой|найди|перейди в) (?:the )?");
        static readonly Regex parent=new Regex(@" (?:(?:в разделе|на вкладке|на странице|в меню|в подразделе)|in(?: the)?(?= "+label+@" (?:section|tab|page)\b)) ");
        static readonly Regex sectionSuffix=new Regex(@" (?:section|tab|page)$");
        static readonly Regex mutation=new Regex(@"\b(?:и|затем|далее|кликни|нажми|введи|поменяй|отправь|добавь|заполни|удали|выбери|включи|выключи|сохрани|and|click|submit|type|write|send|change|save|enable|disable|delete|then)\b");
        internal readonly string[] Sections;
        internal string Destination {get{return Sections[Sections.Length-1];}}
        NavigationTarget(params string[] route) {
            Sections=route;
        }
        internal static NavigationTarget Parse(TaskText task) {
            if(task.Negated || task.Send || task.Payload!="" || task.ExplicitEnter || task.Recipient!="" ||
                task.Fields!=null || task.ReadOnly || task.Request.Length>200) return null;
            string goal=Mini.Clean(task.Instruction);
            if(mutation.IsMatch(goal)) return null;
            if(inside.IsMatch(goal)) {
                var sections=parent.Split(inside.Replace(goal,""))
                    .Select((s,i)=>i==0?s:sectionSuffix.Replace(s,"")).Reverse().ToArray();
                if(sections.Length>=2 && sections.Length<=4 && sections.All(TaskText.SafeName) &&
                    sections.Distinct().Count()==sections.Length) return new NavigationTarget(sections);
            }
            foreach(var pattern in new[]{via,relative}) {
                var m=pattern.Match(goal);
                if(!m.Success) continue;
                string final=m.Groups["end"].Value,through=m.Groups["via"].Value;
                if(!TaskText.SafeName(final) || !TaskText.SafeName(through) || final==through) return null;
                return new NavigationTarget(through,final);
            }
            return null;
        }
    }

    sealed partial class WindowPermit {
        internal readonly NavigationTarget Navigation;
        int sectionDepth;
        void RecordSection(DeskAction step) {
            if(Navigation==null) return;
            // Count only consecutive clicks separated by a page whose title
            // actually matched the preceding element. A wait adds no depth.
            if(step.Op!=Operation.Click) {sectionDepth=0;return;}
            sectionDepth=!lastRow && OpenedTitle(step.View)!=null?sectionDepth+1:1;
        }
        bool EndOfPath {get{return Navigation!=null && sectionDepth>=Navigation.Sections.Length;}}
        internal string ExpectedSection(Scene page) {
            if(Navigation==null || page.Visual || page.Truncated || lastRow || EndOfPath) return "";
            if(lastClick!=null && OpenedTitle(page)==null) return "";
            return Navigation.Sections[sectionDepth];
        }
    }

    sealed partial class AgentPlan {
        // A direct suggestion still goes through review just like a model action.
        DeskAction SectionProposal(WindowPermit permit) {
            string label=permit.ExpectedSection(view);
            if(label.Length==0 || Loading(view)) return null;
            var matching=view.Controls.Where(c=>!c.Visual && !c.Edit && c.Clickable &&
                Mini.Clean(c.Name??"")==label).Take(2).ToArray();
            if(matching.Length>1) return Decision(Operation.Ask,"Вижу два раздела с одним названием. Уточни, какой нужен.");
            var item=matching.FirstOrDefault();
            if(item==null || item.Selected || !item.Enabled || item.Record || !TaskText.SafeName(item.Name) ||
                TaskText.SubmitButton(item) || !intent.Named(item.Name)) return null;
            return Decision(Operation.Click,"",item);
        }
    }
}
