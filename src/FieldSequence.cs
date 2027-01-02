using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;

namespace Orbit {
    sealed partial class TaskText {
        internal sealed class Pair {
            internal string Label,Value;
        }
        // null = not a batch, empty = recognized but unsafe or incomplete.
        internal readonly Pair[] Fields;
        static readonly Regex fill=new Regex(@"^\s*(?:(?:пожалуйста|please)[, ]+)?(?:заполни(?:те)?(?: поля)?|fill(?: in)?(?: the fields)?)\s+",RegexOptions.IgnoreCase);
        static readonly Regex separator=new Regex(@"^\s*(?:,\s*(?:(?:и|and)\s+)?|(?:и|and)\s+)",RegexOptions.IgnoreCase);
        static Pair[] ParseFields(string request,MatchCollection literals) {
            var start=fill.Match(request);
            if(!start.Success || literals.Count<2) return null;
            var rejected=new Pair[0];
            if(literals.Count>4 || request.Length>900 || Regex.IsMatch(request,@"[\p{Cc}\p{Cf}\u2028\u2029]"))
                return rejected;
            var entries=new List<Pair>();
            int pos=start.Length;
            foreach(Match m in literals) {
                string lead=request.Substring(pos,m.Index-pos);
                if(pos!=start.Length) {
                    var sep=separator.Match(lead);
                    if(!sep.Success) return rejected;
                    lead=lead.Substring(sep.Length);
                }
                string label=Regex.Replace(lead.Trim().TrimEnd(':').Trim(),@"^(?:поле|field)\s+","",RegexOptions.IgnoreCase);
                string value=Quoted(m);
                if(!SafeName(label) || DesktopActions.PrivateLabel(label) ||
                    Regex.IsMatch(label,@"\b(?:и|или|далее|затем|сохрани|сохранить|отправь|нажми|введи|карту|пин|токен|cvv|otp|pin|token|key|and|or|then|save|click|type)\b",RegexOptions.IgnoreCase) ||
                    value.Length>240 || value.Length==0 || value.Trim()!=value) return rejected;
                entries.Add(new Pair {Label=Mini.Clean(label),Value=value});
                pos=m.Index+m.Length;
            }
            return Regex.IsMatch(request.Substring(pos),@"^\s*[.!]?\s*$")?entries.ToArray():rejected;
        }
    }

    sealed partial class WindowPermit {
        // Only a human-reviewed, finite list of exact field/value pairs. The
        // proposal itself never authorizes input. Only Record after a successful
        // first write can advance the group. Never submit, overwrite or retry.
        sealed class FieldSlot {
            internal string Key,Name,Parent,Kind;
            internal Rect Box;
        }
        FieldSlot[] slots;
        int filled;
        string formTitle,formSelection;
        internal string FieldSummary {get;private set;}
        internal bool FieldReview(DeskAction step) {
            return slots!=null && filled==0 && step.Op==Operation.Type && step.Item!=null &&
                step.Item.Key==slots[0].Key && step.Argument==Text.Fields[0].Value;
        }
        ControlView[] FormState(Scene page) {
            if(!Bound(page,Text.Request) || Text.Fields==null || Text.Fields.Length<2 || Text.Negated ||
                Text.Refusal || Text.ReadOnly || Text.Send || Text.ExplicitEnter || Submitted ||
                page.Truncated || page.Visual || String.IsNullOrWhiteSpace(page.Title) ||
                slots!=null && (page.Title!=formTitle || page.VisibleSelection!=formSelection)) return null;
            var controls=new List<ControlView>();
            for(int i=0;i<Text.Fields.Length;i++) {
                var field=Text.Fields[i];
                var matches=page.Controls.Where(c=>TaskText.FieldMatches(c,field.Label)).ToArray();
                if(matches.Length!=1) return null;
                var item=matches[0];
                if(String.IsNullOrEmpty(item.Key) || !item.Enabled || item.Document || item.Record ||
                    DesktopActions.PrivateLabel(item.Name) || TaskText.Composer(item) ||
                    item.Box.IsEmpty || item.Box.Width<=0 || item.Box.Height<=0 || !page.Bounds.Contains(item.Box) ||
                    page.Controls.Count(c=>c.Key==item.Key)!=1 || controls.Any(c=>c.Key==item.Key) ||
                    item.Value!=(i<filled?field.Value:"")) return null;
                if(slots!=null && (slots[i].Key!=item.Key || slots[i].Name!=item.Name || slots[i].Parent!=item.ParentKey ||
                    slots[i].Kind!=item.Kind || slots[i].Box!=item.Box)) return null;
                controls.Add(item);
            }
            return controls.ToArray();
        }
        internal ControlView[] PrepareForm(Scene page) {
            var controls=FormState(page);
            if(controls!=null && slots==null) {
                formTitle=page.Title;formSelection=page.VisibleSelection;
                slots=controls.Select(c=>new FieldSlot {Key=c.Key,Name=c.Name,Kind=c.Kind,Parent=c.ParentKey,Box=c.Box}).ToArray();
                FieldSummary=String.Join("\n",controls.Select((c,i)=>c.Name+"  ·  «"+Text.Fields[i].Value+"»"));
            }
            return controls;
        }
        internal int CompletedFields {get{return filled;}}
        bool NextInForm(DeskAction step) {
            if(slots==null || filled>=slots.Length || step.Op!=Operation.Type ||
                step.Argument!=Text.Fields[filled].Value) return false;
            var controls=FormState(step.View);
            return controls!=null && step.Item==controls[filled];
        }
        void RecordField(DeskAction step) {
            if(!NextInForm(step)) throw new InvalidDataException("Поля изменились. Проверь форму.");
            filled++;
        }
    }
}
