using System;
using System.Linq;
using System.Windows;
using System.Windows.Documents;

namespace Orbit {
    partial class Island {
        const string RecipeSample="### Салат на двоих\n\n1. **Овощи**\n   * Нарежь огурец и два помидора.\n   * Добавь тонкие кольца лука.\n\n"+
            "2. **Заправка**\n   * Смешай оливковое масло с лимонным соком.\n   * Добавь щепотку *орегано* и перемешай.";
        void CheckReplyFormatting() {
            string readable=ReplyMarkup.Plain(RecipeSample);
            Assert(!readable.Contains("*") && !readable.Contains("#") && readable.Contains("1. Овощи") &&
                readable.Contains("2. Заправка") && readable.Contains("– Нарежь"),"Structured lists and clean text copy");
            string code="2 * 3 = 6\nx**2\n`*.csv`\n```python\n  x = a ** 2\n  y = x * 3\n```";
            string plain=ReplyMarkup.Plain(code);
            Assert(plain.Contains("2 * 3") && plain.Contains("x**2") && plain.Contains("*.csv") &&
                plain.Contains("  x = a ** 2") && plain.Contains("  y = x * 3") && !plain.Contains("`"),"Keep formulas, spacing, inline and fenced code");
            Assert(ReplyMarkup.Plain(@"C:\Data\*.txt")==@"C:\Data\*.txt" && ReplyMarkup.Plain(@"\\host\folder")==@"\\host\folder" &&
                ReplyMarkup.Plain(@"file_name_here \* проба")=="file_name_here * проба","Paths and literal characters");
            string example="**жирный и *курсив***, __ещё__ и ~~лишнее~~";
            Assert(ReplyMarkup.Plain(example)=="жирный и курсив, ещё и лишнее","Nested emphasis");
            Assert(ReplyMarkup.Plain("`**звёзды**`")=="**звёзды**" && ReplyMarkup.Plain("2 * 3 * 4")=="2 * 3 * 4" &&
                ReplyMarkup.Plain("без пары *")=="без пары *","Ordinary stars and unmatched marks");
            var view=new ReplyView("### План\n\n1. **М",true,Accent);
            var heading=view.Document.Blocks.FirstBlock;
            Assert(!view.VisibleText.Contains("*") && view.VisibleText.Contains("М"),"Partial formatting hidden while streaming");
            string full="### План\n\n1. **Модель**\n   * Открой `Atleyra.exe`";
            for(int i="### План\n\n1. **М".Length;i<=full.Length;i++) view.RenderText(full.Substring(0,i),true);
            view.RenderText(full,false);
            var items=view.Document.Blocks.OfType<Paragraph>().ToArray();
            Assert(items.Length==3 && heading==items[0] && items[0].FontSize>items[1].FontSize &&
                items[1].Inlines.OfType<Run>().Any(r=>r.Text=="Модель" && r.FontWeight==FontWeights.Bold) &&
                !view.VisibleText.Contains("*") && view.VisibleText.Contains("Atleyra.exe"),"Stream retains earlier blocks and actual bold text");
            string untrusted="<Button Command=\"Paste\"/> ![pic](file:///unused.png)";
            view.RenderText(untrusted,false);
            Assert(view.VisibleText.Trim()==untrusted && view.Document.Blocks.OfType<Paragraph>().All(p=>p.Inlines.All(i=>i is Run)),
                "Untrusted markup is text only");
            string many=String.Concat(Enumerable.Repeat("* пункт\n",1500));
            Assert(ReplyMarkup.Rows(many).Count<=257 && ReplyMarkup.Plain(many).Contains("пункт"),"Bounded reply rendering");
            SetChatDimensions(394,604);ZoomChat(100);NewChat();
            Ask("Как быстро приготовить салат?");
            ChatBook.Current.Add(new Message(false,RecipeSample,"Локальная модель","model"));
            ChatPaint();Snapshot("formatted");
            Assert(ChatBook.Current.Messages.Last().Text==RecipeSample,"Original message preserved in context");
            SetChatDimensions(554,680);ZoomChat(120);Snapshot("formatted-wide");
            NewChat();Ask("Покажи пример кода");
            ChatBook.Current.Add(new Message(false,"### Площадь круга\nИспользуй `math.pi` для числа π.\n\n```python\nfrom math import pi\nr = 3\narea = pi * r ** 2\nprint(area)\n```\n\n> Для радиуса 3 получится примерно 28,27.","Локальная модель","model"));
            ChatPaint();SetChatDimensions(394,604);ZoomChat(100);Snapshot("formatted-code");NewChat();
        }
    }
}
