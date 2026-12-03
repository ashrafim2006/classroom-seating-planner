using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Xml.Linq;

internal static class Files {
 static XDocument Read(ZipArchive z,string path){var entry=z.GetEntry(path);if(entry==null||entry.Length>32000000)throw new InvalidDataException("ساختار فایل اکسل قابل خواندن نیست.");using(var stream=entry.Open())return XDocument.Load(stream);}
 public static List<string> Names(string file){
 using(var z=ZipFile.OpenRead(file)){
 XNamespace x="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
 var book=Read(z,"xl/workbook.xml");var sheet=book.Descendants(x+"sheet").First();string id=sheet.Attributes().First(a=>a.Name.LocalName=="id").Value;
 var rel=Read(z,"xl/_rels/workbook.xml.rels").Root.Elements().First(a=>(string)a.Attribute("Id")==id);
 var target=new Uri(new Uri("http://local/xl/workbook.xml"),(string)rel.Attribute("Target")).AbsolutePath.TrimStart('/');
 var strings=z.GetEntry("xl/sharedStrings.xml")==null?new string[0]:Read(z,"xl/sharedStrings.xml").Descendants(x+"si").Select(a=>string.Concat(a.Descendants(x+"t").Select(t=>t.Value))).ToArray();
 var names=new List<string>();foreach(var c in Read(z,target).Descendants(x+"c")){var addr=(string)c.Attribute("r")??"";if(addr.Length<2||addr[0]!='A'||!char.IsDigit(addr[1]))continue;string type=(string)c.Attribute("t");string value=(string)c.Element(x+"v")??"";if(type=="s")value=strings[int.Parse(value)];if(type=="inlineStr")value=string.Concat(c.Descendants(x+"t").Select(t=>t.Value));value=value.Trim();if(names.Count==0&&new[]{"نام","نام و نام خانوادگی","نام دانش‌آموز","name"}.Contains(value.ToLowerInvariant()))continue;if(value.Length>0)names.Add(value);}return names;}}
 public static byte[] ExcelTemplate(){
    using(var buffer=new MemoryStream()){
        using(var archive=new ZipArchive(buffer,ZipArchiveMode.Create,true)){
            WritePart(archive,"[Content_Types].xml",
                "<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Default Extension='xml' ContentType='application/xml'/><Override PartName='/xl/workbook.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml'/><Override PartName='/xl/worksheets/sheet1.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml'/></Types>");
            const string types="http://schemas.openxmlformats.org/officeDocument/2006/relationships/";
            const string rels="<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'>";
            WritePart(archive,"_rels/.rels",rels+"<Relationship Id='rId1' Type='"+types+"officeDocument' Target='xl/workbook.xml'/></Relationships>");
            WritePart(archive,"xl/_rels/workbook.xml.rels",rels+"<Relationship Id='rId1' Type='"+types+"worksheet' Target='worksheets/sheet1.xml'/></Relationships>");
            const string ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            WritePart(archive,"xl/workbook.xml","<workbook xmlns='"+ns+"' xmlns:r='"+types.TrimEnd('/')+"'><bookViews><workbookView/></bookViews><sheets><sheet name='دانش‌آموزان' sheetId='1' r:id='rId1'/></sheets></workbook>");
            WritePart(archive,"xl/worksheets/sheet1.xml","<worksheet xmlns='"+ns+"'><sheetViews><sheetView workbookViewId='0' rightToLeft='1'/></sheetViews><cols><col min='1' max='1' width='38' customWidth='1'/></cols><sheetData><row r='1'><c r='A1' t='inlineStr'><is><t>نام و نام خانوادگی</t></is></c></row></sheetData></worksheet>");
        }
        return buffer.ToArray();
    }
 }
 static void WritePart(ZipArchive archive,string path,string content){
    using(var writer=new StreamWriter(archive.CreateEntry(path).Open(),new UTF8Encoding(false)))writer.Write(content);
 }

 public static byte[] Pdf(byte[] jpeg){using(var m=new MemoryStream()){Action<string> put=s=>{var b=Encoding.ASCII.GetBytes(s);m.Write(b,0,b.Length);};var offsets=new List<long>();Action<int> obj=n=>{offsets.Add(m.Position);put(n+" 0 obj\n");};put("%PDF-1.4\n");obj(1);put("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");obj(2);put("<< /Type /Pages /Count 1 /Kids [3 0 R] >>\nendobj\n");obj(3);put("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Resources << /XObject << /Im 4 0 R >> >> /Contents 5 0 R >>\nendobj\n");obj(4);put("<< /Type /XObject /Subtype /Image /Width 1920 /Height 1280 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length "+jpeg.Length+" >>\nstream\n");m.Write(jpeg,0,jpeg.Length);put("\nendstream\nendobj\n");obj(5);string draw="q 810 0 0 540 16 27 cm /Im Do Q\n";put("<< /Length "+draw.Length+" >>\nstream\n"+draw+"endstream\nendobj\n");long cross=m.Position;put("xref\n0 6\n0000000000 65535 f \n");foreach(long o in offsets)put(o.ToString("D10",System.Globalization.CultureInfo.InvariantCulture)+" 00000 n \n");put("trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n"+cross+"\n%%EOF");return m.ToArray();}}
}

