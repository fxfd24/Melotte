using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Orbit {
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
