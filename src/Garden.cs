using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Orbit {
    // Vector artwork shared by the daily goal and the still frame when motion is disabled.
    sealed class Sprout : FrameworkElement {
        readonly double growth;
        internal Sprout(double progress) {growth=Math.Max(0,Math.Min(1,progress));IsHitTestVisible=false;}
        static Brush Blend(string a,string b,double angle) {
            return new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a),(Color)ColorConverter.ConvertFromString(b),angle);
        }
        static void Leaf(DrawingContext dc,Point basePoint,int side,double angle,double scale) {
            dc.PushTransform(new TranslateTransform(basePoint.X,basePoint.Y));
            dc.PushTransform(new ScaleTransform(side*scale,scale));
            dc.PushTransform(new RotateTransform(angle));
            dc.DrawGeometry(Blend("#6AF3B1","#057E89",72),null,Geometry.Parse("M0,0 C2,-28 27,-40 52,-34 C42,-10 26,2 0,0Z"));
            dc.DrawGeometry(Blend("#079C90","#365C8F",39),null,Geometry.Parse("M0,0 Q22,-13 52,-34 C42,-10 26,2 0,0Z"));
            dc.DrawGeometry(null,new Pen(Artwork.Ink("#ACFADF"),1.1),Geometry.Parse("M1,0 Q31,-22 45,-30"));
            dc.Pop();dc.Pop();dc.Pop();
        }
        protected override void OnRender(DrawingContext dc) {
            base.OnRender(dc);
            double w=ActualWidth,h=ActualHeight;
            dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h),20,20));
            dc.PushTransform(new ScaleTransform(w/360,h/208));
            dc.DrawRectangle(Blend("#122338","#131429",35),null,new Rect(0,0,360,208));
            dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(130,34,154,139),Colors.Transparent),
                null,new Point(176,135),157,150);
            var stars=new Random(22);
            var faint=Artwork.Ink("#7399C1");
            for(int i=0;i<82;i++) {
                double x=stars.Next(8,351),y=stars.Next(7,189),r=stars.NextDouble()*1.15+.2;
                if(x<111 || x>244 || y<52) dc.DrawEllipse(i%7==0?UI.White:faint,null,new Point(x,y),r,r);
            }
            dc.DrawEllipse(Artwork.Ink("#152E3C"),new Pen(Artwork.Ink("#365267"),1),new Point(180,183),85,10);
            dc.DrawEllipse(new RadialGradientBrush(Colors.Black,Colors.Transparent),null,new Point(180,181),54,6);
            double top=105-68*growth,reach=143-top;
            var stem=new PathFigure{StartPoint=new Point(180,144)};
            stem.Segments.Add(new BezierSegment(new Point(173,124),new Point(195,top+19),new Point(180,top),true));
            dc.DrawGeometry(null,new Pen(Blend("#7BE7AC","#22888E",90),4),new PathGeometry(new[]{stem}));
            Leaf(dc,new Point(182,top+8),1,-4,.67+.21*growth);
            Leaf(dc,new Point(183,top+16),-1,6,.61+.23*growth);
            if(growth>.09) Leaf(dc,new Point(182,top+reach*.52),1,17,.50+.51*growth);
            if(growth>.26) Leaf(dc,new Point(181,top+reach*.65),-1,15,.78+.32*growth);
            if(growth>.56) Leaf(dc,new Point(180,top+reach*.86),1,29,.71);
            if(growth>.76) Leaf(dc,new Point(180,top+reach*.91),-1,27,.62);
            if(growth>=1) {
                for(int i=0;i<6;i++) {
                    dc.PushTransform(new RotateTransform(i*60,180,top));
                    dc.DrawEllipse(Blend("#FFDA8A","#FF7796",90),null,new Point(180,top-9),5.3,10);dc.Pop();
                }
                dc.DrawEllipse(Artwork.Ink("#FFFFBC"),null,new Point(180,top),5,5);
            }
            dc.DrawGeometry(Blend("#A393E5","#4B4A8F",20),null,Geometry.Parse("M143 143 H217 L209 177 Q207 185 180 185 Q153 185 151 177 Z"));
            dc.DrawEllipse(Artwork.Ink("#322955"),new Pen(Artwork.Ink("#B9B0FF"),4),new Point(180,143),37,6);
            dc.DrawLine(new Pen(Artwork.Ink("#48B78C"),4),new Point(179,140),new Point(180,144));
            dc.DrawEllipse(Artwork.Ink("#57568A"),null,new Point(180,166),6.5,6.5);
            dc.DrawEllipse(Artwork.Ink("#9AF6DA"),null,new Point(180,166),3.2,3.2);
            dc.Pop();dc.Pop();
        }
    }

    partial class Island {
        sealed partial class Center {
            int goalIndex,goalTarget=1;
            static readonly int[] Targets={3,7,14,30};
            bool creating,removing;
            string goalName="",gardenHint;
            void ResetGarden() {goalName="";gardenHint=null;creating=removing=false;goalIndex=0;goalTarget=1;}
            bool GardenBack() {
                if(!removing && (!creating || host.Agenda.goals.Count==0)) return false;
                removing=creating=false;goalName="";gardenHint=null;Page(Section.Goals,false);return true;
            }
            void GardenPage() {
                Heading("Сад целей",null);
                var goals=host.Agenda.goals;
                if(host.Agenda.Broken) {Paragraph(body,5,83,350,140,"Не удалось прочитать цели. Файл остался без изменений.");return;}
                if(goals.Count==0 || creating) {
                    UI.Put(body,new Sprout(.4){Width=360,Height=179},0,0);
                    UI.Text(body,"Что хочешь делать чаще?",3,194,350,19,UI.White,true);
                    var field=InputField(0,230,360,44,"Название цели",48,goalName);
                    var example=UI.Text(body,"Например, читать 10 минут",13,242,330,14,UI.Dim);
                    UI.Show(example,goalName=="");
                    field.TextChanged+=delegate{goalName=field.Text;UI.Show(example,goalName=="");};
                    UI.Text(body,"Сколько дней нужно отметить",4,291,350,14,UI.Grey);
                    Chips(316,"Дни",new[]{"3","7","14","30"},goalTarget,delegate(int i){goalTarget=i;Page(active,false);});
                    Btn(body,0,383,360,"Посадить росток",delegate {
                        if(!DeskBook.Text(goalName.Trim(),48) || goals.Count>=4) {
                            gardenHint="Введи короткое название цели.";Page(active,false);return;
                        }
                        var goal=new GardenGoal {name=goalName.Trim(),target=Targets[goalTarget]};
                        goals.Add(goal);
                        if(!host.PersistDesk()) {goals.Remove(goal);gardenHint="Не удалось сохранить цель.";}
                        else {ResetGarden();goalIndex=goals.Count-1;}
                        Page(active,false);
                    },true,null,46);
                    Paragraph(body,4,449,350,66,gardenHint??"Один шаг в день. Если пропустишь день, прогресс останется.",14,gardenHint==null?UI.Grey:amber);
                    return;
                }
                goalIndex=Math.Max(0,Math.Min(goalIndex,goals.Count-1));
                var current=goals[goalIndex];
                var today=DateTime.Today;
                bool done=current.Checked(today),bloom=current.days.Count==current.target;
                UI.Put(body,new Sprout(current.days.Count/(double)current.target){Width=360,Height=208},0,0);
                UI.Panel(body,11,11,99,30,15,UI.Tone("#142236","#EAF0FB"));
                UI.Text(body,current.days.Count+" / "+current.target+" дн.",15,16,90,13.5,green,true,TextAlignment.Center);
                if(goals.Count>1) {
                    UI.Symbol(body,8,80,42,"back","Предыдущая цель",delegate {goalIndex=(goalIndex+goals.Count-1)%goals.Count;removing=false;Page(active,false);},UI.White,card);
                    UI.Symbol(body,310,80,42,"next","Следующая цель",delegate {goalIndex=(goalIndex+1)%goals.Count;removing=false;Page(active,false);},UI.White,card);
                }
                Paragraph(body,7,226,346,60,current.name,19,UI.White).TextAlignment=TextAlignment.Center;
                UI.Panel(body,4,292,352,6,3,line);
                if(current.days.Count>0) UI.Panel(body,4,292,352*current.days.Count/(double)current.target,6,3,green);
                UI.Text(body,bloom?"Цель достигнута!":done?"Шаг за сегодня отмечен":"Сегодня можно сделать ещё шаг",0,313,360,14.5,bloom?green:UI.Grey,true,TextAlignment.Center);
                if(removing) {
                    UI.Text(body,"Удалить цель и все её отметки?",6,367,348,16,UI.White,true,TextAlignment.Center);
                    Btn(body,0,409,172,"Отмена",delegate {GardenBack();},true,null,42);
                    Btn(body,181,409,179,"Удалить цель",delegate {
                        goals.RemoveAt(goalIndex);
                        if(!host.PersistDesk()) {goals.Insert(goalIndex,current);gardenHint="Не удалось сохранить.";}
                        removing=false;Page(active,false);
                    },false,amber,42);
                } else {
                    Btn(body,0,354,360,done?"Отменить отметку":bloom?"Все шаги сделаны":"Отметить сегодня",delegate {
                        if(!current.Toggle(today)) return;
                        if(!host.PersistDesk()) {current.Toggle(today);gardenHint="Не удалось сохранить отметку.";}
                        else gardenHint=null;
                        Page(active,true);
                    },!done,null,45).IsEnabled=done || !bloom;
                    Btn(body,0,413,177,"Новая цель",delegate {creating=true;goalName="";Page(active,false);},false,cyan,40).IsEnabled=goals.Count<4;
                    Btn(body,186,413,174,"Убрать цель",delegate {removing=true;Page(active,false);},false,UI.Grey,40);
                }
                if(gardenHint!=null) UI.Text(body,gardenHint,5,473,350,13.5,amber);
            }
        }
    }
}
