using System;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
class ValidateBooks {
    static int Main(string[] names) {
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        int ret=0;
        var check=new OpenXmlValidator(FileFormatVersions.Office2019);
        foreach (string name in names) {
            using(var doc=SpreadsheetDocument.Open(name,false)) {
                var issues=check.Validate(doc).Take(20).ToArray();
                var pages=doc.WorkbookPart.WorksheetParts.ToList();
                var graphs=pages.Where(p=>p.DrawingsPart!=null).Sum(p=>p.DrawingsPart.ChartParts.Count());
                Console.WriteLine(Path.GetFileName(name)+"  "+pages.Count+" sheets   "+graphs+" charts   "+issues.Length+" issues");
                foreach(var e in issues) {
                    Console.WriteLine(e.Description+" [ "+(e.Path==null?"?":e.Path.XPath)+" in "+(e.Part==null?"document":e.Part.Uri.ToString())+" ]");ret=1;
                }
            }
        }
        return ret;
    }
}
