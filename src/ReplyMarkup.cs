using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Orbit {
    // Reply text is data. The renderer consumes this small set of styles, never
    // XAML, HTML, external images, commands or navigable URLs from a model.
    static class ReplyMarkup {
        [Flags] internal enum Style { Plain=0,Strong=1,Emphasis=2,Code=4,Strike=8 }
        internal enum Kind { Body,Heading,Item,Quote,Code,Rule }
        internal sealed class Row {
            internal Kind Type;
            internal bool Gap;
            internal int Level;
            internal string Prefix="",Text="";
            internal bool Same(Row other) {
                return Type==other.Type && Gap==other.Gap && Level==other.Level &&
                    Prefix==other.Prefix && Text==other.Text;
            }
        }
        static readonly Regex item=new Regex(@"^(?<space>[ \t]*)(?<marker>[-+*•]|[0-9]{1,6}[.)])[ \t]+(?<value>.*)$");
        static readonly Regex heading=new Regex(@"^(#{1,6})[ \t]+(.+)$");
        static readonly Regex rule=new Regex(@"^(?:(?:\*[ \t]*){3,}|(?:-[ \t]*){3,}|(?:_[ \t]*){3,})$");
        static int Repeated(string text,int pos,char c) {
            int end=pos;
            while(end<text.Length && text[end]==c) end++;
            return end-pos;
        }
        internal static List<Row> Rows(string source) {
            string[] lines=source.Replace("\r\n","\n").Replace('\r','\n').Split('\n');
            var rows=new List<Row>();
            bool gap=false;string fence=null;
            var code=new StringBuilder();int codeLines=0;
            for(int i=0;i<lines.Length;i++) {
                string raw=lines[i],s=raw.Trim();
                if(fence!=null) {
                    if(s.StartsWith(fence,StringComparison.Ordinal) && Repeated(s,0,fence[0])==s.Length) {
                        rows.Add(new Row{Type=Kind.Code,Text=code.ToString(),Gap=true});
                        code.Clear();codeLines=0;gap=true;fence=null;
                    } else {
                        if(codeLines++>0) code.Append('\n');
                        code.Append(raw);
                    }
                    continue;
                }
                if(s.Length==0) {gap=true;continue;}
                // Bound the number of WPF blocks even on a response made of single-character lines.
                if(rows.Count>=256) {
                    rows.Add(new Row{Text=String.Join("\n",lines,i,lines.Length-i),Gap=gap});break;
                }
                if(s.StartsWith("```",StringComparison.Ordinal) || s.StartsWith("~~~",StringComparison.Ordinal)) {
                    int n=Repeated(s,0,s[0]);
                    if(s.IndexOf(s[0],n)<0) {fence=s.Substring(0,n);continue;}
                }
                var row=new Row {Text=s,Gap=gap};gap=false;
                var h=heading.Match(s);var bullet=item.Match(raw);
                if(h.Success) {
                    row.Type=Kind.Heading;row.Level=h.Groups[1].Length;
                    row.Text=Regex.Replace(h.Groups[2].Value,@"[ \t]+#+$","");
                } else if(rule.IsMatch(s)) {
                    row.Type=Kind.Rule;row.Text="";
                } else if(bullet.Success) {
                    var marker=bullet.Groups["marker"].Value;
                    row.Type=Kind.Item;
                    row.Prefix=Char.IsDigit(marker[0])?marker+" ":"– ";
                    row.Level=Math.Min(3,(bullet.Groups["space"].Value.Replace("\t","    ").Length+1)/2);
                    row.Text=bullet.Groups["value"].Value.TrimEnd();
                } else if(s.StartsWith("> ",StringComparison.Ordinal)) {
                    row.Type=Kind.Quote;row.Text=s.Substring(2).TrimStart();
                }
                rows.Add(row);
            }
            if(fence!=null && codeLines!=0) rows.Add(new Row{Type=Kind.Code,Text=code.ToString(),Gap=true});
            return rows;
        }

        static bool Escaped(char c) {return @"\*_`~[]()#+->".IndexOf(c)>=0;}
        static bool IsEscape(string text,int i) {
            if(text[i]!='\\' || i+1>=text.Length || !Escaped(text[i+1])) return false;
            if(text[i+1]=='\\' || i>0 && text[i-1]=='\\') return false;
            // Keep path separators in Windows paths and file masks.
            for(int j=i-1;j>=0 && !Char.IsWhiteSpace(text[j]);j--)
                if(text[j]=='\\' || text[j]==':') return false;
            return true;
        }
        // Skip code spans and escaped delimiters while looking for an emphasis pair.
        static int Close(string s,int start,char symbol,int count) {
            for(int j=start;j<s.Length;j++) {
                if(symbol!='`' && IsEscape(s,j)) {j++;continue;}
                if(symbol!='`' && s[j]=='`') {
                    int n=Repeated(s,j,'`');
                    int end=Close(s,j+n,'`',n);
                    if(end<0) return -1;
                    j=end+n-1;continue;
                }
                if(s[j]!=symbol) continue;
                int length=Repeated(s,j,symbol);
                if(symbol=='`') {if(length==count) return j;}
                else if(length>=count && j>start && !Char.IsWhiteSpace(s[j-1]) &&
                    (j+length==s.Length || !Char.IsLetterOrDigit(s[j+length]))) return j+length-count;
                j+=length-1;
            }
            return -1;
        }
        internal static void Emit(Row row,Action<string,Style> write,bool streaming=false) {
            if(row.Type==Kind.Code) {write(row.Text,Style.Code);return;}
            if(row.Prefix.Length>0) write(row.Prefix,Style.Strong);
            int budget=512;
            Inline(row.Text,Style.Plain,write,0,streaming,ref budget);
        }
        static void Inline(string s,Style style,Action<string,Style> write,int depth,bool streaming,ref int budget) {
            if(depth>4 || budget<=0) {write(s,style);return;}
            int start=0;
            for(int i=0;i<s.Length && budget>0;i++) {
                char c=s[i];
                if(IsEscape(s,i)) {
                    if(i>start) write(s.Substring(start,i-start),style);
                    write(s.Substring(i+1,1),style);budget--;start=i+2;i++;continue;
                }
                if(c!='`' && c!='*' && c!='_' && c!='~') continue;
                int count=Repeated(s,i,c);
                int next=i+count;
                if(c!='`' && (count>3 || (c=='~' && count!=2) ||
                    (i>0 && Char.IsLetterOrDigit(s[i-1])) || (next<s.Length && Char.IsWhiteSpace(s[next])))) {
                    i=next-1;continue;
                }
                budget--;
                int close=Close(s,next,c,count);
                if(close<0 && !streaming) {i=next-1;continue;}
                if(i>start) write(s.Substring(start,i-start),style);
                int stop=close<0?s.Length:close;
                string inside=s.Substring(next,stop-next);
                if(c=='`') write(inside,style|Style.Code);
                else {
                    Style tone=c=='~'?Style.Strike:count==1?Style.Emphasis:
                        count==2?Style.Strong:Style.Strong|Style.Emphasis;
                    Inline(inside,style|tone,write,depth+1,streaming && close<0,ref budget);
                }
                start=stop+(close<0?0:count);
                i=start-1;
            }
            if(start<s.Length) write(s.Substring(start),style);
        }
        internal static string Plain(string source) {
            var output=new StringBuilder();
            foreach(var row in Rows(source)) {
                if(row.Type==Kind.Rule) {output.AppendLine();continue;}
                if(output.Length>0) {output.AppendLine();if(row.Gap) output.AppendLine();}
                if(row.Type==Kind.Item) output.Append(' ',row.Level*2);
                Emit(row,delegate(string s,Style style){output.Append(s.Replace("\n",Environment.NewLine));});
            }
            return output.ToString();
        }
    }
}
