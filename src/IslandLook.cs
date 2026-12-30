using System;
using System.Windows.Media;

namespace Orbit {
    // Share only known appearance fields. Never serialize Preferences:
    // a look must never export a city, permissions, chat, a model or a file.
    sealed class IslandLook {
        const string Address="https://fxfd24.github.io/Melotte/style/#";
        internal const string Prefix=Address+"v1-",Custom=Address+"v2-",Art=Address+"v3-";
        const string SkyIDs="0123456789ABCDE";
        internal static readonly string[] Palettes={"Бирюза","Сирень","Мята","Персик","Золото","Неон","Закат","Шампань","Фуксия","Мандарин"};
        internal static readonly string[] Skies={"Тёмная","Сияние","Дождь","Лава","Космос","Горизонт","Оникс","Киберпанк","Майами","Светлая","Танки","Клатч","Кубы","Дрифт","Сакура"};
        internal static readonly string[] Views={"Айлби","Погода","Часы"};
        internal static readonly string[] Scales={"85%","100%","115%"};
        static readonly Brush[] tones={Artwork.Ink("#FFD16F"),Artwork.Ink("#95F762"),Artwork.Ink("#FF9CA4"),
            Artwork.Ink("#FFE790"),Artwork.Ink("#FF96EA"),Artwork.Ink("#FFB36B")};
        internal IslandLayout Layout=IslandLayout.Load(null);
        internal int Palette,Wall,View,Size,Player,Cover;
        internal ThemeRecipe Paint;
        internal bool Light {get{return Paint==null?Daylight(Wall):Paint.Light;}}
        internal static bool Daylight(int sky) {return sky==9 || sky==14;}
        internal string Backdrop {get{return Paint==null?Skies[Wall]:Paint.Title;}}
        static readonly Brush[] deep={
            Artwork.Ink("#005A70"),Artwork.Ink("#5337A8"),Artwork.Ink("#00603F"),Artwork.Ink("#984119"),
            Artwork.Ink("#78530A"),Artwork.Ink("#34610B"),Artwork.Ink("#A22C58"),Artwork.Ink("#70500B"),
            Artwork.Ink("#90217A"),Artwork.Ink("#9B381D")};
        internal static Brush TextInk(int id,bool day) {return day?deep[id]:Ink(id);}
        internal static Brush ButtonFill(int id,bool day) {return day?deep[id]:Fill(id);}
        internal static Brush Ink(int id) {return id<4?UI.Colors[id]:tones[id-4];}
        static Brush Foil(string a,string b,string c,double angle) {
            var strip=new LinearGradientBrush(Artwork.ColorOf(a),Artwork.ColorOf(c),angle);
            strip.GradientStops.Add(new GradientStop(Artwork.ColorOf(b),.55));
            strip.Freeze();return strip;
        }
        static readonly Brush[] faces={
            Foil("#FFC655","#FFF2AE","#F7BB56",42),Foil("#FF79EC","#DAA0FF","#69E7FF",32),Foil("#FF91AC","#FFB367","#FFDF75",54)};
        static readonly Brush[] borders={
            Foil("#95612C","#F8DE90","#654322",25),Foil("#46BEEC","#AF54EF","#F650A6",39),Foil("#FFB94B","#C44C78","#7444A0",52)};
        static readonly Brush quiet=Artwork.Ink("#393C45");
        internal static Brush Trim(int id) {return id<7?quiet:borders[id-7];}
        internal static Brush Fill(int id) {return id<7?Ink(id):faces[id-7];}
        internal static Brush Fill(Brush accent) {
            for(int i=7;i<Palettes.Length;i++) if(accent==Ink(i)) return Fill(i);
            return accent;
        }
        internal static int ColorIndex(Preferences p) {return p.Tone==0?p.Accent:3+p.Tone;}
        internal static IslandLook From(Preferences p) {
            return new IslandLook {Paint=ThemeRecipe.Parse(p.SceneCode),Palette=ColorIndex(p),Wall=p.Wall,View=p.Appearance,Size=p.Scale,Player=p.MusicLook,Cover=p.CoverStyle,Layout=IslandLayout.Load(p.Controls)};
        }
        internal static void SetColor(Preferences p,int index) {
            p.Tone=index>=4?index-3:0;
            if(index<4) p.Accent=index;
        }
        internal string Link {
            get {
                if(Wall>8 || Paint!=null)
                    return Art+Palette+SkyIDs[Wall]+View+Size+Player+Cover+"-"+Layout.Code+(Paint==null?"":"-"+Paint.Code);
                bool basic=Palette<7 && Wall<4 && Layout.Code==IslandLayout.Standard;
                return (basic?Prefix:Custom)+Palette+Wall+View+Size+Player+Cover+(basic?"":"-"+Layout.Code);
            }
        }
        internal static IslandLook Read(string link) {
            if(link==null) return null;
            bool art=link.StartsWith(Art,StringComparison.Ordinal);
            bool detailed=art || link.StartsWith(Custom,StringComparison.Ordinal);
            if(!detailed && !link.StartsWith(Prefix,StringComparison.Ordinal)) return null;
            string limits=detailed?"982232":"632232";
            int end=Prefix.Length+limits.Length;
            int basic=end+(detailed?1+IslandLayout.Standard.Length:0);
            if(link.Length!=basic && !(art && link.Length==basic+1+ThemeRecipe.Length)) return null;
            if(detailed && link[end]!='-') return null;
            IslandLayout layout=IslandLayout.Decode(detailed?link.Substring(end+1,IslandLayout.Standard.Length):IslandLayout.Standard);
            if(layout==null) return null;
            string fields=link.Substring(Prefix.Length,limits.Length);
            int wall=SkyIDs.IndexOf(fields[1]);
            if(wall<0) return null;
            for(int i=0;i<fields.Length;i++) if(!(art && i==1) && (fields[i]<'0' || fields[i]>limits[i])) return null;
            ThemeRecipe paint=null;
            if(link.Length>basic) {
                if(link[basic]!='-') return null;
                paint=ThemeRecipe.Parse(link.Substring(basic+1));
                if(paint==null || (paint.Kind!=6 && wall!=0)) return null;
            } else if(art && wall<9) return null;
            return new IslandLook {Palette=fields[0]-48,Wall=wall,View=fields[2]-48,Size=fields[3]-48,Player=fields[4]-48,Cover=fields[5]-48,Layout=layout,Paint=paint};
        }
        internal bool CanSetView(Preferences p) {return View!=1 || p.Appearance==1;}
        internal void Apply(Preferences p) {
            SetColor(p,Palette);p.SceneCode=Paint==null?null:Paint.Code;p.Wall=Wall;p.Controls=Layout.Code;p.Scale=Size;p.MusicLook=Player;p.CoverStyle=Cover;
            if(CanSetView(p)) p.Appearance=View;
        }
    }
}
