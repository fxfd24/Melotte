using System;
using System.Collections.Generic;

namespace Orbit {
    // v2 is deliberately a finite vocabulary: five choices followed by four
    // permutations. A hidden key is encoded as id+5 and keeps its position.
    sealed class IslandLayout {
        internal const string Standard="00000-0123-0123-012-012";
        internal const int Dock=0,Header=1,Player=2,Chat=3;
        internal static readonly string[] Groups={"Вкладки","Шапка","Плеер","Чат"};
        internal static readonly string[][] Items={
            new[]{"Плеер","Время","Файлы","Система"},
            new[]{"Часы","Дата","Заряд","Закрепить"},
            new[]{"Назад","Пуск и пауза","Вперёд"},
            new[]{"История","Новый чат","Закрепить"}
        };
        static readonly int[] start={6,11,16,20};
        internal readonly string Code;
        IslandLayout(string value) {Code=value;}
        internal bool AtTop {get{return Option(0)==1;}}
        internal int Labels {get{return Option(1);}}
        internal int Alignment {get{return Option(2);}}
        internal bool SongFirst {get{return Option(3)==1;}}
        internal int Surface {get{return Option(4);}}
        internal int Option(int field) {return Code[field]-'0';}
        internal int At(int group,int slot) {return Option(start[group]+slot)%5;}
        internal bool Shown(int group,int slot) {return Option(start[group]+slot)<5;}
        internal int[] Visible(int group) {
            var keys=new List<int>();
            for(int k=0;k<Items[group].Length;k++) if(Shown(group,k)) keys.Add(At(group,k));
            return keys.ToArray();
        }
        internal static IslandLayout Decode(string code) {
            if(code==null || code.Length!=Standard.Length) return null;
            for(int i=0;i<5;i++) if(code[i]<'0' || code[i]>"12212"[i]) return null;
            for(int g=0;g<start.Length;g++) {
                if(code[start[g]-1]!='-') return null;
                int seen=0,visible=0;
                for(int j=0;j<Items[g].Length;j++) {
                    int n=code[start[g]+j]-'0';
                    if(n<0 || n>8 || n%5>=Items[g].Length || (seen&(1<<(n%5)))!=0) return null;
                    seen|=1<<(n%5);
                    if(n<5) visible++;
                }
                if((g==Dock || g==Player) && visible==0) return null;
            }
            return new IslandLayout(code);
        }
        internal static IslandLayout Load(string code) {return Decode(code)??new IslandLayout(Standard);}
        internal IslandLayout Change(int field,int choice) {
            var chars=Code.ToCharArray();chars[field]=(char)('0'+choice);
            return Decode(new String(chars))??this;
        }
        internal IslandLayout Toggle(int group,int slot) {
            return Change(start[group]+slot,At(group,slot)+(Shown(group,slot)?5:0));
        }
        internal IslandLayout Move(int group,int slot,int by) {
            if(slot+by<0 || slot+by>=Items[group].Length) return this;
            var chars=Code.ToCharArray();
            int i=start[group]+slot;char key=chars[i];chars[i]=chars[i+by];chars[i+by]=key;
            return new IslandLayout(new String(chars));
        }

        // One source for widget geometry, studio previews and hit-test checks.
        internal double MusicX(int count) {
            double width=(count-1)*75+58;
            return Alignment==0?(360-width)*.5:Alignment==1?4:356-width;
        }
        internal static double TransportWidth(int count) {return 48+(count-1)*46;}
    }
    sealed class IslandTheme {
        internal readonly string Layout;
        internal readonly int Palette,Wall;
        internal string Name {get{return IslandLook.Skies[Wall];}}
        IslandTheme(int palette,int wall,string layout) {
            Palette=palette;Wall=wall;Layout=layout;
        }
        // Never reorder the wallpaper numbers. Older links depend on them.
        internal static readonly IslandTheme[] All={
            new IslandTheme(0,0,IslandLayout.Standard),
            new IslandTheme(2,1,"11001-0123-0173-012-012"),
            new IslandTheme(0,2,"12110-2301-1023-012-017"),
            new IslandTheme(6,3,"00102-1023-0128-012-017"),
            new IslandTheme(1,4,"01212-0312-0623-012-102"),
            new IslandTheme(4,5,"01011-0178-0678-012-517"),
            new IslandTheme(7,6,"00001-0132-0213-012-021"),
            new IslandTheme(8,7,"11201-3021-2013-012-102"),
            new IslandTheme(9,8,"02112-0213-0173-012-017"),
            new IslandTheme(1,9,"00002-0123-0123-012-012"),
            new IslandTheme(4,10,"11001-0312-0123-012-012"),
            new IslandTheme(5,11,"01201-3012-0123-012-102"),
            new IslandTheme(2,12,"10101-0123-0123-012-012"),
            new IslandTheme(0,13,"01212-0132-0173-012-012"),
            new IslandTheme(6,14,"01100-0123-0123-012-012")
        };
        internal void Style(IslandLook look) {
            look.Paint=null;look.Palette=Palette;look.Wall=Wall;look.Layout=IslandLayout.Load(Layout);
        }
        internal bool Matches(IslandLook look) {
            return look!=null && look.Paint==null && look.Palette==Palette && look.Wall==Wall && look.Layout.Code==Layout;
        }
        internal static string Label(IslandLook look) {
            if(look.Paint!=null) return look.Paint.Title;
            foreach(var theme in All) if(theme.Matches(look)) return theme.Name;
            return "Свой стиль";
        }
    }
}
