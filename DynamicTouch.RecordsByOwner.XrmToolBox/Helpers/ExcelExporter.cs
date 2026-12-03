using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace DynamicTouch.RecordsByOwner
{
    internal static class ExcelExporter
    {
        private static readonly XNamespace SpreadsheetNamespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace RelationshipNamespace = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace PackageRelationshipNamespace = "http://schemas.openxmlformats.org/package/2006/relationships";
        private static readonly XNamespace ContentTypeNamespace = "http://schemas.openxmlformats.org/package/2006/content-types";

        public static void Export(string filePath, IList<IList<object>> summaryRows, IList<IList<object>> ownerRows)
        {
            using (var stream = new FileStream(filePath, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, false))
            {
                WriteXml(archive, "[Content_Types].xml", CreateContentTypes());
                WriteXml(archive, "_rels/.rels", CreatePackageRelationships());
                WriteXml(archive, "xl/workbook.xml", CreateWorkbook());
                WriteXml(archive, "xl/_rels/workbook.xml.rels", CreateWorkbookRelationships());
                WriteXml(archive, "xl/worksheets/sheet1.xml", CreateWorksheet(summaryRows));
                WriteXml(archive, "xl/worksheets/sheet2.xml", CreateWorksheet(ownerRows));
            }
        }

        private static XDocument CreateContentTypes()
        {
            return new XDocument(
                new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(ContentTypeNamespace + "Types",
                    new XElement(ContentTypeNamespace + "Default",
                        new XAttribute("Extension", "rels"),
                        new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                    new XElement(ContentTypeNamespace + "Default",
                        new XAttribute("Extension", "xml"),
                        new XAttribute("ContentType", "application/xml")),
                    new XElement(ContentTypeNamespace + "Override",
                        new XAttribute("PartName", "/xl/workbook.xml"),
                        new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                    new XElement(ContentTypeNamespace + "Override",
                        new XAttribute("PartName", "/xl/worksheets/sheet1.xml"),
                        new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")),
                    new XElement(ContentTypeNamespace + "Override",
                        new XAttribute("PartName", "/xl/worksheets/sheet2.xml"),
                        new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"))));
        }

        private static XDocument CreatePackageRelationships()
        {
            return new XDocument(
                new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(PackageRelationshipNamespace + "Relationships",
                    new XElement(PackageRelationshipNamespace + "Relationship",
                        new XAttribute("Id", "rId1"),
                        new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
                        new XAttribute("Target", "xl/workbook.xml"))));
        }

        private static XDocument CreateWorkbook()
        {
            return new XDocument(
                new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(SpreadsheetNamespace + "workbook",
                    new XAttribute(XNamespace.Xmlns + "r", RelationshipNamespace),
                    new XElement(SpreadsheetNamespace + "sheets",
                        new XElement(SpreadsheetNamespace + "sheet",
                            new XAttribute("name", "Summary"),
                            new XAttribute("sheetId", "1"),
                            new XAttribute(RelationshipNamespace + "id", "rId1")),
                        new XElement(SpreadsheetNamespace + "sheet",
                            new XAttribute("name", "By owner"),
                            new XAttribute("sheetId", "2"),
                            new XAttribute(RelationshipNamespace + "id", "rId2")))));
        }

        private static XDocument CreateWorkbookRelationships()
        {
            return new XDocument(
                new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(PackageRelationshipNamespace + "Relationships",
                    new XElement(PackageRelationshipNamespace + "Relationship",
                        new XAttribute("Id", "rId1"),
                        new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                        new XAttribute("Target", "worksheets/sheet1.xml")),
                    new XElement(PackageRelationshipNamespace + "Relationship",
                        new XAttribute("Id", "rId2"),
                        new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                        new XAttribute("Target", "worksheets/sheet2.xml"))));
        }

        private static XDocument CreateWorksheet(IList<IList<object>> rows)
        {
            var sheetData = new XElement(SpreadsheetNamespace + "sheetData");
            for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
            {
                var rowNumber = rowIndex + 1;
                var row = new XElement(SpreadsheetNamespace + "row", new XAttribute("r", rowNumber));
                for (var columnIndex = 0; columnIndex < rows[rowIndex].Count; columnIndex++)
                {
                    var cellReference = GetColumnName(columnIndex + 1) + rowNumber.ToString(CultureInfo.InvariantCulture);
                    row.Add(CreateCell(cellReference, rows[rowIndex][columnIndex]));
                }
                sheetData.Add(row);
            }

            var worksheet = new XElement(SpreadsheetNamespace + "worksheet",
                new XElement(SpreadsheetNamespace + "sheetViews",
                    new XElement(SpreadsheetNamespace + "sheetView",
                        new XAttribute("workbookViewId", "0"),
                        new XElement(SpreadsheetNamespace + "pane",
                            new XAttribute("ySplit", "1"),
                            new XAttribute("topLeftCell", "A2"),
                            new XAttribute("activePane", "bottomLeft"),
                            new XAttribute("state", "frozen")))),
                new XElement(SpreadsheetNamespace + "sheetFormatPr", new XAttribute("defaultRowHeight", "15")),
                sheetData);

            if (rows.Count > 0 && rows[0].Count > 0)
            {
                worksheet.Add(new XElement(SpreadsheetNamespace + "autoFilter",
                    new XAttribute("ref", "A1:" + GetColumnName(rows[0].Count) + Math.Max(1, rows.Count).ToString(CultureInfo.InvariantCulture))));
            }

            return new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), worksheet);
        }

        private static XElement CreateCell(string reference, object value)
        {
            var cell = new XElement(SpreadsheetNamespace + "c", new XAttribute("r", reference));
            if (value is byte || value is short || value is int || value is long || value is float || value is double || value is decimal)
            {
                cell.Add(new XAttribute("t", "n"));
                cell.Add(new XElement(SpreadsheetNamespace + "v", Convert.ToString(value, CultureInfo.InvariantCulture)));
            }
            else
            {
                cell.Add(new XAttribute("t", "inlineStr"));
                cell.Add(new XElement(SpreadsheetNamespace + "is",
                    new XElement(SpreadsheetNamespace + "t",
                        new XAttribute(XNamespace.Xml + "space", "preserve"),
                        Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty)));
            }
            return cell;
        }

        private static string GetColumnName(int columnNumber)
        {
            var name = string.Empty;
            while (columnNumber > 0)
            {
                var remainder = (columnNumber - 1) % 26;
                name = (char)('A' + remainder) + name;
                columnNumber = (columnNumber - 1) / 26;
            }
            return name;
        }

        private static void WriteXml(ZipArchive archive, string entryName, XDocument document)
        {
            var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
            using (var stream = entry.Open())
            using (var writer = XmlWriter.Create(stream, new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(false),
                Indent = false
            }))
            {
                document.Save(writer);
            }
        }
    }
}
