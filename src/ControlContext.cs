using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Orbit {
    // Observations live for one task. No screenshots, field values, messages or
    // previous grants are stored in the chat. Only compare UI metadata.
    sealed partial class WindowPermit {
        HashSet<string> before;
        string lastClick,lastPage,lastSearchKey,lastQuery,lastLabel;
        bool lastRow,fromOpenedPage;
        static string Identity(ControlView c) {
            return String.Join("\n",c.Key,c.Kind,c.Name,c.Enabled.ToString(),c.Selected.ToString());
        }
        void RememberControls(DeskAction step) {
            if(step.View==null) return;
            RecordSection(step);
            fromOpenedPage=step.Op==Operation.Click && !lastRow && OpenedTitle(step.View)!=null;
            before=new HashSet<string>(step.View.Controls.Select(Identity),StringComparer.Ordinal);
            lastClick=step.Op==Operation.Click?Identity(step.Item):null;
            lastLabel=lastClick==null?null:step.Item.Name;
            lastRow=lastClick!=null && step.Item.Record;
            lastSearchKey=step.Op==Operation.Type && step.Item.Search?step.Item.Key:null;
            lastQuery=lastSearchKey!=null?step.Argument:null;
            lastPage=step.View.Title;
        }
        internal bool Appeared(ControlView c) {
            return before!=null && !before.Contains(Identity(c));
        }
        internal bool JustClicked(Scene page,ControlView c) {
            return lastClick!=null && lastPage==page.Title && lastClick==Identity(c);
        }
        internal bool OwnSearch(ControlView c) {
            return lastSearchKey!=null && lastSearchKey==c.Key && c.Search && c.Enabled && !c.Visual &&
                !String.IsNullOrEmpty(lastQuery) && lastQuery==c.Value;
        }
        string OpenedTitle(Scene page) {
            if(lastClick==null || page.Title==lastPage || page.Truncated || page.Visual ||
                Text.Send || Text.ExplicitEnter || Text.Payload!="" || Text.Negated || !TaskText.SafeName(lastLabel)) return null;
            var first=Regex.Split(page.Title??"",@"\s+[|—–-]\s+")[0].Trim();
            return TaskText.Same(first,lastLabel)?first:null;
        }
        // A section in another language may match the goal semantically.
        // Judge the title without giving the model the new toolbar to press.
        internal bool CheckSection(Scene page) {
            if(lastRow || OpenedTitle(page)==null) return false;
            if(Navigation!=null) return EndOfPath;
            string goal=Mini.Clean(Text.Instruction);
            if(Regex.IsMatch(goal,
                @"^(?:(?:в|in) [\p{L}\d]+ )?(?:открой (?:раздел|вкладку|страницу)|open (?:the )?(?:section|tab|page)) [\p{L}\d]+$"))
                return true;
            // After two observed page changes, verify the destination of a
            // two-part navigation request before proposing further actions.
            if(!fromOpenedPage) return false;
            var parts=Regex.Split(goal,@" (?:затем|далее|then) ");
            return parts.Length==2 && Regex.IsMatch(parts[0],@"^(?:(?:в|in) [\p{L}\d]+ )?(?:открой|open) ") &&
                TaskText.SafeName(parts[1]) &&
                !Regex.IsMatch(goal,@"\b(?:и|and|нажми|введи|поменяй|включи|выключи|сохрани|click|type|change|save|enable|disable)\b");
        }
        // Only navigation can finish on a changed title. The observation
        // proves which screen opened, never that a separate edit succeeded.
        internal string OpenedDestination(Scene page) {
            var first=OpenedTitle(page);
            if(first==null) return null;
            if(Navigation!=null)
                return !lastRow && EndOfPath && Mini.Clean(first)==Navigation.Destination?first:null;
            string goal=Mini.Clean(Text.Instruction);
            if(!Regex.IsMatch(goal,@"\b(открой|перейди|зайди|open|go to)\b")) return null;
            // A named search result must match the entire requested name.
            // A shared prefix, highlighted row or changed but unrelated title is insufficient.
            if(lastRow && Text.Named(lastLabel) && Regex.IsMatch(goal,
                @"^(?:найди|find) "+Regex.Escape(Mini.Clean(lastLabel))+
                @" (?:и|затем|and|then) (?:открой (?:запись|результат|объект|элемент)|open (?:it|the result|the item))$"))
                return first;
            var parts=Regex.Split(goal,@"\s+(?:затем|далее|и|then|and)\s+");
            string final=" "+parts.Last();
            bool navigation=Regex.IsMatch(final,@"\b(?:открой|перейди|зайди|раздел|вкладку|open|go to)\b");
            if(navigation && final.EndsWith(" "+Mini.Clean(lastLabel),StringComparison.Ordinal) ||
                lastRow && Text.Named(lastLabel) && Regex.IsMatch(final,@"^ открой (?:его|ее|эту \p{L}+|этот \p{L}+)$"))
                return first;
            return null;
        }
    }

    sealed partial class AgentPlan {
        // A field name in the request outranks focus. Inflection is only
        // a hint for ordering, never evidence that it is safe to write.
        bool FieldMention(ControlView c) {
            if(!c.Edit || c.Search || String.IsNullOrWhiteSpace(c.Name)) return false;
            string label=Mini.Clean(c.Name);
            return label.Length>2 && (request.Contains(" "+label+" ") ||
                label.EndsWith("ие",StringComparison.Ordinal) && request.Contains(" "+label.Substring(0,label.Length-1)+"я "));
        }
        // Browsers often put many similar album cards, tabs or links before
        // the navigation bar. Reserve space for distinct controls and changes.
        // This orders proposals only. No rank grants access to a control.
        static string Family(ControlView c) {
            return c.Kind+"|"+Regex.Replace(Mini.Clean(c.Name??""),@"\d+","#");
        }
        IEnumerable<ControlView> RankedControls(WindowPermit permit) {
            var counts=new Dictionary<string,int>(StringComparer.Ordinal);
            var ranked=new List<KeyValuePair<ControlView,int>>();
            foreach(var c in view.Controls) {
                string family=Family(c);
                int count;
                counts.TryGetValue(family,out count);
                counts[family]=count+1;
                string name=Mini.Clean(c.Name??"");
                bool literal=name.Length>=2 && request.Contains(" "+name+" ");
                int score=literal?2000:Math.Min(45,Score(name,intent.Instruction))*4;
                if(c.Edit || c.Focused || c.Selected) score+=300;
                if(FieldMention(c)) score+=500;
                if(c.Clickable) score+=90;
                if(c.Enabled) score+=30;
                if(permit!=null && permit.Appeared(c)) score+=140;
                // Keep a few examples of a numbered series. Preserve any
                // requested member even if it is last in the accessibility tree.
                if(!literal && !c.Edit && !c.Selected && !c.Focused && count>=3) continue;
                if(!literal) score-=count*65;
                ranked.Add(new KeyValuePair<ControlView,int>(c,score));
            }
            return ranked.OrderByDescending(p=>p.Value).Select(p=>p.Key);
        }
    }
}
