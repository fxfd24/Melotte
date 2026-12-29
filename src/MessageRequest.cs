using System;
using System.Text.RegularExpressions;

namespace Orbit {
    sealed partial class TaskText {
        // Extract spans from the original request, before intent normalization strips
        // punctuation and emoji. The parser knows nothing about application controls.
        // Markers are rejected in the source and only exist while matching the sentence.
        const string Literal="\u0001", Contact="\u0002";
        const string Word=@"[\p{L}\d][\p{L}\d._-]{0,49}";
        const string Program=@"(?:в|через|in|via|on)\s+(?:приложении\s+)?(?<program>(?!чат(?:е|а)?\b|переписк[уе]\b)"+Word+@"(?:\s+desktop)?)";
        const string Address=@"(?:(?:в\s+)?(?:чат[еа]?|переписк[уе])(?:\s+с)?|контакту|для|пользователю|(?:in\s+)?chat(?:\s+with)?|to)\s+";
        const string Name=@"(?<who>"+Contact+"|"+Word+@")(?![\p{L}\d._-])";
        const string Destination=@"(?:"+Address+@")?"+Name;
        const string Action=@"(?:отправь(?:те)?|отправить|отправляй|пошли|вышли|напиши(?:те)?|написать|введи|send|write)\s+";
        const string Message=@"(?:(?:сообщение|текст|эмодзи|смайл(?:ик)?|message)\s*[:—-]?\s*)?"+Literal;
        const string OptionalProgram=@"(?:\s+"+Program+@")?";
        const string Prefix=@"(?:" + Brand.Agent + @",?\s+)?(?:пожалуйста,?\s+)?(?:(?:мне\s+)?(?:надо|нужно)\s+)?";
        const string Before=@"(?:"+Program+@",?\s+)?";
        // Recognize a single sentence, not an instruction queue. The optional
        // app is a search hint only. The addressee must occur explicitly once.
        const string Join=@"(?:,\s*|\s+)(?:(?:и|and)\s+)?";
        const string Launch=@"(?:(?:открой(?:те)?|открыть|запусти(?:ть)?|open)\s+(?:приложение\s+)?"+
            @"(?!(?:в|чат[еа]?|переписк[уе]|через|мне|на|для|с|in|chat)\b)(?<program>"+Word+@"(?:\s+desktop)?)"+
            @"(?:\s+на\s+(?:(?:мо[её]м|этом)\s+)?(?:пк|компьютере|компе))?"+Join+@")?";
        const string Find=@"(?:открой(?:те)?|открыть|найди(?:те)?|найти|open|find)\s+(?:там\s+)?"+Before;
        const string Locate=@"(?:"+Find+@")?";
        // A bare destination is unambiguous in "open in X Y and send there"
        // only with an explicit app and a back-reference to the destination.
        const string NamedPlace=@"(?<place>"+Find+Name+OptionalProgram+Join+Action+
            @"(?:туда|в\s+этот\s+чат|there)\s+"+Message+@")";
        const string Reference=@"(?:(?:ему|ей|туда|в\s+этот\s+чат)\s+)?";
        // An explicit chat marker or an unquoted symbol can precede a bare name.
        // A quotation can otherwise be mistaken for an address. Multiple-word names
        // must be quoted here. The original, longer quoted task form remains valid.
        static readonly Regex sentence=new Regex(@"\A"+Prefix+Launch+Before+
            @"(?:"+Action+Before+@"(?:"+
                Message+@"\s+"+Before+@"(?:"+Address+Name+@"|(?<bare>"+Name+@"))"+OptionalProgram+@"|"+
                Destination+OptionalProgram+@"(?:\s*[:,—]\s*|\s+)"+Message+OptionalProgram+
            @")|"+Locate+Address+Name+OptionalProgram+Join+Action+Reference+Message+"|"+NamedPlace+
            @")\s*[.!]?\z",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(100));

