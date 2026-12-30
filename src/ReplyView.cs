using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Kind=Orbit.ReplyMarkup.Kind;
using Tone=Orbit.ReplyMarkup.Style;
using Row=Orbit.ReplyMarkup.Row;

namespace Orbit {
    // Keep the text selectable. During generation only the changing tail of the
    // answer is repainted. Zoom changes typography without replacing any runs.
    sealed class ReplyView : RichTextBox {
        static readonly FontFamily mono=new FontFamily("Consolas, Courier New");
        static Brush panel {get{return UI.Tone("#1D202B","#DBE8F8");}}
        static Brush code {get{return UI.Tone("#A9F2ED","#005861");}}
        static Brush muted {get{return UI.Tone("#C1C9DB","#2A3B5C");}}
        static Brush divider {get{return UI.Tone("#3C4355","#BDC9DB");}}
        readonly Brush accent;
        List<Row> rows=new List<Row>();
        bool writing;
        internal ReplyView(string text,bool partial,Brush tint) {
            accent=tint;
            IsReadOnly=true;IsDocumentEnabled=false;IsUndoEnabled=false;
            IsReadOnlyCaretVisible=false;AcceptsReturn=true;
            BorderThickness=Padding=new Thickness(0);
            Background=UI.Clear;Foreground=UI.White;
            VerticalScrollBarVisibility=HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
            FontFamily=new FontFamily("Segoe UI");FontSize=15.5;
            Document=new FlowDocument {PagePadding=new Thickness(0),FontFamily=FontFamily,FontSize=FontSize,
                Foreground=Foreground,TextAlignment=TextAlignment.Left,IsHyphenationEnabled=false};
            RenderText(text,partial);
        }
        internal void RenderText(string text,bool partial) {
            var next=ReplyMarkup.Rows(text);
            int keep=0;
            while(keep<rows.Count && keep<next.Count && rows[keep].Same(next[keep])) {
                bool wasTail=writing && keep==rows.Count-1,tail=partial && keep==next.Count-1;
                if(wasTail!=tail) break;
                keep++;
            }
            if(keep==rows.Count && keep==next.Count) {writing=partial;return;}
            using(DeclareChangeBlock()) {
                for(int i=rows.Count;i>keep;i--) Document.Blocks.Remove(Document.Blocks.LastBlock);
                for(int i=keep;i<next.Count;i++) {
                    var paragraph=MakeParagraph(next[i],partial && i==next.Count-1);
                    Fit(paragraph,next[i],i);
                    Document.Blocks.Add(paragraph);
                }
            }
            rows=next;writing=partial;
        }
        Paragraph MakeParagraph(Row row,bool partial) {
            var p=new Paragraph();
            if(row.Type==Kind.Heading) p.FontWeight=FontWeights.SemiBold;
            if(row.Type==Kind.Rule || row.Type==Kind.Quote) {
                bool quote=row.Type==Kind.Quote;
                p.BorderBrush=quote?accent:divider;
                p.BorderThickness=quote?new Thickness(2,0,0,0):new Thickness(0,1,0,0);
                if(quote) {p.Padding=new Thickness(10,0,2,0);p.Foreground=muted;}
            }
            if(row.Type==Kind.Code) {p.Padding=new Thickness(10,7,10,7);p.Background=panel;}
            bool marker=row.Prefix.Length>0;
            ReplyMarkup.Emit(row,delegate(string text,Tone tone) {
                if(text.Length==0) return;
                var run=new Run(text);
                if(marker) {run.Foreground=accent;marker=false;}
                if((tone&Tone.Strong)!=0) run.FontWeight=FontWeights.Bold;
                if((tone&Tone.Emphasis)!=0) run.FontStyle=FontStyles.Italic;
                if((tone&Tone.Strike)!=0) run.TextDecorations=TextDecorations.Strikethrough;
                if((tone&Tone.Code)!=0) {
                    run.FontFamily=mono;run.Foreground=code;run.Background=panel;
                    Typography.SetStandardLigatures(run,false);
                }
                p.Inlines.Add(run);
            },partial);
            return p;
        }
        void Fit(Paragraph p,Row row,int index) {
            double font=Document.FontSize;
            bool item=row.Type==Kind.Item,head=row.Type==Kind.Heading;
            double size=head?font*(row.Level<2?1.26:row.Level==2?1.17:1.1):
                row.Type==Kind.Rule?1:row.Type==Kind.Code?font*.96:font;
            double above=index==0?0:head || row.Gap?font*.68:item?font*.29:font*.08;
            double hanging=item?font*(row.Prefix=="– "?.88:.52*row.Prefix.Length):0;
            double left=item?hanging+row.Level*font*.81:0;
            p.FontSize=size;p.LineHeight=size*(head?1.33:1.41);
            p.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
            p.Margin=new Thickness(left,above,0,row.Type==Kind.Rule?6:1);
            p.TextIndent=-hanging;
        }
        internal void SizeText(double size) {
            if(Document.FontSize==size) return;
            FontSize=Document.FontSize=size;
            int n=0;
            foreach(Paragraph p in Document.Blocks) {
                if(n>=rows.Count) break;
                Fit(p,rows[n],n);n++;
            }
        }
        internal string VisibleText {get{return new TextRange(Document.ContentStart,Document.ContentEnd).Text;}}
    }
}
