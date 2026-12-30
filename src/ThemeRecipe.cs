using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Orbit {
    // A portable drawing recipe. Neither the prompt, model output nor a path
    // crosses this boundary. One recipe is enough to draw the same scene again.
    sealed class ThemeRecipe {
        internal const int Length=14;
        internal readonly int Kind,Effect,Tempo,First,Second,Seed;
        internal readonly bool Light;
        internal readonly string Code;
        internal static readonly string[] Kinds={"Перевал","Огни города","Затмение","Волны","Дюны","Лес","Ремикс"};
        internal static readonly string[] Effects={"Тишина","Звёзды","Дождь","Снег","Лепестки","Искры","Метеоры","Блики"};
        internal string Title {get{return Kinds[Kind];}}
        internal bool Animated {get{return Tempo>0 && Effect!=0;}}
        ThemeRecipe(int kind,bool light,int effect,int tempo,int first,int second,int seed) {
            Kind=kind;Light=light;Effect=effect;Tempo=tempo;First=first;Second=second;Seed=seed;
            Code=String.Format(CultureInfo.InvariantCulture,"{0}{1}{2}{3}{4:00}{5:00}{6:000000}",Kind,Light?1:0,Effect,Tempo,First,Second,Seed);
        }
        internal static ThemeRecipe Parse(string value) {
            if(value==null || value.Length!=Length) return null;
            foreach(char c in value) if(c<'0' || c>'9') return null;
            int a=(value[4]-48)*10+value[5]-48,b=(value[6]-48)*10+value[7]-48;
            if(value[0]>'6' || value[1]>'1' || value[2]>'7' || value[3]>'3' || a>35 || b>35) return null;
            return new ThemeRecipe(value[0]-48,value[1]=='1',value[2]-48,value[3]-48,a,b,Int32.Parse(value.Substring(8),CultureInfo.InvariantCulture));
        }
        static readonly Regex request=new Regex(@"^(?:(?:айлби|aylbi) )?(?:пожалуйста )?(?:(?:сделай|придумай|создай|нарисуй|собери|сгенерируй|сгенерировать|создать|сделать|сгенери|хочу) (?:мне )?(?:(?:свою|мою|новую|уникальную|красивую|светлую|темную|темный|светлый|другую|зимнюю|летнюю|розовую|синюю|неоновую) )*(?:тему|фон(?: островка)?)|моя тема|своя тема|генератор тем|(?:make|generate|create) (?:a |my )?(?:light |dark )?theme)(?: |$)",RegexOptions.CultureInvariant);
        internal static bool Wants(string input) {
            return input!=null && input.Length<=320 && input.IndexOfAny(new[]{'"','«','»','“','”','\r','\n'})<0 && request.IsMatch(Mini.Clean(input).Replace('ё','е'));
        }
        // A small local model can describe the mood using this vocabulary.
        // Anything else is ignored, including additional instructions or URLs.
        internal const string Prompt="You are a colorist. Describe this wallpaper with a few space-separated tags only, one from each applicable group. "+
            "Subject: mountain city planet wave desert forest. Light: light dark. Colors (up to two): red orange gold green mint turquoise blue violet pink. "+
            "Motion: quiet star rain snow blossom ember meteor shimmer. Tempo: slow fast. No instructions, punctuation, filenames or code. Return a JSON object with a string field named theme.";
        static readonly Regex tags=new Regex(@"\A(?:mountain|city|planet|wave|desert|forest|light|dark|red|orange|gold|green|mint|turquoise|blue|violet|pink|quiet|star|rain|snow|blossom|ember|meteor|shimmer|slow|fast)\z");
        internal static string Keywords(string value) {
            if(String.IsNullOrWhiteSpace(value) || value.Length>120) return "";
            var words=value.Trim().ToLowerInvariant().Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            if(words.Length>8) return "";
            foreach(string word in words) if(!tags.IsMatch(word)) return "";
            return String.Join(" ",words);
        }
        static int Find(string text,string[] choices,int fallback) {
            int best=Int32.MaxValue,result=fallback;
            for(int i=0;i<choices.Length;i++) {
                if(choices[i]==null) continue;
                var m=Regex.Match(text,@"\b(?:"+choices[i]+")",RegexOptions.CultureInvariant);
                if(m.Success && m.Index<best) {best=m.Index;result=i;}
            }
            return result;
        }
        static readonly string[] scenes={"гор[аыеу]|горн|перевал|альп|скал|mountain","город|небоскреб|урбан|city","планет|затмени|лун|кольц|planet","волн|океан|море|абстрак|шелк|wave","дюн|песо|пустын|desert","лес|елк|сос[н]|тайг|forest"};
        static readonly string[] remixes={null,"сияни|аврор","дождливый город","лав[ауы]|вулкан","космос|сатурн","горизонт","оникс","киберпанк|cyberpunk","гта|gta|майами|пальм",null,
            "танк|tank","кс ?2|cs ?2|клатч","кубы|кубик|майнкрафт|minecraft|воксел","дрифт|гонк","сакур|япон"};
        static readonly string[] moods={"темн|ноч[ньию]|черн|dark","светл|бел[аыо]|дневн|день|утр[оа]|light"};
        static readonly string[] weather={"без анимаци|статич|без движения|без эффект|неподвиж|quiet","звезд|star","дожд|лив[ен]|rain","снег|снеж|зимн|snow","лепест|цветени|сакур|blossom","искр|ог[он]|плам|ember","метеор|комет|meteor","блик|сияни|shimmer"};
        static readonly string[] colors={"красн|ал[аыу]|red","персик|оранж|апельс|orange","золот|янтар|желт|gold","зелен|изумруд|green","мятн|mint","бирюз|голуб|turquoise","син[иеюя]|сапфир|blue","фиолет|сирен|лаванд|лилов|violet","розов|малин|фукс|pink"};
        static readonly int[] hue={0,3,5,13,16,19,22,27,33};
        static readonly int[] accents={6,3,7,5,2,0,0,1,8};
        internal static IslandLook Design(IslandLook start,string description,int seed,string hints="") {
            if(seed<0 || seed>999999) throw new ArgumentOutOfRangeException("seed");
            var look=IslandLook.Read(start.Link);
            var words=(description??"").ToLowerInvariant().Replace('ё','е')+" "+Keywords(hints);
            int wall=Find(words,remixes,-1);
            int kind=wall>=0?6:Find(words,scenes,seed%6);
            int day=Find(words,moods,wall>=0 && IslandLook.Daylight(wall)?1:0);
            int effect=Find(words,weather,kind==6?7:new[]{1,2,6,7,5,3}[kind]);
            int tempo=Find(words,new[]{"без анимаци|статич","медлен|спокой|тих|slow",null,"быстр|бодр|энерги|fast"},2);
            int color=Find(words,colors,-1);
            if(color<0) color=wall<0?(seed/101)%hue.Length:new[]{6,4,6,0,7,2,2,8,1,7,2,3,4,5,8}[wall];
            string[] rest=(string[])colors.Clone();rest[color]=null;
            int other=Find(words,rest,-1);
            int a=hue[color],b=other<0?(a+((seed/17)%2==0?5:31))%36:hue[other];
            if(Regex.IsMatch(words,@"\b(пастель|нежн|рассвет)") && Find(words,moods,-1)<0) day=1;
            look.Paint=new ThemeRecipe(kind,day==1,effect,effect==0?0:tempo,a,b,seed);
            look.Palette=accents[color];look.Wall=Math.Max(0,wall);
            if(Regex.IsMatch(words,@"\b(вкладк\w*|панел\w*) (сверху|вверху)")) look.Layout=look.Layout.Change(0,1);
            if(Regex.IsMatch(words,@"\b(вкладк\w*|панел\w*) (снизу|внизу)")) look.Layout=look.Layout.Change(0,0);
            if(Regex.IsMatch(words,@"\b(только (иконк|значк)|без подпис)")) look.Layout=look.Layout.Change(1,1);
            if(Regex.IsMatch(words,@"\b(плеер|управление) (слева|справа)")) look.Layout=look.Layout.Change(2,words.Contains("справа")?2:1);
            return look;
        }
    }
}
