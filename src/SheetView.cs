using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Orbit {
    // Draw only the visible page. Numbers and cursors both come from the reviewed workers' output.
    sealed partial class SheetView : FrameworkElement {
        const int VisibleRows=8;
        const double RowHeight=24;
        static readonly Brush[] shades={Artwork.Ink("#76E9EE"),Artwork.Ink("#C3ABFF"),Artwork.Ink("#F6B577"),Artwork.Ink("#89E7AC")};
        static readonly Brush cell=Artwork.Ink("#101720"),stripe=Artwork.Ink("#141C27"),head=Artwork.Ink("#202C3A"),
            teal=Artwork.Ink("#173739"),edge=Artwork.Ink("#293440"),faint=Artwork.Ink("#899CB1"),soft=Artwork.Ink("#C4CFE1"),
            ink=Artwork.Ink("#07101D"),warn=Artwork.Ink("#FFD096");
        static readonly Typeface regular=new Typeface("Segoe UI"),bold=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
        static readonly Geometry arrow=Geometry.Parse("M0,0 L4,17 L7.8,12.5 L11.2,19 L14.9,17 L11.4,10.8 L17.5,10Z");
        static readonly Pen rule=new Pen(edge,1);
        static readonly CultureInfo Ru=SheetTeam.Ru;
        readonly List<DisplayColumn> columns=new List<DisplayColumn>();
        WorkbookSource.Grid grid;
        SheetReport report;
        int left,right,top,bottom,offset;
        bool graph;
        double position=1;
        public Action Scrolled;
        public bool Plotting {get{return graph;}}
        public int First {get{return top+offset;}}
        public int End {get{return Math.Min(First+VisibleRows-1,bottom);}}
        public bool More {get{return End<bottom;}}
        public bool Back {get{return offset>0;}}
        sealed class DisplayColumn {
            public int Col,Metric;
            public string Name;
            public bool IsLabel,Ellipsis;
            public double Left,Width;
        }
        public SheetView() {
            Width=638;Height=221;ClipToBounds=true;
            UI.Name(this,"Предпросмотр книги Excel");
            ToolTip=null;
            MouseWheel+=delegate(object sender,MouseWheelEventArgs e) {
                if(graph || grid==null) return;
                Scroll(e.Delta>0?-3:3);e.Handled=true;
            };
            MouseMove+=delegate(object sender,MouseEventArgs e){Hint(e.GetPosition(this));};
            MouseLeave+=delegate{ToolTip=null;};
        }
        public void Set(WorkbookSource.Grid source,SheetReport finished,string address) {
            grid=source;report=finished;graph=false;position=1;offset=0;
            ToolTip=null;surfaceNodes.Clear();
            columns.Clear();
            if(grid==null) {InvalidateVisual();return;}
            int[] range;
            try {range=WorkbookSource.Bounds(address);}catch(Exception){range=WorkbookSource.Bounds(grid.Range);}
            left=range[0];top=range[1];right=range[2];bottom=range[3];
            if(report!=null) {left=report.Left;right=report.Right;top=report.Top;bottom=report.Bottom;}
            if(left>1) AddColumn(left-1,-1,true);
            int room=report!=null && !report.Filling?7-report.Titles.Length:7;
            int width=right-left+1;
            for(int i=left;i<=right;i++) {
                if(width>room && i==left+room-2) {
                    columns.Add(new DisplayColumn {Col=0,Metric=-1,Name="…",Ellipsis=true});i=right-1;continue;
                }
                AddColumn(i,-1,false);
            }
            if(report!=null && !report.Filling)
                for(int i=0;i<report.Titles.Length;i++) AddColumn(report.Start+i,i,false);
            double x=39,space=Width-39;
            double sum=columns.Sum(c=>c.Width);
            foreach(var item in columns) {
                item.Left=x;item.Width=space*item.Width/sum;
                x+=item.Width;
            }
            System.Windows.Automation.AutomationProperties.SetName(this,grid.Name+" "+address+
                (report==null?"":" · "+report.CellCount+" ячеек · "+report.Target));
            InvalidateVisual();
        }
        void AddColumn(int c,int metric,bool label) {
            string name=metric>=0?report.Titles[metric]:grid.Text(top-1,c);
            if(name.Length==0) name=WorkbookSource.Column(c);
            if(name.Length>9) name=name.Replace("Задание ","Зад. ").Replace("Датчик ","Д. ").Replace("Код студента","Код")
                .Replace("Сумма баллов","Сумма").Replace("Средний балл","Среднее").Replace("Количество, шт.","Кол-во");
            columns.Add(new DisplayColumn {Col=c,Name=name,Metric=metric,IsLabel=label,Width=label?1.32:metric>=0?1.17:1});
        }
        public void Frame(bool isChart,double fraction=1) {
            if(graph!=isChart) ToolTip=null;
            graph=isChart && report!=null && report.Chart!=Plot.None;
            position=Math.Min(1,Math.Max(0,fraction));
            InvalidateVisual();
        }
        public void Scroll(int rows) {
            if(graph || grid==null) return;
            int next=Math.Max(0,Math.Min(bottom-top+1-VisibleRows,offset+rows));
            if(next==offset) return;
            offset=next;position=1;
            InvalidateVisual();
            if(Scrolled!=null) Scrolled();
        }
        public void Go(int row) {Scroll(row-First);}
        static void Print(DrawingContext dc,string label,double x,double y,double w,Brush brush,double size=12.5,bool strong=false,TextAlignment alignment=TextAlignment.Left) {
            if(String.IsNullOrEmpty(label) || w<1) return;
            var text=new FormattedText(AgentPlan.Short(label,100),Ru,FlowDirection.LeftToRight,strong?bold:regular,size,brush,1) {
                MaxTextWidth=w,MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis,TextAlignment=alignment
            };
            dc.DrawText(text,new Point(x,y));
        }
        Change Output(DisplayColumn column,int i) {
            if(report==null || column.Ellipsis || i<0 || i>=report.Count) return null;
            if(column.Metric>=0) return report.Rows[i][column.Metric];
            return report.Filling?report.Rows[i].FirstOrDefault(c=>c.Col==column.Col):null;
        }
        string RowText(DisplayColumn column,int i) {
            if(column.Ellipsis) return "…";
            var c=grid.Get(i+top,column.Col);
            if(c==null) return "";
            return c.Numeric?c.Value.ToString("#,##0.###",Ru):c.Text;
        }
        void Hint(Point where) {
            if(graph && report!=null && report.Chart==Plot.Surface) {SurfaceHint(where);return;}
            if(graph || grid==null) {ToolTip=null;return;}
            int row=(int)Math.Floor((where.Y-29)/RowHeight)+First;
            var col=columns.FirstOrDefault(c=>c.Left<=where.X && c.Left+c.Width>where.X);
            if(col==null || col.Ellipsis || row<First || row>End) {ToolTip=null;return;}
            var value=Output(col,row-top);
            string text=WorkbookSource.Column(col.Col)+row+"   ·   "+(value==null?grid.Text(row,col.Col):value.Display);
            if(value!=null && value.Formula!=null) text+="\n="+value.Formula;
            if(report!=null && report.Problems[row-top]!=null) text+="\n"+report.Problems[row-top];
            if((string)ToolTip!=text) ToolTip=AgentPlan.Short(text,360);
        }
        static double Clamp(double x) {return Math.Max(0,Math.Min(1,x));}
        double Phase(int lane) {return Clamp((position-.024*lane)/.915);}
        double RowPhase(int i) {
            if(report==null || position>=1) return 1;
            int n=(End-First+1+report.Lanes-1)/report.Lanes;
            return Clamp(Phase(i%report.Lanes)*n-(i-offset)/report.Lanes);
        }
        static double Center(DisplayColumn c) {return c.Left+c.Width*.5;}
        void DrawWorker(DrawingContext dc,int lane) {
            int n=(End-First+1+report.Lanes-1)/report.Lanes;
            double phase=Phase(lane)*n;
            int step=Math.Min(n-1,(int)phase);
            double u=phase-step;
            int row=step*report.Lanes+lane;
            if(First+row>End || position>=.995) return;
            int first=columns.FindIndex(c=>!c.IsLabel);
            int output=columns.FindIndex(c=>c.Metric>=0);
            if(output<0) output=columns.Count-1;
            double x=Center(columns[first])+(Center(columns[output])-Center(columns[first]))*Clamp(u*1.7);
            if(u>.6) x+=(Center(columns.Last())-Center(columns[output]))*Clamp((u-.6)*2.65);
            double y=29+row*RowHeight;
            if(step>0 && u<.12) y-=report.Lanes*RowHeight*(1-Clamp(u/.12));
            if(step>0 && u<.12) x=Center(columns.Last())+(x-Center(columns.Last()))*Clamp(u/.12);
            var active=columns.FirstOrDefault(c=>c.Left<=x && c.Left+c.Width>=x)??columns.Last();
            var color=shades[lane];
            dc.DrawRoundedRectangle(null,new Pen(color,1.3),new Rect(active.Left+1,y+1,active.Width-2,RowHeight-2),4,4);
            x=Math.Min(Width-59,x+6);
            y=Math.Max(2,Math.Min(Height-22,y+7));
            dc.PushTransform(new TranslateTransform(x,y));
            dc.DrawGeometry(color,new Pen(ink,1.1),arrow);
            dc.DrawRoundedRectangle(color,new Pen(ink,.8),new Rect(14,3,44,18),7,7);
            Print(dc,"Орби "+(lane+1),16,4,40,ink,10.6,true,TextAlignment.Center);
            dc.Pop();
        }
        protected override void OnRender(DrawingContext dc) {
            base.OnRender(dc);
            dc.DrawRectangle(cell,null,new Rect(0,0,Width,Height));
            if(grid==null) {Print(dc,"Выбери книгу или открой пример",0,95,Width,soft,16,true,TextAlignment.Center);return;}
            if(graph) {DrawPlot(dc);return;}
            dc.DrawRectangle(head,null,new Rect(0,0,Width,29));
            Print(dc,"№",3,6,32,faint,12,true,TextAlignment.Center);
            foreach(var col in columns) {
                if(col.Metric>=0) dc.DrawRectangle(teal,null,new Rect(col.Left,0,col.Width,29));
                Print(dc,col.Name,col.Left+5,6,col.Width-10,col.Metric>=0?shades[0]:soft,12.2,true,TextAlignment.Center);
            }
            for(int row=0;row<VisibleRows;row++) {
                double y=29+row*RowHeight;
                if(row%2==1) dc.DrawRectangle(stripe,null,new Rect(0,y,Width,RowHeight));
                if(row+First>End) continue;
                int index=row+offset;
                bool issue=report!=null && report.Problems[index]!=null;
                Brush color=issue?warn:report==null?faint:shades[index%report.Lanes];
                Print(dc,(index+top).ToString(),1,y+4,37,color,(index+top)>9999?9.5:11.5,true,TextAlignment.Center);
                if(report!=null) dc.DrawRectangle(color,null,new Rect(0,y+3,2.4,RowHeight-6));
                foreach(var col in columns) {
                    Change output=Output(col,index);
                    bool visible=output!=null && RowPhase(index)>=.58+.25*(col.Metric<0?0:col.Metric/(double)Math.Max(1,report.Titles.Length-1));
                    if(output!=null && !visible) continue;
                    if(visible) {
                        dc.PushOpacity(.08);
                        dc.DrawRectangle(color,null,new Rect(col.Left,y,col.Width,RowHeight));
                        dc.Pop();
                    }
                    string label=visible?output.Display:RowText(col,index);
                    Print(dc,label,col.Left+7,y+3.3,col.Width-14,visible?color:col.IsLabel?UI.White:soft,12.6,visible||col.IsLabel,
                        col.IsLabel?TextAlignment.Left:TextAlignment.Center);
                }
            }
            foreach(var col in columns) dc.DrawLine(rule,new Point(Math.Floor(col.Left)+.5,0),new Point(Math.Floor(col.Left)+.5,Height));
            if(report!=null && position<1) for(int lane=0;lane<report.Lanes;lane++) DrawWorker(dc,lane);
        }
        void DrawPlot(DrawingContext dc) {
            if(report.Chart==Plot.Surface){DrawSurface(dc);return;}
            bool lines=report.Chart==Plot.Lines;
            var series=report.Job==SheetJob.Readings && lines?new[]{0,1,2}:new[]{report.Series};
            int n=report.Count;
            int stride=Math.Max(1,(int)Math.Ceiling(n/(lines?235d:65d)));
            var indices=Enumerable.Range(0,n).Where(k=>k%stride==0 || k==n-1).ToArray();
            double min=0,max=0;
            foreach(int i in indices) foreach(int j in series) {
                var val=report.Rows[i][j].Value;
                if(val.HasValue) {min=Math.Min(min,val.Value);max=Math.Max(max,val.Value);}
            }
            if(max<=min) max=min+1;
            double leftEdge=58,rightEdge=Width-18,baseLine=Height-29,plotHeight=baseLine-47;
            double dx=(rightEdge-leftEdge)/indices.Length;
            Func<double,double> sy=v=>baseLine-(v-min)/(max-min)*plotHeight;
            Func<int,double> sx=i=>leftEdge+dx*(i+.5);
            Print(dc,report.PlotTitle,16,10,285,UI.White,14.4,true);
            for(int j=0;j<series.Length;j++) {
                double x=Width-(series.Length-j)*112;
                dc.DrawEllipse(shades[j],null,new Point(x+4,20),4,4);
                Print(dc,report.Titles[series[j]],x+15,11,95,soft,12,true);
            }
            for(int k=0;k<5;k++) {
                double mark=min+(max-min)*k/4,y=sy(mark);
                dc.DrawLine(rule,new Point(leftEdge,Math.Round(y)+.5),new Point(rightEdge,Math.Round(y)+.5));
                Print(dc,mark.ToString(report.Job==SheetJob.Percent?"0.#%":"0.##",Ru),1,y-7,50,faint,11,false,TextAlignment.Right);
            }
            int labelStep=Math.Max(1,(int)Math.Ceiling(indices.Length/9d));
            for(int i=0;i<indices.Length;i+=labelStep)
                Print(dc,report.Label(indices[i]),sx(i)-30,baseLine+5,60,faint,11,false,TextAlignment.Center);
            for(int j=0;j<series.Length;j++) {
                var pen=new Pen(shades[j],j==0?2.3:1.55);
                Point? prior=null;
                for(int i=0;i<indices.Length;i++) {
                    if(lines && position<1 && i>(indices.Length-1)*position) break;
                    var value=report.Rows[indices[i]][series[j]].Value;
                    if(!value.HasValue) {prior=null;continue;}
                    var p=new Point(sx(i),sy(value.Value));
                    if(lines) {
                        if(prior.HasValue) dc.DrawLine(pen,prior.Value,p);
                        if(indices.Length<=28) dc.DrawEllipse(cell,pen,p,2.7,2.7);
                        prior=p;
                    } else {
                        double zero=sy(0);
                        double width=Math.Min(44,Math.Max(1,dx*.62));
                        double y=zero+(p.Y-zero)*Clamp(position*1.3-.28*i/indices.Length);
                        dc.DrawRoundedRectangle(shades[0],null,new Rect(p.X-width/2,Math.Min(zero,y),width,Math.Abs(zero-y)),3,3);
                    }
                }
            }
        }
    }
}
