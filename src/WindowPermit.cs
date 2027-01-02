using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Orbit {
    // Information taken only from the user's command. It constrains what the
    // planner may do. It never names an application or prescribes a sequence.
    sealed partial class TaskText {
        static readonly Regex quotes=new Regex(@"«([^«»\r\n]+)»|“([^“”\r\n]+)”|""([^""\r\n]+)""|„([^„“\r\n]+)“");
        static readonly Regex send=new Regex(@"\b(отправ(?:ь|ить|ляй|ьте)|перешли|пошли|выслать|вышли|send|submit)\b",RegexOptions.IgnoreCase);
        static readonly Regex compose=new Regex(@"\b(напиш(?:и|ите)|написать|введи|вставь|набери|напечатай|сообщение|message|write|type|draft)\b",RegexOptions.IgnoreCase);
        static readonly Regex negative=new Regex(@"\b(не|без|нельзя|только обсудить|отмена|кроме|никогда|отмени|или|потом|но|not|never|except|don't|or)\b",RegexOptions.IgnoreCase);
        static readonly Regex unsafeName=new Regex(@"\b(удали\w*|оплат\w*|купить|разреш\w*|запуск\w*|запусти\w*|установ\w*|скача\w*|перевод\w*|отправ\w*|delete|pay|buy|allow|install|run|send|submit)\b",RegexOptions.IgnoreCase);
        public readonly string Request,Instruction,Recipient="",Payload="";
        public readonly bool Send,Negated,ExplicitEnter,ReadOnly,Refusal;
        public readonly string SearchQuote="";
        public readonly bool FinalTyping;
        public readonly string FieldLabel="";
        public readonly bool AfterNavigation;
        public bool ExactDraft {get{return !Negated && Recipient.Length>0 && Payload.Length>0;}}
        static string Quoted(Match match) {
            for(int i=1;i<match.Groups.Count;i++) if(match.Groups[i].Success) return match.Groups[i].Value;
            return "";
        }
        public TaskText(string goal) {
            Request=Instruction=goal??"";
            var matches=quotes.Matches(Request);
            string syntax=quotes.Replace(Request," ");
            Refusal=Regex.IsMatch(Mini.Clean(syntax),@"^(?:"+Brand.Agent+@" )?(?:пожалуйста |please )?(?:не |ничего не |отмена$|стоп$|отбой$|не надо$|do not |don t |stop$|cancel$)");
            Negated=negative.IsMatch(syntax);
            if(!Negated && matches.Count==1 && Regex.IsMatch(syntax,@"^\s*(?:найди|поищи|найти|find|search for)\s+[.!?]?\s*$",RegexOptions.IgnoreCase) &&
                Regex.IsMatch(Request.Substring(matches[0].Index+matches[0].Length),@"^\s*[.!?]?\s*$") &&
                SafeName(Quoted(matches[0]))) SearchQuote=Quoted(matches[0]);
            ReadOnly=Regex.IsMatch(syntax,@"\b(?:ничего не (?:меняй|изменяй|трогай)|без изменений|без правок|do not change anything|read only)\b",RegexOptions.IgnoreCase);
            Send=send.IsMatch(syntax) && !Negated;
            ExplicitEnter=!Negated && Regex.IsMatch(syntax,@"\b(?:нажми(?:те)?|нажать|press|hit)\s+(?:клавишу\s+)?(?:enter|return|энтер|ввод)\b",RegexOptions.IgnoreCase);
            Fields=ParseFields(Request,matches);
            if(Fields!=null) {Instruction=syntax.Trim();return;}
            RequestedTab=ParseTab(Request,matches);
            if(RequestedTab!="") return;
            HasSymbol=symbols.IsMatch(Request);
            // In "введи в поле города" the word "поле" is not an application
            // and the word after it is not a message recipient.
            bool form=!Send && Regex.IsMatch(syntax,@"\bвведи\s+в\s+поле\b",RegexOptions.IgnoreCase);
            if(!form && !Negated && (Send || compose.IsMatch(syntax)) && (matches.Count>0 || HasSymbol)) {
                var parts=SplitMessage(Request,matches);
                if(parts!=null) {
                    Recipient=parts.Recipient;Payload=parts.Payload;Instruction=parts.Instruction;
                    ApplicationHint=parts.Program;Addressed=true;
                    return;
                }
            }
            if(matches.Count==1 && Regex.IsMatch(Request.Substring(0,matches[0].Index),
                @"\b(чат(?:е|а)?|переписку с|контакт|chat(?: with)?|contact)\s*$",RegexOptions.IgnoreCase)) {
                var named=Quoted(matches[0]);
                if(SafeName(named)) Recipient=named;
            }
            // The quoted text can come before a field name as well as after it.
            // Never treat trailing instructions, a recipient or a second quote as data.
            if(matches.Count==1 && !Send && !Negated && !ExplicitEnter && !ReadOnly) {
                var quote=matches[0];
                string lead=Mini.Clean(Request.Substring(0,quote.Index));
                string tail=Request.Substring(quote.Index+quote.Length).Trim();
                bool typing=Regex.IsMatch(lead,@"\b(?:введи|вставь|напечатай|набери|type|enter)$");
                var destination=Regex.Match(tail,@"^(?:в поле|into (?:the )?field) ([\p{L}\d -]{1,72})[.!]?$",RegexOptions.IgnoreCase);
                if(typing && destination.Success &&
                    !Regex.IsMatch(tail,@"\b(?:и|затем|далее|нажми|удали|сохрани|and|then|click|save)\b",RegexOptions.IgnoreCase)) {
                    string exact=Quoted(quote);
                    if(exact.Length>0 && exact.Length<=900 && exact.Trim()==exact && !Regex.IsMatch(exact,@"[\p{Cc}\p{Cf}\u2028\u2029]")) {
                        Instruction=syntax.Trim();Payload=exact;FinalTyping=true;
                        var verb=Regex.Match(lead,@"(?:^| (?:и|затем|then|and) )(?:введи|вставь|напечатай|набери|type|enter)$");
                        string label=Mini.Clean(destination.Groups[1].Value);
                        if(verb.Success && SafeName(label) && !Regex.IsMatch(label,@"\b(?:в|in)\b")) {
                            FieldLabel=label;
                            AfterNavigation=verb.Index>0;
                        }
                    }
                    return;
                }
                if(Regex.IsMatch(tail,@"^[.!?]?$")) {
                    FinalTyping=typing;
                    // A final quotation can follow a field name. Only a simple
                    // field request ends the task. Do not consume a later verb.
                    var field=Regex.Match(lead,@"(?:^| (?:и|затем|then|and) )(?:введи в (?:поле )?|type (?:in|into) (?:the )?field )([\p{L}\d-]+(?: [\p{L}\d-]+){0,3})$");
                    if(field.Success && SafeName(field.Groups[1].Value) &&
                        !Regex.IsMatch(field.Groups[1].Value,@"\b(?:и|затем|далее|нажми|сохрани|and|then|click|save)\b")) {
                        FieldLabel=field.Groups[1].Value;
                        AfterNavigation=field.Index>0;
                        FinalTyping=true;
                    }
                }
            }
            if(matches.Count==0 || matches.Count>2 || !(send.IsMatch(syntax) || compose.IsMatch(syntax))) return;
            var last=matches[matches.Count-1];
            string before=Request.Substring(0,last.Index);
            if(!Regex.IsMatch(Request.Substring(last.Index+last.Length),@"^\s*[.!?]?\s*$") ||
                !(send.IsMatch(before) || compose.IsMatch(before))) return;
            string body=Quoted(last);
            if(body.Length==0 || body.Length>900 || body.Trim()!=body || Regex.IsMatch(body,@"[\p{Cc}\p{Cf}\u2028\u2029]")) return;
            if(matches.Count==2) {
                var first=matches[0];
                var link=before.Substring(first.Index+first.Length);
                if(!send.IsMatch(link) && !compose.IsMatch(link) && !Regex.IsMatch(link,@"^\s*[:—-]\s*$")) return;
                var name=Quoted(first);
                if(SafeName(name) && Regex.IsMatch(before.Substring(0,first.Index),
                    @"\b(?:чат(?:е|а)?(?: с)?|переписк[аеу] с|контакт(?:у)?|для|напиши|получатель|кому|chat(?: with)?|contact|to)\s*[:—-]?\s*$",RegexOptions.IgnoreCase))
                    Recipient=name;
            } else {
                // A sole quotation after a bare destination word may be the name itself.
                if(Regex.IsMatch(before,@"\b(?:в|для|контакту|чат|чате|переписку|to|in|chat)\s*$",RegexOptions.IgnoreCase)) return;
                var address=Regex.Match(before,@"\b(?:чат(?:е|а)?|переписк[аеу] с|контакт(?:у)?|chat(?: with)?)\s+([\p{L}\d][\p{L}\d ._-]{1,54}?)\s*(?=[:,—]|\s+(?:и\s+)?(?:напиши|отправь|введи|сообщение|send|message)\b)",RegexOptions.IgnoreCase);
                if(address.Success && SafeName(address.Groups[1].Value)) Recipient=address.Groups[1].Value;
            }
            Payload=body;Instruction=before.Trim();
        }
        public static bool SafeName(string name) {
            return Regex.IsMatch(name??"",@"\A[\p{L}\d][\p{L}\d._-]*(?: [\p{L}\d][\p{L}\d._-]*){0,5}\z") &&
                name.Length>=2 && name.Length<=60 && !unsafeName.IsMatch(name) && !negative.IsMatch(name);
        }
        public bool Named(string name) {
            if(Negated || !SafeName(name)) return false;
            if(Recipient.Length!=0) return Same(name,Recipient);
            return Regex.IsMatch(Instruction,@"(?<![\p{L}\d])"+Regex.Escape(name)+@"(?:у|ом|е|а|ой|ю|ем)?(?![\p{L}\d])",RegexOptions.IgnoreCase);
        }
        public static bool Same(string a,string b) {
            return !String.IsNullOrEmpty(a) && String.Equals(a,b,StringComparison.OrdinalIgnoreCase);
        }
        public bool MatchesField(ControlView item) {
            return FieldMatches(item,FieldLabel);
        }
        internal static bool FieldMatches(ControlView item,string expected) {
            if(expected=="" || !item.Edit || item.Search || item.Visual || !SafeName(item.Name)) return false;
            string label=Mini.Clean(item.Name);
            if(label.Length==0) return false;
            if(expected==label || expected==label+"а") return true;
            string stem=label.Substring(0,label.Length-1);
            return label.EndsWith("ие",StringComparison.Ordinal) && expected==stem+"я" ||
                label.EndsWith("а",StringComparison.Ordinal) && (expected==stem+"ы" || expected==stem+"и" || expected==stem+"у") ||
                label.EndsWith("я",StringComparison.Ordinal) && (expected==stem+"и" || expected==stem+"ю");
        }
        public bool AtDestination(Scene scene) {
            if(scene==null || Recipient.Length==0) return false;
            // Do not accept substrings or a match in an unrelated row/message.
            var title=(scene.Title??"").Trim();
            if(!Same(title,Recipient)) {
                var parts=Regex.Split(title,@"\s+(@|\||—|–|-)\s+");
                if(parts.Length!=3 || !Same(parts[0],Recipient) ||
                    parts[1]!="@" && (scene.App==null || !Same(parts[2],scene.App.Name))) return false;
            }
            var selected=scene.Controls.Where(c=>c.Selected && c.Record && !c.Visual).ToArray();
            return scene.Controls.Count(c=>c.Record && Same(c.Name,Recipient))<=1 &&
                (selected.Length==0 || selected.Length==1 && Same(selected[0].Name,Recipient));
        }
        // Use the accessible field name, not a chat excerpt or the surrounding window.
        // Match an entire caption, in particular never turn "Search messages" into a composer.
        static readonly Regex composerLabel=new Regex(
            @"\A(?:(?:(?:введите|ввести|напишите|написать|набрать)(?: новое)? )?сообщение|"+
            @"(?:текст|поле ввода|поле для ввода) сообщения|(?:write|type|enter|compose) (?:a |your |a new )?message(?: here)?|"+
            @"(?:new )?message(?: input| field| editor)?)[.… ]*\z",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
        public static bool MessageLabel(string title) {
            return !String.IsNullOrEmpty(title) && title.Length<=100 && composerLabel.IsMatch(title.Trim());
        }
        public static bool Composer(ControlView item) {
            return item!=null && item.Edit && item.Enabled && !item.Search && !item.Visual && MessageLabel(item.Name);
        }
        public static bool SubmitButton(ControlView item) {
            return item!=null && item.Enabled && !item.Visual && item.Clickable && !item.Record &&
                Regex.IsMatch(item.Name??"",@"\A(?:отправить(?: сообщение)?|send(?: message)?)(?:\s*\((?:ctrl\s*\+\s*)?enter\))?\z",RegexOptions.IgnoreCase);
        }
    }

    // Only the approval UI creates a permit. Keep it in one Flight and bind it
    // to the same executable instance and window. Never persist or transfer it.
    sealed partial class WindowPermit {
        readonly DeskApp app;
        readonly IntPtr handle;
        readonly uint pid;
        readonly long started;
        public readonly TaskText Text;
        public readonly PlaybackGoal Playback;
        public ControlView Pressed {get;private set;}
        public bool ChoseTab {get;private set;}
        public bool Vision {get;private set;}
        public bool Picture {get;private set;}
        readonly bool automatic;
        public string DraftKey {get;private set;}
        public string DraftTitle {get;private set;}
        string editorName,editorKind;
        bool editorDocument;
        public string Draft {get;private set;}
        public bool Submitted {get;private set;}
        public bool HasDraft {get{return !String.IsNullOrEmpty(DraftKey);}}
        public WindowPermit(DeskApp approved,string goal,bool vision,bool allowAutomatic=true,bool picture=false) {
            app=approved;handle=approved.Window;pid=approved.Pid;started=approved.Started;
            Picture=picture;Vision=vision || picture;Text=new TaskText(goal);automatic=allowAutomatic;
            Playback=Text.Negated || Text.RequestedTab!=""?null:PlaybackGoal.Read(goal);
            Navigation=NavigationTarget.Parse(Text);
        }
        public void AllowVision() {Vision=true;}
        internal void EndVision() {Picture=false;Vision=false;}
        internal bool CanLocate(Scene scene,string goal,string model) {
            return Picture && model==VisionModel.Key && Bound(scene,goal) && !scene.Truncated &&
                !Submitted && !HasDraft && !Text.Refusal;
        }
        public bool Bound(Scene scene,string goal) {
            return handle!=IntPtr.Zero && pid!=0 && started!=0 && scene!=null && scene.App==app &&
                app.Window==handle && app.Pid==pid && app.Started==started && Text.Request==goal && (!scene.Visual || Vision);
        }
        static bool UniqueRow(Scene scene,ControlView item) {
            return item.Enabled && item.Record && item.Clickable && item.Selectable && !item.Visual && !scene.Truncated &&
                scene.Controls.Count(c=>c.Record && (c.Name??"").IndexOf(item.Name,StringComparison.OrdinalIgnoreCase)>=0)==1;
        }
        public bool Allows(DeskAction step,string goal) {
            var scene=step.View;var item=step.Item;
            if(Text.RequestedTab!="") return automatic && CanSelectRequestedTab(step,goal);
            if(Text.Fields!=null) return automatic && filled>0 && Bound(scene,goal) && NextInForm(step);
            if(!automatic || Text.Refusal || Text.ReadOnly || Submitted || HasDraft || !Bound(scene,goal) || item==null || item.Visual || !item.Enabled ||
                !scene.Controls.Contains(item) || Text.Negated) return false;
            // The playback card never grants generic row selection or typing.
            if(Playback!=null) return step.Op==Operation.Click && Pressed==null &&
                ((!ChoseTab || Playback.Titled(scene)) && Playback.CanPress(scene,item) || !ChoseTab && Playback.CanSelect(scene,item));
            if(step.Op==Operation.Click)
                return Text.Named(item.Name) && UniqueRow(scene,item) && (!item.Selected || item.Activates) &&
                    (!item.Activates || Text.Recipient.Length>0 ||
                     Regex.IsMatch(Text.Instruction,@"\b(открой|открыть|перейди|выбери|open|select)\b",RegexOptions.IgnoreCase));
            if(step.Op!=Operation.Type || !item.Edit || item.Value!="") return false;
            if(item.Search) return (!Text.ExactDraft || !scene.Truncated && scene.Controls.Count(c=>c.Search && c.Enabled)==1)
                && Text.Named(step.Argument) && (step.Argument.IndexOf(' ')<0 ||
                Text.Recipient.Length>0 || Regex.IsMatch(step.Argument,@"\A\p{Lu}[\p{L}\d-]*(?: \p{Lu}[\p{L}\d-]*){1,3}\z"));
            return TaskText.Composer(item) && item==EmptyComposer(scene) && step.Argument==Text.Payload;
        }
        public void Record(DeskAction step) {
            if(Text.RequestedTab!="" && step.Op==Operation.Click) RememberTab(step.Item);
            if(Text.Fields!=null) RecordField(step);
            RememberControls(step);
            if(Playback!=null && step.Op==Operation.Click && Playback.Desired(step.Item)) Pressed=step.Item;
            if(Playback!=null && step.Op==Operation.Click && step.Item.Tab) ChoseTab=true;
            if(step.Op==Operation.Type && !step.Item.Search) {
                DraftKey=step.Item.Key;Draft=step.Argument;DraftTitle=step.View.Title;
                editorName=step.Item.Name;editorKind=step.Item.Kind;editorDocument=step.Item.Document;
            }
            if(Submission(step)) Submitted=true;
        }
        bool SameEditor(ControlView item) {
            return item.Key==DraftKey && item.Enabled && item.Edit && !item.Search && !item.Visual &&
                item.Name==editorName && item.Kind==editorKind && item.Document==editorDocument &&
                (!Text.ExactDraft || !String.IsNullOrEmpty(editorName) || item.Focused);
        }
        ControlView RecordedEditor(Scene scene) {
            if(!HasDraft || !Bound(scene,Text.Request) || scene.Truncated || scene.Title!=DraftTitle ||
                (Text.Recipient.Length>0 && !Text.AtDestination(scene))) return null;
            var matching=scene.Controls.Where(i=>i.Key==DraftKey).ToArray();
            if(matching.Length!=1 || !SameEditor(matching[0])) return null;
            if(Text.ExactDraft && UniqueComposer(scene)!=matching[0]) return null;
            return matching[0];
        }
        public ControlView CheckedDraft(Scene scene) {
            var field=Submitted?null:RecordedEditor(scene);
            return field!=null && field.Value==Draft?field:null;
        }
        public bool DraftCleared(Scene scene) {
            var field=Submitted?RecordedEditor(scene):null;
            return field!=null && field.Value=="";
        }
        public bool Submission(DeskAction step) {
            return step.Op==Operation.Enter && !step.Item.Search && (TaskText.Composer(step.Item) ||
                Text.Send && HasDraft && step.Item.Key==DraftKey) || step.Op==Operation.Click && TaskText.SubmitButton(step.Item);
        }
        public void CheckStep(DeskAction step,string goal) {
            if(step==null || step.Item==null || !Bound(step.View,goal) || Submitted ||
                !step.Item.Enabled || !step.View.Controls.Contains(step.Item))
                throw new InvalidDataException("Изменились задача или окно. Начни заново.");
            if(Text.RequestedTab!="" && !CanSelectRequestedTab(step,goal))
                throw new InvalidDataException("Не удалось подтвердить вкладку. Остановился.");
            if(Text.Refusal || Text.ReadOnly && (step.Op==Operation.Type || step.Op==Operation.Enter || step.Op==Operation.Click))
                throw new InvalidDataException("Оставил окно без изменений.");
            if(Text.Fields!=null && !NextInForm(step))
                throw new InvalidDataException("Форма изменилась. Проверь уже заполненные поля.");
            if(Playback!=null && (Pressed!=null || step.Op==Operation.Click && PlaybackGoal.Role(step.Item)!=0 &&
                (!Playback.Desired(step.Item) || !Playback.Here(step.View) || ChoseTab && !Playback.Titled(step.View) ||
                    !PlaybackGoal.Unique(step.View,step.Item))))
                throw new InvalidDataException("Состояние плеера изменилось. Повторно нажимать не буду.");
            if(Submission(step) && (!Text.Send || Text.Negated || !HasDraft || CheckedDraft(step.View)==null))
                throw new InvalidDataException("Проверь задачу и содержимое поля. Отправка остановлена.");
            if(step.Op==Operation.Enter && !step.Item.Search && !Text.ExplicitEnter && !Submission(step))
                throw new InvalidDataException("Для ввода текста не нужно нажимать Enter.");
            if(!Text.ExactDraft) return;
            if((HasDraft || step.Op==Operation.Enter) && !Submission(step) ||
                step.Op==Operation.Click && !Submission(step) &&
                (!step.Item.Record || !TaskText.Same(step.Item.Name,Text.Recipient)))
                throw new InvalidDataException("Проверь адресата и задачу. Действие остановлено.");
            if(step.Op==Operation.Type && step.Item.Search &&
                (step.Item.Value!="" || step.Item.Visual || !TaskText.Same(step.Argument,Text.Recipient)))
                throw new InvalidDataException("Имя для поиска не совпало с задачей.");
            if(step.Op==Operation.Type && !step.Item.Search &&
                (step.Item!=EmptyComposer(step.View) || step.Argument!=Text.Payload))
                throw new InvalidDataException("Не могу подтвердить адресата или текст. Ввод остановлен.");
            if(Submission(step)) {
                var draft=CheckedDraft(step.View);
                if(!Text.Send || draft==null || draft.Value!=Text.Payload || step.View.Truncated ||
                    step.Op==Operation.Enter && draft!=step.Item ||
                    step.Op==Operation.Click && step.View.Controls.Count(TaskText.SubmitButton)!=1)
                    throw new InvalidDataException("Не могу сверить черновик с задачей. Отправка остановлена.");
            }
        }
    }
}
