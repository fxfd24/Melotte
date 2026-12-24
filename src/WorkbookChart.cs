using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Xml.Linq;
using System.Collections.Generic;

namespace Orbit {
    internal sealed partial class WorkbookSource {
        static readonly XNamespace C="http://schemas.openxmlformats.org/drawingml/2006/chart",
            A="http://schemas.openxmlformats.org/drawingml/2006/main",
            D="http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
        static XElement V(string name,object value) {return new XElement(C+name,new XAttribute("val",value));}
        static XElement Solid(string rgb) {
            return new XElement(A+"solidFill",new XElement(A+"srgbClr",new XAttribute("val",rgb)));
        }
        static XDocument MakeDrawing(int firstColumn,int firstRow,string relation,string label) {
            var graph=new XElement(A+"graphic",new XElement(A+"graphicData",new XAttribute("uri",C.NamespaceName),
                new XElement(C+"chart",new XAttribute(R+"id",relation))));
            var frame=new XElement(D+"graphicFrame",new XAttribute("macro",""),
                new XElement(D+"nvGraphicFramePr",new XElement(D+"cNvPr",new XAttribute("id",2),new XAttribute("name","Orbit"),
                    new XAttribute("descr",label)),new XElement(D+"cNvGraphicFramePr")),
                new XElement(D+"xfrm",new XElement(A+"off",new XAttribute("x",0),new XAttribute("y",0)),
                    new XElement(A+"ext",new XAttribute("cx",0),new XAttribute("cy",0))),graph);
            return Document(new XElement(D+"wsDr",
                new XAttribute(XNamespace.Xmlns+"xdr",D),new XAttribute(XNamespace.Xmlns+"a",A),
                new XAttribute(XNamespace.Xmlns+"c",C),new XAttribute(XNamespace.Xmlns+"r",R),
                new XElement(D+"oneCellAnchor",
                    new XElement(D+"from",new XElement(D+"col",firstColumn-1),new XElement(D+"colOff",0),
                        new XElement(D+"row",firstRow-1),new XElement(D+"rowOff",0)),
                    new XElement(D+"ext",new XAttribute("cx",560*9525),new XAttribute("cy",332*9525)),frame,new XElement(D+"clientData"))));
        }
        static string SeriesRange(SheetReport report,int col) {
            var letter=Column(col);
            return "'"+report.Sheet.Name.Replace("'","''")+"'!$"+letter+"$"+report.Top+":$"+letter+"$"+report.Bottom;
        }
        static XElement NativeSeries(SheetReport report,int index,int metric,string color,CancellationToken cancel) {
            bool line=report.Chart==Plot.Lines,referenced=report.Left>1,surface=report.Chart==Plot.Surface;
            var categories=new XElement(C+(referenced?"strCache":"strLit"),V("ptCount",report.Count));
            var values=new XElement(C+"numCache",new XElement(C+"formatCode",!surface && report.Job==SheetJob.Percent?"0.00%":"General"),V("ptCount",report.Count));
            for(int i=0;i<report.Count;i++) {
                if((i&127)==0) cancel.ThrowIfCancellationRequested();
                string label=report.Label(i);
                if(label.Length>128) label=label.Substring(0,Char.IsHighSurrogate(label[127])?127:128);
                categories.Add(new XElement(C+"pt",new XAttribute("idx",i),new XElement(C+"v",label)));
                var v=surface?(double?)report.Sheet.Get(report.Top+i,report.Left+metric).Value:report.Rows[i][metric].Value;
                if(v.HasValue) values.Add(new XElement(C+"pt",new XAttribute("idx",i),new XElement(C+"v",v.Value.ToString("G15",Inv))));
            }
            var series=new XElement(C+"ser",V("idx",index),V("order",index),new XElement(C+"tx",new XElement(C+"v",surface?report.SurfaceSeries(metric):report.Titles[metric])));
            if(line) {
                series.Add(new XElement(C+"spPr",new XElement(A+"ln",new XAttribute("w",index==0?34925:19050),Solid(color),new XElement(A+"round"))),
                    new XElement(C+"marker",V("symbol",report.Count<32?"circle":"none"),V("size",5),new XElement(C+"spPr",Solid(color))));
            } else if(!surface) series.Add(new XElement(C+"spPr",Solid(color),new XElement(A+"ln",new XElement(A+"noFill"))));
            series.Add(new XElement(C+"cat",referenced?new XElement(C+"strRef",new XElement(C+"f",SeriesRange(report,report.Left-1)),categories):categories));
            series.Add(new XElement(C+"val",new XElement(C+"numRef",new XElement(C+"f",SeriesRange(report,(surface?report.Left:report.Start)+metric)),values)));
            if(line) series.Add(V("smooth",0));
            return series;
        }
        static XDocument MakeChart(SheetReport report,CancellationToken cancel) {
            bool line=report.Chart==Plot.Lines;
            bool surface=report.Chart==Plot.Surface;
            bool triple=report.Job==SheetJob.Readings && line;
            var graph=new XElement(C+(surface?"surface3DChart":line?"lineChart":"barChart"));
            if(surface) {
                graph.Add(V("wireframe",0));
                for(int c=0;c<=report.Right-report.Left;c++) graph.Add(NativeSeries(report,c,c,null,cancel));
            } else {
                if(!line) graph.Add(V("barDir","col"));
                graph.Add(V("grouping",line?"standard":"clustered"),V("varyColors",0));
                graph.Add(NativeSeries(report,0,report.Series,"107F87",cancel));
                if(triple) {
                    graph.Add(NativeSeries(report,1,1,"6C83DC",cancel));
                    graph.Add(NativeSeries(report,2,2,"E19854",cancel));
                }
                if(!line) graph.Add(V("gapWidth",65));
            }
            graph.Add(V("axId",12),V("axId",21));
            if(surface) graph.Add(V("axId",33));
            var h=new XElement(C+"catAx",V("axId",12),new XElement(C+"scaling",V("orientation","minMax")),V("delete",0),
                V("axPos","b"),V("majorTickMark","none"),V("minorTickMark","none"),V("tickLblPos","low"),
                V("crossAx",21),V("crosses","autoZero"),V("auto",1),V("lblAlgn","ctr"),V("lblOffset",100));
            if(report.Count>14) h.Add(V("tickLblSkip",(int)Math.Ceiling(report.Count/10d)));
            var v=new XElement(C+"valAx",V("axId",21),new XElement(C+"scaling",V("orientation","minMax")),V("delete",0),
                V("axPos","l"),new XElement(C+"majorGridlines",new XElement(C+"spPr",new XElement(A+"ln",Solid("E5ECF2")))),
                new XElement(C+"numFmt",new XAttribute("formatCode",!surface && report.Job==SheetJob.Percent?"0%":"General"),new XAttribute("sourceLinked",0)),
                V("majorTickMark","none"),V("minorTickMark","none"),V("tickLblPos","nextTo"),
                V("crossAx",12),V("crosses","autoZero"),V("crossBetween","between"));
            var title=new XElement(C+"title",new XElement(C+"tx",new XElement(C+"rich",new XElement(A+"bodyPr"),
                new XElement(A+"lstStyle"),new XElement(A+"p",new XElement(A+"r",new XElement(A+"rPr",
                new XAttribute("lang","ru-RU"),new XAttribute("sz",1500),new XAttribute("b",1),Solid("193654")),
                new XElement(A+"t",report.PlotTitle))))),new XElement(C+"layout"),V("overlay",0));
            var plot=new XElement(C+"plotArea",new XElement(C+"layout"),graph,h,v);
            var chart=new XElement(C+"chart",title,V("autoTitleDeleted",0));
            if(surface) {
                plot.Add(new XElement(C+"serAx",V("axId",33),new XElement(C+"scaling",V("orientation","minMax")),V("delete",0),
                    V("axPos","b"),V("majorTickMark","none"),V("minorTickMark","none"),V("tickLblPos","nextTo"),
                    V("crossAx",21),V("crosses","autoZero"),V("tickLblSkip",Math.Max(1,(report.Right-report.Left+5)/5))));
                chart.Add(new XElement(C+"view3D",V("rotX",24),V("hPercent",75),V("rotY",30),V("depthPercent",85),V("rAngAx",1)));
                foreach(string face in new[]{"floor","sideWall","backWall"}) chart.Add(new XElement(C+face,V("thickness",0)));
            }
            chart.Add(plot);
            if(triple) chart.Add(new XElement(C+"legend",V("legendPos","b"),new XElement(C+"layout"),V("overlay",0)));
            chart.Add(V("plotVisOnly",1),V("dispBlanksAs","gap"),V("showDLblsOverMax",0));
            return Document(new XElement(C+"chartSpace",new XAttribute(XNamespace.Xmlns+"c",C),
                new XAttribute(XNamespace.Xmlns+"a",A),V("lang","ru-RU"),chart));
        }
        void AddChart(ZipArchive zip,SheetReport report,Dictionary<string,XDocument> changes,XDocument types,CancellationToken cancel) {
            var sheet=changes[report.Sheet.Path].Root;
            if(sheet.Element(X+"drawing")!=null) throw new InvalidDataException("На листе уже есть рисунки.");
            string filename=Path.GetFileName(report.Sheet.Path);
            string links=report.Sheet.Path.Substring(0,report.Sheet.Path.Length-filename.Length)+"_rels/"+filename+".rels";
            var rels=changes[links]=zip.GetEntry(links)==null?Document(new XElement(P+"Relationships")):ReadPart(zip,links);
            int i=1;
            while(changes.ContainsKey("xl/charts/chart"+i+".xml") || changes.ContainsKey("xl/drawings/drawing"+i+".xml") ||
                zip.GetEntry("xl/charts/chart"+i+".xml")!=null || zip.GetEntry("xl/drawings/drawing"+i+".xml")!=null ||
                zip.GetEntry("xl/drawings/_rels/drawing"+i+".xml.rels")!=null) i++;
            string canvas="xl/drawings/drawing"+i+".xml",graph="xl/charts/chart"+i+".xml";
            Declare(types,canvas,"application/vnd.openxmlformats-officedocument.drawing+xml");
            Declare(types,graph,"application/vnd.openxmlformats-officedocument.drawingml.chart+xml");
            string drawingId=Relate(rels,"/"+canvas,"drawing");
            var chartRels=changes["xl/drawings/_rels/drawing"+i+".xml.rels"]=Document(new XElement(P+"Relationships"));
            string id=Relate(chartRels,"../charts/chart"+i+".xml","chart");
            changes[canvas]=MakeDrawing(Math.Max(report.Sheet.LastColumn,report.Last)+2,Math.Max(1,report.Top-1),id,report.PlotTitle);
            changes[graph]=MakeChart(report,cancel);
            Before(sheet,new XElement(X+"drawing",new XAttribute(XNamespace.Xmlns+"r",R),new XAttribute(R+"id",drawingId)),
                "legacyDrawing","legacyDrawingHF","picture","oleObjects","controls","webPublishItems","tableParts","extLst");
        }
    }
}
