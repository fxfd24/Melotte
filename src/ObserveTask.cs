using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Orbit {
    sealed partial class AgentPlan {
        // A direct decision is still a proposal. Flight applies the same review,
        // cancellation, fresh capture and permit checks as for a model choice.
        readonly DeskAction direct;
        internal bool NeedsModel {get{return direct==null;}}
        DeskAction Decision(Operation op,string reason="",ControlView control=null,DeskApp app=null) {
            return new DeskAction {Id=op.ToString().ToUpperInvariant(),Op=op,View=view,Item=control,App=app,
                Argument=reason,Observed=op==Operation.Done};
        }
        internal static bool Loading(Scene page) {
            return Regex.IsMatch(page.Title??"", liveLoad,RegexOptions.IgnoreCase) ||
                page.Controls.Any(c=>!c.Clickable && !c.Edit && !c.Visual && Regex.IsMatch(c.Name??"",liveLoad,RegexOptions.IgnoreCase));
        }
        const string liveLoad=@"^(?:загрузка|загружается|loading|please wait|подождите)(?:…|\.{1,3})?(?:$| [—–-] )";
        DeskAction ObserveTask(IList<string> past,DeskApp[] apps,WindowPermit permit) {
            if(intent.Refusal) return Decision(Operation.Stop,"Оставил всё как есть.");
            if(intent.RequestedTab!="") return SelectNamedTab(apps,permit);
            if(intent.Fields!=null) {
                if(intent.Fields.Length==0 || intent.Negated || intent.Send || intent.ExplicitEnter || intent.ReadOnly)
                    return Decision(Operation.Stop,"Укажи от двух до четырёх полей и точные значения в кавычках. Отправлять форму не буду.");
                if(view!=null) {
                    var fields=permit==null?null:permit.PrepareForm(view);
                    if(fields==null)
                        return Decision(Operation.Stop,"Не удалось проверить все поля. Остановился, чтобы не затронуть другие данные.");
                    int count=permit.CompletedFields;
                    if(count==fields.Length) return Decision(Operation.Done,"Сверил все поля с твоей просьбой. Форму не отправлял.");
                    return Decision(Operation.Type,intent.Fields[count].Value,fields[count]);
                }
            }
            // After OCR, an empty observation is neither evidence of success
            // nor a reason to guess. A first, unscanned view can still request OCR.
            if(view!=null && view.Visual && view.Controls.Count==0 && !intent.ReadOnly) {
                if(Loading(view)) return Decision(Operation.Wait,"Жду загрузки страницы…");
                return Decision(Operation.Stop,"Не вижу в окне подписей или элементов управления. Остановился. Открой нужный раздел и попробуй снова.");
            }
            if(view==null && past.Count==0) {
                var suggestion=WindowDecision(apps);
                if(suggestion!=null) return suggestion;
            }
            if(intent.ExactDraft || intent.Addressed) return null;
            var playback=permit==null?PlaybackGoal.Read(intent.Request):permit.Playback;
            if(view==null) {
                if(PictureRequest.UseFront(intent) || intent.Fields!=null) {
                    var windows=apps.Where(a=>a.Current && a.Window!=IntPtr.Zero).ToArray();
                    if(windows.Length==1) return Decision(Operation.Open,"",null,windows[0]);
                    return Decision(Operation.Ask,"Не вижу одного активного окна. Какое приложение выбрать?");
                }
                // An unqualified follow-up belongs to the foreground window,
                // subject to a new approval. Never guess a random installed app.
                if(playback!=null && playback.UseForeground) {
                    var focus=apps.Where(a=>a.Current && a.Window!=IntPtr.Zero).ToArray();
                    if(focus.Length==1) return Decision(Operation.Open,"",null,focus[0]);
                    return Decision(Operation.Ask,"В каком приложении открыт плеер?");
                }
                return null;
            }
            if(intent.ReadOnly) {
                string first=Regex.Split(view.Title??"",@"\s+[|—–-]\s+")[0];
                if(Mini.Clean(first).Length>=2 && request.Contains(" "+Mini.Clean(first)+" "))
                    return Decision(Operation.Done,"Открыто окно «"+Short(first,120)+"». Ничего не менял.");
                return Decision(Operation.Ask,"Оставил окно без изменений. Что проверить на экране?");
            }
            if(playback==null && !view.Visual && !intent.Negated && (permit==null || !permit.HasDraft)) {
                var opened=permit==null?null:permit.OpenedDestination(view);
                if(opened!=null) return Decision(Operation.Done,"Открыто «"+opened+"».");
                if(permit!=null && permit.Navigation!=null) {
                    var choice=SectionProposal(permit);
                    if(choice!=null) return choice;
                }
                // A disabled requested target is not an invitation to try
                // another command. Never treat it as evidence of success.
                var unavailable=view.Controls.FirstOrDefault(c=>!c.Enabled && !c.Visual && (c.Clickable || c.Edit) &&
                    intent.Named(c.Name) && !past.Contains("Нажать «"+c.Name+"»") && !view.Controls.Any(d=>d.Enabled && !d.Visual &&
                        (d.Clickable || d.Edit) && TaskText.Same(c.Name,d.Name)));
                if(unavailable!=null) return Decision(Operation.Ask,"Элемент «"+unavailable.Name+"» недоступен. Как продолжить?");
                if(intent.SearchQuote.Length>0 && !view.Truncated && permit!=null &&
                    !view.Controls.Any(c=>c.Edit && !c.Search && TaskText.Same(c.Value,intent.SearchQuote)) &&
                    !view.Controls.Any(c=>!c.Visual && c.Enabled && !c.Edit && c.Clickable && TaskText.Same(c.Name,intent.SearchQuote))) {
                    var searches=view.Controls.Where(c=>c.Enabled && !c.Visual && c.Search).ToArray();
                    if(searches.Length>1) return Decision(Operation.Ask,"Вижу несколько полей поиска. Уточни, какое нужно.");
                    if(searches.Length==1 && searches[0].Value=="" && !past.Any(s=>s.StartsWith("Ввести ")))
                        return Decision(Operation.Type,intent.SearchQuote,searches[0]);
                }
            }
            if(permit!=null && permit.HasDraft && !intent.Send && !intent.ExplicitEnter &&
                (intent.FinalTyping && permit.Draft==intent.Payload ||
                 !Regex.IsMatch(Mini.Clean(intent.Instruction),@"\b(затем|потом|далее|нажми|сохрани|и|then|click|save|and)\b"))) {
                var written=permit.CheckedDraft(view);
                if(written==null || intent.FieldLabel!="" && !intent.MatchesField(written))
                    return Decision(Operation.Stop,"Не смог сверить введённый текст. Проверь поле в приложении.");
                return Decision(Operation.Done,"Проверил текст в поле. Enter не нажимал.");
            }
            if(intent.FieldLabel!="" && intent.Payload!="" && permit!=null && !permit.HasDraft) {
                var fields=view.Controls.Where(intent.MatchesField).ToArray();
                if(fields.Length>1)
                    return Decision(Operation.Ask,"Вижу несколько полей с таким названием. В какое ввести текст?");
                if(fields.Length==1) {
                    var field=fields[0];
                    if(view.Truncated || view.Visual || !field.Enabled || field.Value!="" ||
                        String.IsNullOrEmpty(field.Key) || view.Controls.Count(c=>c.Key==field.Key)!=1 ||
                        intent.AfterNavigation && !permit.Appeared(field))
                        return Decision(Operation.Ask,"Не могу подтвердить, что нужное поле открыто и пусто. Уточни, куда ввести текст.");
                    // This is a proposal only. Writing still needs explicit review.
                    return Decision(Operation.Type,intent.Payload,field);
                }
                if(view.Controls.Any(c=>c.Edit && !c.Search))
                    return Decision(Operation.Ask,"Не вижу поля с таким названием. Как оно подписано?");
            }
            if(intent.Payload!="" && !intent.Send && !intent.ExplicitEnter && !view.Truncated &&
                !view.Visual && !view.Controls.Any(c=>c.Edit && c.Search)) {
                var editors=view.Controls.Where(c=>c.Edit && !c.Visual && c.Enabled).ToArray();
                if(editors.Length==1 && editors[0].Value!="")
                    return Decision(Operation.Ask,"В поле уже есть текст. Оставил его как есть. Где нужно написать?");
                // If the previous step opened one new editor and this task
                // ends in an exact quotation, offer that field, not a toolbar
                // command. The ordinary field review is still mandatory.
                if(editors.Length==1 && intent.FinalTyping && !intent.Negated && permit!=null &&
                    !permit.HasDraft && permit.Appeared(editors[0]) && editors[0].Value=="")
                    return Decision(Operation.Type,intent.Payload,editors[0]);
            }
            if(playback!=null && permit!=null) {
                var button=PlaybackGoal.Controls(view);
                var pressed=permit.Pressed;
                if(pressed!=null) {
                    // A player may remount its button. A new opposite label alone
                    // in a different part of the window is not evidence.
                    if(!view.Truncated && !view.Visual && playback.Here(view) && button.Length==1 &&
                        !playback.Desired(button[0]) && (button[0].Key==pressed.Key ||
                        !pressed.Box.IsEmpty && pressed.Box.Width>=3 && pressed.Box==button[0].Box))
                        return Decision(Operation.Done,"Кнопка «"+pressed.Name+"» сменилась на «"+button[0].Name+"».");
                    return Decision(Operation.Wait,"Проверяю состояние плеера…");
                }
                if(Loading(view)) return Decision(Operation.Wait,"Жду загрузки страницы…");
                if(permit.ChoseTab && !playback.Titled(view)) return Decision(Operation.Wait,"Жду открытия вкладки…");
                if(playback.Here(view)) {
                    if(button.Length>1)
                        return Decision(Operation.Ask,"Вижу несколько кнопок плеера. Уточни, какую запись ты имеешь в виду.");
                    if(button.Length==1) {
                        var target=button[0];
                        if(!playback.Desired(target)) {
                            if(view.Truncated || view.Visual) return Decision(Operation.Stop,"Вижу только часть окна. Проверь плеер вручную.");
                            return Decision(Operation.Done,"В плеере уже видна кнопка «"+target.Name+"». Ничего не нажимал.");
                        }
                        if(past.Any(s=>s=="Нажать «"+target.Label+"»"))
                            return Decision(Operation.Wait,"Проверяю состояние плеера…");
                        return Decision(Operation.Click,"",target);
                    }
                    return Decision(Operation.Wait,"Ищу кнопку «"+playback.Button+"»…");
                }
                // A different page can contain an unrelated player. Do not
                // press its buttons. Prefer the requested visible destination.
                var tabs=playback.MatchingTabs(view);
                if(tabs.Length>1) return Decision(Operation.Ask,"Вижу несколько вкладок с этим названием. Уточни, какая нужна.");
                if(tabs.Length==1 && playback.CanSelect(view,tabs[0])) return Decision(Operation.Click,"",tabs[0]);
                string destination=playback.Destination(view.App);
                var links=view.Controls.Where(c=>c.Enabled && c.Clickable && !c.Selected && !c.Edit &&
                    !c.Visual && PlaybackGoal.Role(c)==0 && PlaybackGoal.SameName(c.Name,destination)).ToArray();
                if(links.Length>1) return Decision(Operation.Ask,"Уточни название. В этом окне несколько совпадений.");
                if(links.Length==1) {
                    var link=Decision(Operation.Click,"",links[0]);
                    if(past.Contains(link.Trace)) return Decision(Operation.Wait,"Жду перехода…");
                    return link;
                }
            }
            // The label in a direct click request must be unique across the
            // entire observation, including controls beyond the prompt budget.
            var named=Regex.Match(intent.Request,@"^\s*(?:нажми|нажать|click|press)\s+(?:на |кнопку )?[«""]?([^«»""\r\n]{1,100}?)[»""]?[.!]?\s*$",RegexOptions.IgnoreCase);
            if(named.Success && !intent.Negated) {
                string label=named.Groups[1].Value;
                // Ambiguity also matters for actions which always require review.
                var matching=view.Controls.Where(c=>c.Enabled && c.Clickable && !c.Edit && !c.Visual &&
                    TaskText.Same(c.Name,label)).ToArray();
                if(matching.Length>1) return Decision(Operation.Ask,"Вижу несколько элементов «"+label+"». Уточни, какой нужен.");
                if(matching.Length==0 && !view.Truncated && !view.Visual && !Loading(view) &&
                    !view.Controls.Any(c=>c.Scroll || c.Visual) &&
                    (intent.Request.Contains("«"+label+"»") || intent.Request.Contains("\""+label+"\"")))
                    return Decision(Operation.Ask,"Не вижу кнопки с такой подписью. Как она называется в этом окне?");
                if(matching.Length==1 && !matching[0].Record && TaskText.SafeName(label) &&
                    !TaskText.SubmitButton(matching[0]) && !past.Contains("Нажать «"+label+"»"))
                    return Decision(Operation.Click,"",matching[0]);
            }
            if(!intent.Negated && view.Controls.Where(c=>c.Enabled && c.Clickable && !c.Edit &&
                !c.Visual && intent.Named(c.Name)).GroupBy(c=>c.Name,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))
                return Decision(Operation.Ask,"В этом окне несколько элементов с одним названием. Уточни, какой нужен.");
            return null;
        }
    }
}
