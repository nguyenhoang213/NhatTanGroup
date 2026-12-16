using System.IO.Compression;
using System.Xml;
using System.Globalization;
namespace NhatTanRevenue.Web.Services;
public static class ExcelExport
{
    public static byte[] Write(IEnumerable<object[]> rows)
    {
        using var stream=new MemoryStream();
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Create,true)) {
            void Add(string name,string value) { using var w=new StreamWriter(zip.CreateEntry(name).Open()); w.Write(value); }
            Add("[Content_Types].xml","<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Add("_rels/.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Add("xl/workbook.xml","<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Báo cáo mô phỏng\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Add("xl/_rels/workbook.xml.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
            using var xml=XmlWriter.Create(zip.CreateEntry("xl/worksheets/sheet1.xml").Open(),new XmlWriterSettings{Encoding=new System.Text.UTF8Encoding(false)});
            const string ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            xml.WriteStartElement("worksheet",ns); xml.WriteStartElement("sheetData",ns);
            foreach(var row in rows) { xml.WriteStartElement("row",ns); foreach(var v in row) {
                xml.WriteStartElement("c",ns);
                if(v is decimal or double or int or long) { xml.WriteElementString("v",ns,Convert.ToString(v,CultureInfo.InvariantCulture)); }
                else { xml.WriteAttributeString("t","inlineStr"); xml.WriteStartElement("is",ns); xml.WriteElementString("t",ns,v?.ToString()??""); xml.WriteEndElement(); }
                xml.WriteEndElement();
            } xml.WriteEndElement(); } xml.WriteEndElement(); xml.WriteEndElement();
        }
        return stream.ToArray();
    }
}
