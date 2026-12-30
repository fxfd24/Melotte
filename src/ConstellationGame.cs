using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;

namespace Orbit {
    // Nodes remain on a convex ring. Two chords cross exactly when their
    // endpoints alternate. Tapping swaps two stars and all links follow them.
    sealed class Constellation {
        readonly Random rng;
        readonly Stack<int[]> history=new Stack<int[]>();
        internal int[] Nodes;
        internal int Selected=-1,Round=1;
        internal int Moves {get{return history.Count;}}
        internal Constellation(Random random) {rng=random;Shuffle();}
        internal void Shuffle() {
            int count=5+Math.Min(Round-1,3);
            Selected=-1;history.Clear();
            do {
                Nodes=Enumerable.Range(0,count).ToArray();
                for(int i=count-1;i>0;i--) {int j=rng.Next(i+1),a=Nodes[j];Nodes[j]=Nodes[i];Nodes[i]=a;}
            } while(Crossings()<2);
        }
        internal int Crossings() {
            int sum=0;
            for(int i=0;i<Nodes.Length;i++) for(int j=i+1;j<Nodes.Length;j++) {
                int x=Nodes[i],y=Nodes[(i+1)%Nodes.Length],u=Nodes[j],v=Nodes[(j+1)%Nodes.Length];
                if(x==u || x==v || y==u || y==v) continue;
                int a=Math.Min(x,y),b=Math.Max(x,y);
                if((u>a && u<b)!=(v>a && v<b)) sum++;
            }
            return sum;
        }
        internal void Tap(int star) {
            if(star<0 || star>=Nodes.Length || Moves>=200 || Crossings()==0) return;
            if(Selected<0) {Selected=star;return;}
            if(Selected!=star) {
                history.Push((int[])Nodes.Clone());
                int a=Nodes[star];Nodes[star]=Nodes[Selected];Nodes[Selected]=a;
            }
            Selected=-1;
        }
        internal void Undo() {
            if(Selected!=-1) Selected=-1;
            else if(Moves>0) Nodes=history.Pop();
        }
    }
    partial class Island {
        readonly Constellation constellation=new Constellation(new Random());
        sealed partial class Center {
            void GamePage() {
                Heading("Созвездие",null);
                var game=host.constellation;
                int count=game.Nodes.Length,intersections=game.Crossings();
                UI.Text(body,"Уровень "+game.Round,4,2,175,16,cyan,true);
                UI.Text(body,"Ходов  "+game.Moves,178,2,178,15,UI.Grey,false,TextAlignment.Right);
                var sky=UI.Box(body,0,39,360,292);
                var paint=new RadialGradientBrush(Color.FromRgb(35,50,90),Color.FromRgb(17,21,39));
                UI.Panel(sky,0,0,360,292,23,paint);
                var rnd=new Random(128);
                for(int i=0;i<53;i++) {
                    double z=.6+rnd.NextDouble()*1.5;
                    UI.Panel(sky,rnd.Next(15,340),rnd.Next(15,270),z,z,z/2,i%7==0?UI.White:UI.Dim).Opacity=.65;
                }
                var stars=new Point[count];
                for(int i=0;i<count;i++) {
                    double angle=i*Math.PI*2/count-Math.PI/2;
                    stars[i]=new Point(180+132*Math.Cos(angle),146+111*Math.Sin(angle));
                }
                var points=new PointCollection(game.Nodes.Select(n=>stars[n]));
                UI.Put(sky,new System.Windows.Shapes.Polygon {Stroke=intersections==0?green:cyan,StrokeThickness=2.1,
                    StrokeLineJoin=PenLineJoin.Round,Points=points,Fill=intersections==0?UI.Tone("#273B53","#BCD8EE"):UI.Clear,
                    IsHitTestVisible=false},0,0);
                for(int i=0;i<count;i++) {
                    int star=i;
                    var pt=points[i];
                    bool selected=game.Selected==i;
                    var face=UI.Box(null,0,0,46,46);face.IsHitTestVisible=false;
                    var stroke=selected?amber:intersections==0?green:cyan;
                    UI.Panel(face,4,4,38,38,19,selected?amber:UI.Tone("#16203B","#EEF4FF")).BorderBrush=stroke;
                    ((Border)face.Children[0]).BorderThickness=new Thickness(1.5);
                    UI.Text(face,(i+1).ToString(),0,10,46,17,selected?UI.Dark:UI.White,true,TextAlignment.Center);
                    UI.Button(sky,pt.X-23,pt.Y-23,46,46,face,"Звезда "+(i+1)+(selected?" · выбрана":""),delegate{
                        game.Tap(star);Page(Section.Game,false);
                    },UI.Clear,23);
                }
                string status=intersections==0?"Созвездие собрано!":"Пересечений  "+intersections;
                UI.Text(body,status,0,348,360,19,intersections==0?green:UI.White,true,TextAlignment.Center);
                string hint=game.Moves>=200?"Начни другой раунд или отмени ход.":intersections==0?"Линии больше не пересекаются.":
                    game.Selected>=0?"Выбери вторую звезду, чтобы поменять их местами.":"Коснись двух звёзд, чтобы поменять их местами. Распутай все линии.";
                Paragraph(body,9,386,342,63,hint,14.5).TextAlignment=TextAlignment.Center;
                Btn(body,0,461,140,"Отменить",delegate{game.Undo();Page(active,false);},false,null,43).IsEnabled=game.Moves>0 || game.Selected!=-1;
                Btn(body,148,461,212,intersections==0?"Следующий уровень":"Другой рисунок",delegate{
                    if(intersections==0) game.Round++;
                    game.Shuffle();Page(active,true);
                },true,null,43);
            }
        }
    }
}