        // Preserve the actual UTF-16 sequence including VS16, paired regional
        // indicators and skin tones. Do not silently add an emoji selector or
        // turn a word into a character. The regular plain-text safety rules stay on.
        const string Symbol=@"(?:[\u2300-\u23ff\u25a0-\u27bf\u2b00-\u2bff]|\ud83c[\udc00-\udfff]|\ud83d[\udc00-\udeff]|\ud83e[\udd00-\udfff])[\ufe0e\ufe0f]?";
        static readonly Regex symbols=new Regex(Symbol+@"(?:[ ]?"+Symbol+@")*");
        static readonly Regex reserved=new Regex(@"\A(?:мне|меня|мной|нам|нас|вами|ним|ними|ней|ему|ей|им|ее|её|него|неё|нее|его|это|их|себе|туда|там|чат[еа]?|сообщение|текст|эмодзи|смайл(?:ик)?|пожалуйста|для|через|всем|группу|никому|контакту|пользователю|chat|message|him|her|it|them|me|everyone)\z",RegexOptions.IgnoreCase);
        public readonly string ApplicationHint="";
        public readonly bool Addressed,HasSymbol;

        // A clarification can identify the same target, never widen a grant or
        // change a quoted message. Changing the task needs a fresh review.
        public bool AcceptsClarification(string reply) {
            if(String.IsNullOrWhiteSpace(reply) || reply.Length>200 ||
                Regex.IsMatch(reply,@"[\p{Cc}\p{Cf}\u2028\u2029]|\b(?:отмена|отмени|стоп|нет|cancel|stop|no)\b",RegexOptions.IgnoreCase)) return false;
            if(!ExactDraft) return true;
            return Same(reply,Recipient) || Same(reply,ApplicationHint) ||
                Regex.IsMatch(reply,@"\A(?:да|верно|точно|yes|correct)[.!]?\z",RegexOptions.IgnoreCase);
        }
        public bool UnclearSymbol {get{return HasSymbol && !ExactDraft && (Send || Negated);}}

        sealed class Parts {
            public string Recipient,Payload,Instruction,Program;
        }
        static Parts SplitMessage(string source,MatchCollection quoted) {
            if(source.Length>900 || quoted.Count>2 || Regex.IsMatch(source,@"[\p{Cc}\p{Cf}\u2028\u2029]")) return null;
            // Each candidate is either a whole quotation or a whole symbol run.
            // If two interpretations fit, neither is eligible for automatic preparation.
            Parts result=null;
            foreach(MatchCollection group in new[]{quoted,symbols.Matches(source)}) {
                if(group.Count>2) continue;
                foreach(Match part in group) {
                    bool isQuote=group==quoted;
                    string payload=isQuote?Quoted(part):part.Value;
                    if(String.IsNullOrWhiteSpace(payload) || payload.Trim()!=payload) continue;
                    string mask=source.Remove(part.Index,part.Length).Insert(part.Index,Literal);
                    var names=quotes.Matches(mask);
                    if(names.Count>1 || names.Count!=quoted.Count-(isQuote?1:0)) continue;
                    string name=names.Count==1?Quoted(names[0]):"";
                    if(name.Contains(Literal)) continue;
                    string form=quotes.Replace(mask,Contact).Trim();
                    Match match;
                    try {match=sentence.Match(form);} catch(RegexMatchTimeoutException) {return null;}
                    if(!match.Success || match.Groups["program"].Captures.Count>1) continue;
                    if(match.Groups["bare"].Success && isQuote) continue;
                    if(match.Groups["place"].Success && (!match.Groups["program"].Success ||
                       Regex.IsMatch(match.Groups["program"].Value,@"\A(?:приложении|приложение|пк|чате|этом)\z",RegexOptions.IgnoreCase))) continue;
                    string who=match.Groups["who"].Value;
                    bool explicitName=who==Contact;
                    if(explicitName) who=name;
                    if(!SafeName(who) || !explicitName && reserved.IsMatch(who)) continue;
                    if(result!=null) return null;
                    result=new Parts {Recipient=who,Payload=payload,Program=match.Groups["program"].Value,
                        Instruction=source.Remove(part.Index,part.Length).Trim()};
                }
            }
            return result;
        }
    }
}
