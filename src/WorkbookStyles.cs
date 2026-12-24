using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using System.Collections.Generic;

namespace Orbit {
    internal sealed partial class WorkbookSource {
        static XElement FillPattern(string kind,string rgb) {
            var p=new XElement(X+"patternFill",new XAttribute("patternType",kind));
            if(rgb!=null) p.Add(new XElement(X+"fgColor",new XAttribute("rgb","FF"+rgb)),
                new XElement(X+"bgColor",new XAttribute("indexed",64)));
            return new XElement(X+"fill",p);
        }
        static XElement FontStyle(string rgb,bool bold) {
            return new XElement(X+"font",bold?new XElement(X+"b"):null,
                new XElement(X+"sz",new XAttribute("val",11)),new XElement(X+"color",new XAttribute("rgb","FF"+rgb)),
                new XElement(X+"name",new XAttribute("val","Calibri")));
        }
        static XElement FormatStyle(int font,int fill,int number,string align) {
            return new XElement(X+"xf",new XAttribute("fontId",font),new XAttribute("fillId",fill),
                new XAttribute("borderId",0),new XAttribute("numFmtId",number),new XAttribute("xfId",0),
                new XAttribute("applyFont",1),new XAttribute("applyFill",1),new XAttribute("applyNumberFormat",1),
                new XAttribute("applyAlignment",1),new XElement(X+"alignment",new XAttribute("horizontal",align),
                    new XAttribute("vertical","center"),new XAttribute("shrinkToFit",1)));
        }
        static XDocument BasicStyles() {
            return Document(new XElement(X+"styleSheet",new XElement(X+"fonts",FontStyle("222222",false)),
                new XElement(X+"fills",FillPattern("none",null),FillPattern("gray125",null)),
                new XElement(X+"borders",new XAttribute("count",1),new XElement(X+"border",new XElement(X+"left"),
                    new XElement(X+"right"),new XElement(X+"top"),new XElement(X+"bottom"),new XElement(X+"diagonal"))),
                new XElement(X+"cellStyleXfs",new XAttribute("count",1),new XElement(X+"xf",new XAttribute("numFmtId",0),
                    new XAttribute("fontId",0),new XAttribute("fillId",0),new XAttribute("borderId",0))),
                new XElement(X+"cellXfs",new XElement(X+"xf",new XAttribute("xfId",0),new XAttribute("numFmtId",0),
                    new XAttribute("fontId",0),new XAttribute("fillId",0),new XAttribute("borderId",0))),
                new XElement(X+"cellStyles",new XAttribute("count",1),new XElement(X+"cellStyle",new XAttribute("name","Normal"),
                    new XAttribute("xfId",0),new XAttribute("builtinId",0)))));
        }
        static int StyleIndex(XElement parent,XElement item) {
            int id=0;
            foreach(var prior in parent.Elements(item.Name)) {
                if(XNode.DeepEquals(prior,item)) return id;
                id++;
            }
            if(id>63000) throw new InvalidDataException("Слишком много стилей в книге.");
            parent.Add(item);
            parent.SetAttributeValue("count",id+1);
            return id;
        }
        Dictionary<CellStyle,int> AddStyles(ZipArchive zip,Dictionary<string,XDocument> changes,XDocument types,XDocument rels) {
            string path="xl/styles.xml";
            var link=rels.Root.Elements(P+"Relationship").SingleOrDefault(e=>(string)e.Attribute("Type")==R.NamespaceName+"/styles");
            XDocument styles;
            if(link==null) {
                if(zip.GetEntry(path)!=null) throw new InvalidDataException("Не найдена связь со стилями листа.");
                Declare(types,path,"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml");
                Relate(rels,"styles.xml","styles");styles=BasicStyles();
            } else {
                path=Resolve(BookPath,(string)link.Attribute("Target"));
                if(path!="xl/styles.xml") throw new InvalidDataException("Формат стилей не поддерживается.");
                styles=ReadPart(zip,path);
            }
            changes.Add(path,styles);
            var fonts=styles.Root.Element(X+"fonts");
            var fills=styles.Root.Element(X+"fills");
            var cells=styles.Root.Element(X+"cellXfs");
            if(fonts==null || fills==null || cells==null || styles.Root.Element(X+"borders")==null)
                throw new InvalidDataException("Неполная таблица стилей. Пересохрани книгу как .xlsx.");
            int white=StyleIndex(fonts,FontStyle("FFFFFF",true)),ink=StyleIndex(fonts,FontStyle("132D40",false)),
                bold=StyleIndex(fonts,FontStyle("0D5056",true));
            int head=StyleIndex(fills,FillPattern("solid","11666D")),paper=StyleIndex(fills,FillPattern("solid","EAF8F7")),
                label=StyleIndex(fills,FillPattern("solid","C7F0EA"));
            return new Dictionary<CellStyle,int> {
                {CellStyle.Header,StyleIndex(cells,FormatStyle(white,head,0,"center"))},
                {CellStyle.Number,StyleIndex(cells,FormatStyle(ink,paper,4,"right"))},
                {CellStyle.Money,StyleIndex(cells,FormatStyle(ink,paper,4,"right"))},
                {CellStyle.Percent,StyleIndex(cells,FormatStyle(ink,paper,10,"right"))},
                {CellStyle.TotalLabel,StyleIndex(cells,FormatStyle(bold,label,0,"left"))},
                {CellStyle.Total,StyleIndex(cells,FormatStyle(bold,label,4,"right"))},
                {CellStyle.TotalMoney,StyleIndex(cells,FormatStyle(bold,label,4,"right"))}
            };
        }
    }
}
