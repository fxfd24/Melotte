using System;
using System.Linq;

namespace Orbit {
    sealed partial class WindowPermit {
        // A message destination is established by the title and selection,
        // never the mere presence of an empty editor. Only named composers
        // qualify for the initial grant. An unnamed editor needs a separate
        // review of the focused control, rechecked immediately before typing.
        static ControlView UniqueComposer(Scene view) {
            var fields=view.Controls.Where(c=>c.Edit && !c.Visual && c.Enabled && !c.Search).ToArray();
            var named=fields.Where(TaskText.Composer).ToArray();
            ControlView field=null;
            if(named.Length==1) field=named[0];
            else if(named.Length==0 && fields.Length==1 && fields[0].Focused &&
                String.IsNullOrEmpty(fields[0].Name)) field=fields[0];
            return field!=null && !String.IsNullOrEmpty(field.Key) &&
                view.Controls.Count(c=>c.Key==field.Key)==1?field:null;
        }

        internal ControlView EmptyComposer(Scene view) {
            if(!Text.ExactDraft || HasDraft || Submitted || !Bound(view,Text.Request) ||
                view.Truncated || !Text.AtDestination(view)) return null;
            var field=UniqueComposer(view);
            return field!=null && field.Value==""?field:null;
        }

        internal bool ConfirmField(DeskAction step) {
            return step.Op==Operation.Type && step.Item!=null && !step.Item.Search && Text.ExactDraft &&
                !TaskText.Composer(step.Item) && step.Item==EmptyComposer(step.View);
        }

        internal bool WaitForEditor(Scene view) {
            return !HasDraft && !Submitted && Bound(view,Text.Request) && !view.Truncated && Text.AtDestination(view) &&
                !view.Controls.Any(c=>c.Edit && !c.Search && !c.Visual);
        }

        // Explain an incomplete or ambiguous UI without disclosing any other
        // window text. No second insertion after a write.
        internal string ManualReason(Scene view) {
            if(!Text.ExactDraft || HasDraft || Submitted || !Bound(view,Text.Request)) return null;
            int names=view.Controls.Count(c=>c.Record && TaskText.Same(c.Name,Text.Recipient));
            if(names>1) return "Нашёл несколько чатов с таким именем. Выбери нужный чат самостоятельно.";
            if(Text.AtDestination(view)) {
                if(EmptyComposer(view)!=null) return null;
                if(view.Truncated) return "Вижу только часть окна. Не могу проверить поле сообщения.";
                var inputs=view.Controls.Where(c=>c.Edit && !c.Visual && c.Enabled && !c.Search).ToArray();
                if(inputs.Count(TaskText.Composer)>1) return "Вижу несколько полей сообщения. Выбери нужное самостоятельно.";
                if(inputs.Any(c=>!String.IsNullOrEmpty(c.Value) && (TaskText.Composer(c) || c.Focused)))
                    return "В поле уже есть текст. Оставил его без изменений.";
                if(inputs.Length==1 && String.IsNullOrEmpty(inputs[0].Name) && !inputs[0].Focused)
                    return "У поля нет подписи. Нажми в пустое поле сообщения и повтори просьбу.";
                return "Название чата совпало. Приложение не даёт проверить поле сообщения.";
            }
            if(!view.Visual || view.Controls.Any(c=>c.Enabled && (c.Scroll || c.Search && String.IsNullOrEmpty(c.Value) ||
                c.Record && c.Clickable && (!c.Selected || c.Activates) && TaskText.Same(c.Name,Text.Recipient)))) return null;
            return "Не удалось подтвердить, какой чат открыт. Проверь имя в приложении.";
        }
    }
}
