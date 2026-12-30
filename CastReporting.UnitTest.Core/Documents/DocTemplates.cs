using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;
using S = DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace CastReporting.UnitTest.Documents
{
    /// <summary>
    /// Temporary directory removed on dispose.
    /// </summary>
    internal sealed class DocTempDir : IDisposable
    {
        public string Dir { get; }

        public DocTempDir()
        {
            Dir = Path.Combine(Path.GetTempPath(), "repgen-doc-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Dir);
        }

        public string PathOf(string name)
        {
            return Path.Combine(Dir, name);
        }

        public void Dispose()
        {
            try { Directory.Delete(Dir, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>
    /// Generates minimal docx / pptx / xlsx templates (and charts) for the document builders tests.
    /// </summary>
    internal static class DocTemplates
    {
        public const string NsC = "http://schemas.openxmlformats.org/drawingml/2006/chart";
        public const string NsA = "http://schemas.openxmlformats.org/drawingml/2006/main";
        public const string NsR = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        public const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        #region WORD

        public static void CreateDocx(string path, Action<MainDocumentPart, W.Body> fill)
        {
            using (var doc = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document))
            {
                var main = doc.AddMainDocumentPart();
                main.Document = new W.Document(new W.Body());
                fill(main, main.Document.Body);
                main.Document.Save();
            }
        }

        public static W.Paragraph TextSdt(string alias, string tag, string placeholder, bool bold)
        {
            var props = new W.SdtProperties();
            if (alias != null) props.Append(new W.SdtAlias { Val = alias });
            if (tag != null) props.Append(new W.Tag { Val = tag });
            var run = new W.Run();
            if (bold) run.Append(new W.RunProperties(new W.Bold()));
            run.Append(new W.Text(placeholder));
            return new W.Paragraph(new W.SdtRun(props, new W.SdtContentRun(run)));
        }

        public static W.SdtBlock BlockSdt(string alias, string tag, params OpenXmlElement[] content)
        {
            var props = new W.SdtProperties();
            if (alias != null) props.Append(new W.SdtAlias { Val = alias });
            if (tag != null) props.Append(new W.Tag { Val = tag });
            return new W.SdtBlock(props, new W.SdtContentBlock(content));
        }

        /// <summary>
        /// Table with a header row and (rows-1) content rows. The header runs are bold when headerBold.
        /// </summary>
        public static W.Table WordTable(int cols, int rows, string description, bool headerBold)
        {
            var table = new W.Table();
            var props = new W.TableProperties();
            if (description != null) props.Append(new W.TableDescription { Val = description });
            table.Append(props);
            var grid = new W.TableGrid();
            for (int c = 0; c < cols; c++) grid.Append(new W.GridColumn { Width = "1000" });
            table.Append(grid);
            for (int r = 0; r < rows; r++)
            {
                var row = new W.TableRow();
                for (int c = 0; c < cols; c++)
                {
                    var run = new W.Run();
                    if (r == 0 && headerBold) run.Append(new W.RunProperties(new W.Bold()));
                    run.Append(new W.Text((r == 0 ? "H" : "C") + c));
                    row.Append(new W.TableCell(new W.TableCellProperties(new W.TableCellWidth { Width = "1000", Type = W.TableWidthUnitValues.Dxa }), new W.Paragraph(run)));
                }
                table.Append(row);
            }
            return table;
        }

        /// <summary>
        /// Inline drawing referencing a chart (relationship id given), with an optional description on the docPr
        /// </summary>
        public static W.Drawing WordChartDrawing(string chartRid, string description)
        {
            string d = description == null ? "" : " descr=\"" + System.Security.SecurityElement.Escape(description) + "\"";
            string xml = "<w:drawing xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">" +
                         "<wp:inline xmlns:wp=\"http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing\">" +
                         "<wp:extent cx=\"5000000\" cy=\"3000000\"/><wp:docPr id=\"7\" name=\"Chart 7\"" + d + "/>" +
                         "<a:graphic xmlns:a=\"" + NsA + "\"><a:graphicData uri=\"" + NsC + "\">" +
                         "<c:chart xmlns:c=\"" + NsC + "\" xmlns:r=\"" + NsR + "\" r:id=\"" + chartRid + "\"/>" +
                         "</a:graphicData></a:graphic></wp:inline></w:drawing>";
            return new W.Drawing(xml);
        }

        /// <summary>
        /// Drawing (no chart) described as a block; used for text boxes.
        /// </summary>
        public static W.Drawing WordPlainDrawing(string description, string boxText)
        {
            string xml = "<w:drawing xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">" +
                         "<wp:inline xmlns:wp=\"http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing\">" +
                         "<wp:extent cx=\"5000000\" cy=\"3000000\"/><wp:docPr id=\"8\" name=\"Box\" descr=\"" + System.Security.SecurityElement.Escape(description) + "\"/>" +
                         (boxText == null ? "" :
                         "<a:graphic xmlns:a=\"" + NsA + "\"><a:graphicData uri=\"http://schemas.microsoft.com/office/word/2010/wordprocessingShape\">" +
                         "<wps:wsp xmlns:wps=\"http://schemas.microsoft.com/office/word/2010/wordprocessingShape\"><wps:txbx><w:txbxContent><w:p><w:r><w:t>" + boxText + "</w:t></w:r></w:p></w:txbxContent></wps:txbx></wps:wsp>" +
                         "</a:graphicData></a:graphic>") +
                         "</wp:inline></w:drawing>";
            return new W.Drawing(xml);
        }

        /// <summary>
        /// Adds a chart part (with embedded workbook) to the part, returns the chart relationship id
        /// </summary>
        public static string AddChart(OpenXmlPartContainer parent, ChartSpec spec)
        {
            ChartPart chartPart;
            if (parent is MainDocumentPart m) chartPart = m.AddNewPart<ChartPart>();
            else if (parent is SlidePart s) chartPart = s.AddNewPart<ChartPart>();
            else throw new ArgumentException("parent");

            string externalRid = null;
            if (spec.WithWorkbook)
            {
                var emb = chartPart.AddEmbeddedPackagePart(ExcelContentType);
                using (var ms = new MemoryStream(ChartWorkbook(spec)))
                {
                    emb.FeedData(ms);
                }
                externalRid = chartPart.GetIdOfPart(emb);
            }
            using (var cs = new MemoryStream(Encoding.UTF8.GetBytes(ChartXml(externalRid, spec))))
            {
                chartPart.FeedData(cs);
            }
            return parent.GetIdOfPart(chartPart);
        }

        #endregion WORD

        #region CHART

        public class ChartSpec
        {
            public bool WithWorkbook = true;
            public bool WithTable = true;
            public bool WithSheetData = true;
            public bool EmptySheetData;
            public bool DanglingRow;
            public bool WithTitle = true;
            public bool WithValueAxis = true;
            public bool WithMinMax;
            public double? MajorUnit;
            public bool DataLabels;
            public bool SecondSeries = true;
            public bool OutOfRangeFormula;
            public bool CachePointWithoutValue;
            public bool HeaderOnly;
            public bool EmptyCell;
            public bool Horizontal;
            public bool DataLabelNoIdx;
            public bool NoChartElement;
            public bool WithoutCaches;
            public bool NoExternalDataElement;
            public bool NoFormula;
            public bool AutoTitleDeleted;
            public bool BogusExternalId;
            public bool ShortCaches;
            public bool Rectangular;
            public bool ExtraCachePoints;
        }

        public static byte[] ChartWorkbook(ChartSpec spec)
        {
            var ms = new MemoryStream();
            using (var doc = SpreadsheetDocument.Create(ms, SpreadsheetDocumentType.Workbook))
            {
                var wb = doc.AddWorkbookPart();
                wb.Workbook = new S.Workbook();
                var sst = wb.AddNewPart<SharedStringTablePart>();
                var strings = new[] { "Categories", "Series 1", "Series 2", "Cat A", "Cat B", "Cat C" };
                sst.SharedStringTable = new S.SharedStringTable(strings.Select(s => new S.SharedStringItem(new S.Text(s))));
                sst.SharedStringTable.Save();

                var wsp = wb.AddNewPart<WorksheetPart>();
                var sheetData = new S.SheetData();
                if (!spec.EmptySheetData)
                {
                    sheetData.Append(new S.Row(SC("A1", 0), SC("B1", 1), SC("C1", 2)) { RowIndex = 1U });
                    sheetData.Append(new S.Row(SC("A2", 3), NC("B2", "1"), NC("C2", "4")) { RowIndex = 2U });
                    sheetData.Append(new S.Row(SC("A3", 4), NC("B3", "2"), NC("C3", "5")) { RowIndex = 3U });
                    sheetData.Append(new S.Row(SC("A4", 5), NC("B4", "3"), NC("C4", "6")) { RowIndex = 4U });
                    if (spec.DanglingRow) sheetData.Append(new S.Row(SC("A5", 3)) { RowIndex = 5U });
                    if (spec.HeaderOnly) { while (sheetData.Elements<S.Row>().Count() > 1) sheetData.Elements<S.Row>().Last().Remove(); }
                    if (spec.EmptyCell) sheetData.Elements<S.Row>().ElementAt(2).Elements<S.Cell>().ElementAt(1).CellValue = null;
                }
                wsp.Worksheet = new S.Worksheet(new S.SheetDimension { Reference = "A1:C4" });
                if (spec.WithSheetData) wsp.Worksheet.Append(sheetData);
                if (spec.WithTable)
                {
                    var tdp = wsp.AddNewPart<TableDefinitionPart>();
                    tdp.Table = new S.Table(new S.TableColumns(
                            new S.TableColumn { Id = 1U, Name = "Categories" },
                            new S.TableColumn { Id = 2U, Name = "Series 1" },
                            new S.TableColumn { Id = 3U, Name = "Series 2" })
                    { Count = 3U })
                    { Id = 1U, Name = "Table1", DisplayName = "Table1", Reference = "A1:C4" };
                    tdp.Table.Save();
                    wsp.Worksheet.Append(new S.TableParts(new S.TablePart { Id = wsp.GetIdOfPart(tdp) }) { Count = 1U });
                }
                wsp.Worksheet.Save();
                wb.Workbook.Append(new S.Sheets(new S.Sheet { Name = "Sheet1", SheetId = 1U, Id = wb.GetIdOfPart(wsp) }));
                wb.Workbook.Save();
            }
            return ms.ToArray();
        }

        private static S.Cell SC(string r, int idx)
        {
            return new S.Cell(new S.CellValue(idx.ToString())) { CellReference = r, DataType = S.CellValues.SharedString };
        }

        private static S.Cell NC(string r, string v)
        {
            return new S.Cell(new S.CellValue(v)) { CellReference = r };
        }

        public static string ChartXml(string externalRid, ChartSpec spec)
        {
            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append("<c:chartSpace xmlns:c=\"" + NsC + "\" xmlns:a=\"" + NsA + "\" xmlns:r=\"" + NsR + "\">");
            if (!spec.NoChartElement) sb.Append("<c:chart>");
            if (spec.WithTitle) sb.Append("<c:title><c:tx><c:rich><a:bodyPr/><a:p><a:r><a:t>My title</a:t></a:r></a:p></c:rich></c:tx></c:title>");
            if (spec.AutoTitleDeleted) sb.Append("<c:autoTitleDeleted val=\"0\"/>");
            sb.Append("<c:plotArea><c:barChart><c:barDir val=\"col\"/><c:grouping val=\"clustered\"/>");
            sb.Append(Series(0, "B", spec));
            if (spec.SecondSeries) sb.Append(Series(1, "C", spec));
            sb.Append("<c:axId val=\"10\"/><c:axId val=\"20\"/></c:barChart>");
            sb.Append("<c:catAx><c:axId val=\"10\"/><c:scaling><c:orientation val=\"minMax\"/></c:scaling><c:delete val=\"0\"/><c:axPos val=\"b\"/><c:crossAx val=\"20\"/></c:catAx>");
            if (spec.WithValueAxis)
            {
                sb.Append("<c:valAx><c:axId val=\"20\"/><c:scaling><c:orientation val=\"minMax\"/>");
                if (spec.WithMinMax) sb.Append("<c:max val=\"4\"/><c:min val=\"0\"/>");
                sb.Append("</c:scaling><c:delete val=\"0\"/><c:axPos val=\"l\"/><c:crossAx val=\"10\"/>");
                if (spec.MajorUnit.HasValue) sb.Append("<c:majorUnit val=\"" + spec.MajorUnit.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\"/>");
                sb.Append("</c:valAx>");
            }
            sb.Append("</c:plotArea>");
            if (!spec.NoChartElement) sb.Append("</c:chart>");
            if (spec.BogusExternalId) externalRid = "rId999";
            if (externalRid != null && !spec.NoExternalDataElement)
                sb.Append("<c:externalData r:id=\"" + externalRid + "\"><c:autoUpdate val=\"0\"/></c:externalData>");
            sb.Append("</c:chartSpace>");
            return sb.ToString();
        }

        private static string Series(int i, string col, ChartSpec spec)
        {
            string sheet = "Sheet1!";
            string txF = spec.NoFormula ? "" : "<c:f>" + sheet + "$" + col + "$1</c:f>";
            var sb = new StringBuilder();
            sb.Append("<c:ser><c:idx val=\"" + i + "\"/><c:order val=\"" + i + "\"/>");
            sb.Append("<c:tx><c:strRef>" + txF);
            if (!spec.WithoutCaches) sb.Append("<c:strCache><c:ptCount val=\"1\"/><c:pt idx=\"0\"><c:v>old</c:v></c:pt></c:strCache>");
            sb.Append("</c:strRef></c:tx>");
            if (spec.DataLabels)
            {
                sb.Append("<c:dLbls>");
                for (int d = 0; d < 2; d++)
                    sb.Append("<c:dLbl>" + (spec.DataLabelNoIdx ? "" : "<c:idx val=\"" + d + "\"/>") + "<c:tx><c:rich><a:bodyPr/><a:p><a:r><a:t>lbl" + d + "</a:t></a:r></a:p></c:rich></c:tx><c:showVal val=\"1\"/></c:dLbl>");
                sb.Append("<c:showVal val=\"0\"/></c:dLbls>");
            }
            sb.Append("<c:cat><c:strRef><c:f>" + sheet + "$A$2:$A$4</c:f>");
            if (!spec.WithoutCaches)
            {
                int catPts = spec.ShortCaches ? 1 : (spec.ExtraCachePoints ? 5 : 3);
                sb.Append("<c:strCache><c:ptCount val=\"" + catPts + "\"/>");
                for (int p = 0; p < catPts; p++) sb.Append("<c:pt idx=\"" + p + "\"><c:v>x</c:v></c:pt>");
                sb.Append("</c:strCache>");
            }
            sb.Append("</c:strRef></c:cat>");
            string valF = spec.OutOfRangeFormula && i == 1 ? sheet + "$Z$40:$Z$42" : sheet + "$" + col + "$2:$" + col + "$4";
            int valPts = spec.ShortCaches ? 1 : 3;
            if (spec.Rectangular && i == 0) { valF = sheet + "$B$2:$C$4"; valPts = 6; }
            if (spec.Horizontal && i == 0) { valF = sheet + "$B$2:$C$2"; valPts = 2; }
            sb.Append("<c:val><c:numRef><c:f>" + valF + "</c:f>");
            if (!spec.WithoutCaches)
            {
                sb.Append("<c:numCache><c:formatCode>General</c:formatCode><c:ptCount val=\"" + valPts + "\"/>");
                for (int p = 0; p < valPts; p++) sb.Append("<c:pt idx=\"" + p + "\">" + (spec.CachePointWithoutValue && p == 0 ? "" : "<c:v>0</c:v>") + "</c:pt>");
                sb.Append("</c:numCache>");
            }
            sb.Append("</c:numRef></c:val></c:ser>");
            return sb.ToString();
        }

        #endregion CHART

        #region POWERPOINT

        public static void CreatePptx(string path, Action<SlidePart, P.ShapeTree> fill)
        {
            using (var doc = PresentationDocument.Create(path, PresentationDocumentType.Presentation))
            {
                var pp = doc.AddPresentationPart();
                pp.Presentation = new P.Presentation();
                var slidePart = pp.AddNewPart<SlidePart>();
                var tree = new P.ShapeTree(
                    new P.NonVisualGroupShapeProperties(
                        new P.NonVisualDrawingProperties { Id = 1U, Name = "" },
                        new P.NonVisualGroupShapeDrawingProperties(),
                        new P.ApplicationNonVisualDrawingProperties()),
                    new P.GroupShapeProperties());
                slidePart.Slide = new P.Slide(new P.CommonSlideData(tree));
                fill(slidePart, tree);
                slidePart.Slide.Save();
                pp.Presentation.SlideIdList = new P.SlideIdList(new P.SlideId { Id = 256U, RelationshipId = pp.GetIdOfPart(slidePart) });
                pp.Presentation.Save();
            }
        }

        public static P.Shape PptTextShape(uint id, string description, string text)
        {
            return new P.Shape(
                new P.NonVisualShapeProperties(
                    new P.NonVisualDrawingProperties { Id = id, Name = "Text " + id, Description = description },
                    new P.NonVisualShapeDrawingProperties(),
                    new P.ApplicationNonVisualDrawingProperties()),
                new P.ShapeProperties(),
                new P.TextBody(new A.BodyProperties(), new A.ListStyle(),
                    new A.Paragraph(
                        new A.Run(new A.RunProperties { Language = "en-US", Bold = true }, new A.Text(text)),
                        new A.EndParagraphRunProperties())));
        }

        public static P.GraphicFrame PptTable(uint id, string description, int cols, int rows, bool withRowIds, bool withCellProps = true, bool odd = false, bool extraRun = false)
        {
            var grid = new A.TableGrid();
            for (int c = 0; c < cols; c++) grid.Append(new A.GridColumn { Width = 1000000L });
            var table = new A.Table(new A.TableProperties(), grid);
            for (int r = 0; r < rows; r++)
            {
                var row = new A.TableRow { Height = 370840L };
                for (int c = 0; c < cols; c++)
                {
                    string txt = (r == 0 ? "H" : "C") + c;
                    var cell = new A.TableCell();
                    if (!odd || c > 2)
                        cell.Append(new A.TextBody(new A.BodyProperties(), new A.ListStyle(),
                            ParagraphOf(txt, extraRun)));
                    else if (c == 1)
                        cell.Append(new A.TextBody(new A.BodyProperties(), new A.ListStyle()));   // no paragraph
                    else if (c == 2)
                        cell.Append(new A.TextBody(new A.BodyProperties(), new A.ListStyle(), new A.Paragraph(new A.EndParagraphRunProperties())));   // no run
                    if (withCellProps) cell.Append(new A.TableCellProperties(new A.SolidFill(new A.RgbColorModelHex { Val = "00FF00" })));
                    row.Append(cell);
                }
                if (withRowIds)
                {
                    var unk = new OpenXmlUnknownElement("a16", "rowId", "http://schemas.microsoft.com/office/drawing/2014/main");
                    unk.SetAttribute(new OpenXmlAttribute("", "val", "", "12345"));
                    row.Append(new A.ExtensionList(new A.Extension(unk) { Uri = "{0D108BD9-81ED-4DB2-BD59-A6C34878D82A}" }));
                }
                table.Append(row);
            }
            return new P.GraphicFrame(
                new P.NonVisualGraphicFrameProperties(
                    new P.NonVisualDrawingProperties { Id = id, Name = "Table " + id, Description = description },
                    new P.NonVisualGraphicFrameDrawingProperties(),
                    new P.ApplicationNonVisualDrawingProperties()),
                new P.Transform(),
                new A.Graphic(new A.GraphicData(table) { Uri = "http://schemas.openxmlformats.org/drawingml/2006/table" }));
        }

        private static A.Paragraph ParagraphOf(string txt, bool extraRun)
        {
            var p = new A.Paragraph(new A.Run(new A.RunProperties { Language = "en-US" }, new A.Text(txt)));
            if (extraRun) p.Append(new A.Run(new A.RunProperties { Language = "en-US" }, new A.Text("extra")));
            return p;
        }

        public static P.GraphicFrame PptChartFrame(uint id, string description, string chartRid)
        {
            var chartRef = new DocumentFormat.OpenXml.Drawing.Charts.ChartReference { Id = chartRid };
            return new P.GraphicFrame(
                new P.NonVisualGraphicFrameProperties(
                    new P.NonVisualDrawingProperties { Id = id, Name = "Chart " + id, Description = description },
                    new P.NonVisualGraphicFrameDrawingProperties(),
                    new P.ApplicationNonVisualDrawingProperties()),
                new P.Transform(),
                new A.Graphic(new A.GraphicData(chartRef) { Uri = NsC }));
        }

        #endregion POWERPOINT

        #region EXCEL

        /// <summary>
        /// Workbook with shared strings cells. Each tuple is (cell reference, text). Numeric cells are given as ("A1", "#12").
        /// </summary>
        public static void CreateXlsx(string path, Action<WorkbookPart, WorksheetPart, S.SheetData> extra, params Tuple<string, string>[] cells)
        {
            using (var doc = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook))
            {
                var wb = doc.AddWorkbookPart();
                wb.Workbook = new S.Workbook();
                var sst = wb.AddNewPart<SharedStringTablePart>();
                var strings = new List<string>();
                sst.SharedStringTable = new S.SharedStringTable();
                var wsp = wb.AddNewPart<WorksheetPart>();
                var sheetData = new S.SheetData();
                var byRow = cells.GroupBy(c => uint.Parse(new string(c.Item1.Where(char.IsDigit).ToArray()))).OrderBy(g => g.Key);
                foreach (var g in byRow)
                {
                    var row = new S.Row { RowIndex = g.Key };
                    foreach (var c in g)
                    {
                        if (c.Item2.StartsWith("#"))
                        {
                            row.Append(new S.Cell(new S.CellValue(c.Item2.Substring(1))) { CellReference = c.Item1 });
                        }
                        else if (c.Item2.StartsWith("="))
                        {
                            row.Append(new S.Cell(new S.CellFormula(c.Item2.Substring(1)), new S.CellValue("5")) { CellReference = c.Item1 });
                        }
                        else
                        {
                            strings.Add(c.Item2);
                            row.Append(new S.Cell(new S.CellValue((strings.Count - 1).ToString())) { CellReference = c.Item1, DataType = S.CellValues.SharedString });
                        }
                    }
                    sheetData.Append(row);
                }
                foreach (var s in strings) sst.SharedStringTable.Append(new S.SharedStringItem(new S.Text(s)));
                sst.SharedStringTable.Save();
                wsp.Worksheet = new S.Worksheet(sheetData);
                extra?.Invoke(wb, wsp, sheetData);
                wsp.Worksheet.Save();
                wb.Workbook.Append(new S.Sheets(new S.Sheet { Name = "Sheet1", SheetId = 1U, Id = wb.GetIdOfPart(wsp) }));
                wb.Workbook.Save();
            }
        }

        /// <summary>
        /// Reads every cell of the first sheet: reference => text (shared strings resolved)
        /// </summary>
        public static Dictionary<string, string> ReadCells(string xlsxPath)
        {
            var res = new Dictionary<string, string>();
            using (var doc = SpreadsheetDocument.Open(xlsxPath, false))
            {
                ReadCells(doc, res);
            }
            return res;
        }

        public static Dictionary<string, string> ReadCells(Stream xlsx)
        {
            var res = new Dictionary<string, string>();
            using (var doc = SpreadsheetDocument.Open(xlsx, false))
            {
                ReadCells(doc, res);
            }
            return res;
        }

        private static void ReadCells(SpreadsheetDocument doc, Dictionary<string, string> res)
        {
            var wb = doc.WorkbookPart;
            var sst = wb.SharedStringTablePart?.SharedStringTable.Elements<S.SharedStringItem>().ToList();
            foreach (var wsp in wb.WorksheetParts)
            {
                foreach (var c in wsp.Worksheet.Descendants<S.Cell>())
                {
                    string v = c.CellValue?.Text;
                    if (c.DataType != null && c.DataType.Value == S.CellValues.SharedString && v != null)
                        v = sst[int.Parse(v)].InnerText;
                    res[c.CellReference.Value] = v;
                }
            }
        }

        #endregion EXCEL

        #region READERS

        /// <summary>
        /// Text of all w:t elements, in document order, joined with '|'
        /// </summary>
        public static string WordTexts(string docxPath)
        {
            using (var doc = WordprocessingDocument.Open(docxPath, false))
            {
                return string.Join("|", doc.MainDocumentPart.Document.Descendants<W.Text>().Select(t => t.Text));
            }
        }

        #endregion READERS
    }
}
