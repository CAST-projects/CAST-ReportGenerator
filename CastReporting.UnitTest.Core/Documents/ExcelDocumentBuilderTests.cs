using CastReporting.Reporting.Builder;
using CastReporting.Reporting.ReportingModel;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using S = DocumentFormat.OpenXml.Spreadsheet;

namespace CastReporting.UnitTest.Documents
{
    [TestClass]
    public class ExcelDocumentBuilderTests
    {
        private static Type ExcelBuilderType => DocData.ReportingType("CastReporting.Reporting.Builder.ExcelDocumentBuilder");
        private static Type DocBuilderType => DocData.ReportingType("CastReporting.Reporting.Builder.DocumentBuilderBase");

        [TestInitialize]
        public void Initialize()
        {
            CastReporting.UnitTest.Reporting.TestUtility.SetCulture("invariant");
        }

        private static Tuple<string, string> Cell(string reference, string text)
        {
            return Tuple.Create(reference, text);
        }

        /// <summary>
        /// Builds a report from the template (copied as the final temp file) and returns the cells of the result.
        /// </summary>
        private static Dictionary<string, string> BuildAndRead(DocTempDir tmp, ReportData data, string template)
        {
            string final = tmp.PathOf("final.xlsx");
            File.Copy(template, final);
            using (var builder = BuilderFactory.CreateBuilder(data, final))
            {
                builder.BuildDocument();
            }
            return DocTemplates.ReadCells(final);
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestTextAndTablePlaceholders()
        {
            using (var tmp = new DocTempDir())
            {
                string template = tmp.PathOf("t.xlsx");
                DocTemplates.CreateXlsx(template, (wb, wsp, sd) =>
                {
                    var merge = new S.MergeCells(new S.MergeCell { Reference = "A6:B6" }, new S.MergeCell { Reference = "A1:B2" });
                    wsp.Worksheet.Append(merge);
                    wsp.Worksheet.Append(new S.Hyperlinks(new S.Hyperlink { Reference = "A6", Location = "Sheet1!A1" }));
                },
                    Cell("A1", "plain text"), Cell("B1", "#42"), Cell("C1", "=B1*2"),
                    Cell("A2", "Name:"), Cell("B2", "RepGen:TEXT;APPLICATION_NAME"),
                    Cell("A3", "RepGen:TEXT;NO_SUCH_BLOCK"), Cell("B3", "RepGen:UNKNOWN;X"), Cell("C3", "RepGen:TABLE;NO_SUCH_BLOCK"),
                    Cell("A4", "RepGen:" + DocData.GenericTableAlias),
                    Cell("A5", "after one"), Cell("A6", "after two"));

                var cells = BuildAndRead(tmp, DocData.WithSnapshot(tmp.PathOf("t.xlsx")), template);

                Assert.AreEqual("plain text", cells["A1"]);
                Assert.AreEqual("42", cells["B1"]);
                Assert.AreEqual("MyApp", cells["B2"], "text placeholder replaced");
                Assert.AreEqual("RepGen:TEXT;NO_SUCH_BLOCK", cells["A3"], "unknown text block keeps the placeholder");
                Assert.AreEqual("RepGen:UNKNOWN;X", cells["B3"]);
                Assert.IsNull(cells["C1"], "the cached value of a formula is dropped to force the computation");
                // table written from the placeholder cell
                Assert.AreEqual("Snapshots", cells["A4"]);
                Assert.AreEqual("Efficiency", cells["B4"]);
                Assert.AreEqual("Total Quality Index", cells["C4"]);
                Assert.AreEqual("Robustness", cells["D4"]);
                Assert.AreEqual("PreVersion 1.5.0 sprint 2 shot 2 - V-1.5.0_Sprint 2_2", cells["A5"]);
                Assert.AreEqual("2.59", cells["B5"]);
                Assert.AreEqual("2.78", cells["C5"]);
                Assert.AreEqual("3.19", cells["D5"]);
                Assert.IsTrue(cells.Values.Contains("after one"), "existing rows are kept");
                Assert.IsTrue(cells.Values.Contains("after two"));
            }
        }

        [TestMethod]
        public void TestNumericTextValueIsStoredAsNumber()
        {
            using (var tmp = new DocTempDir())
            {
                string template = tmp.PathOf("t.xlsx");
                DocTemplates.CreateXlsx(template, null, Cell("A1", "RepGen:TEXT;APPLICATION_NAME"), Cell("A2", "RepGen:TEXT;APPLICATION_NAME;X=1"));
                string final = tmp.PathOf("final.xlsx");
                File.Copy(template, final);
                using (var builder = BuilderFactory.CreateBuilder(DocData.WithApplication(template, "12.5"), final))
                {
                    builder.BuildDocument();
                }
                using (var doc = SpreadsheetDocument.Open(final, false))
                {
                    var cell = doc.WorkbookPart.WorksheetParts.Single().Worksheet.Descendants<S.Cell>().First();
                    Assert.AreEqual(S.CellValues.Number, cell.DataType.Value);
                    Assert.AreEqual("12.5", cell.CellValue.Text);
                }
            }
        }

        [TestMethod]
        public void TestBuildWithoutFileNameFails()
        {
            using (var tmp = new DocTempDir())
            {
                string template = tmp.PathOf("t.xlsx");
                DocTemplates.CreateXlsx(template, null, Cell("A1", "x"));
                var data = DocData.WithApplication(template, "MyApp");
                using (var builder = BuilderFactory.CreateBuilder(data, tmp.PathOf("final.xlsx")))
                {
                    builder.ReportData.FileName = "";
                    Assert.ThrowsException<InvalidOperationException>(() => builder.BuildDocument());
                }
            }
        }

        [TestMethod]
        public void TestUnsupportedMembersOfTheBuilder()
        {
            using (var tmp = new DocTempDir())
            {
                string template = tmp.PathOf("t.xlsx");
                DocTemplates.CreateXlsx(template, null, Cell("A1", "x"));
                using (var builder = BuilderFactory.CreateBuilder(DocData.WithApplication(template, "MyApp"), tmp.PathOf("final.xlsx")))
                {
                    var getBlocks = ExcelBuilderType.GetMethod("GetBlocks", BindingFlags.NonPublic | BindingFlags.Instance);
                    var ex = Assert.ThrowsException<TargetInvocationException>(() => getBlocks.Invoke(builder, new object[] { null }));
                    Assert.IsInstanceOfType(ex.InnerException, typeof(NotImplementedException));

                    var getConfig = ExcelBuilderType.GetMethods(BindingFlags.NonPublic | BindingFlags.Instance)
                        .First(m => m.Name == "GetBlockConfiguration" && m.GetParameters()[0].ParameterType == typeof(CastReporting.Reporting.Builder.BlockProcessing.BlockItem));
                    Assert.IsNull(getConfig.Invoke(builder, new object[] { null }));

                    var getConfigStr = ExcelBuilderType.GetMethods(BindingFlags.NonPublic | BindingFlags.Instance)
                        .First(m => m.Name == "GetBlockConfiguration" && m.GetParameters()[0].ParameterType == typeof(string));
                    var config = (CastReporting.Reporting.Builder.BlockProcessing.BlockConfiguration)getConfigStr.Invoke(builder, new object[] { "TEXT;MY_NAME;A=1,B=2" });
                    Assert.AreEqual("TEXT", config.Type);
                    Assert.AreEqual("MY_NAME", config.Name);
                    Assert.AreEqual("1", config.Options["A"]);
                    Assert.AreEqual("2", config.Options["B"]);
                }
            }
        }

        [TestMethod]
        public void TestBlockConfigurationParsing()
        {
            foreach (var type in new[] { ExcelBuilderType, DocBuilderType })
            {
                // alias + tag
                var c = (CastReporting.Reporting.Builder.BlockProcessing.BlockConfiguration)DocData.InvokeStatic(type, "GetBlockConfiguration", "TEXT;NAME", "A=1,B,C=3");
                Assert.AreEqual("TEXT", c.Type);
                Assert.AreEqual("NAME", c.Name);
                Assert.AreEqual(3, c.Options.Count);
                Assert.AreEqual("", c.Options["B"]);
                Assert.AreEqual("3", c.Options["C"]);

                // alias with options as extra parts
                c = (CastReporting.Reporting.Builder.BlockProcessing.BlockConfiguration)DocData.InvokeStatic(type, "GetBlockConfiguration", "TEXT;NAME;A=1;B=2", null);
                Assert.AreEqual("1", c.Options["A"]);
                Assert.AreEqual("2", c.Options["B"]);

                // tag only
                c = (CastReporting.Reporting.Builder.BlockProcessing.BlockConfiguration)DocData.InvokeStatic(type, "GetBlockConfiguration", null, "GRAPH;NAME;A=1,B=2");
                Assert.AreEqual("GRAPH", c.Type);
                Assert.AreEqual("2", c.Options["B"]);

                // tag only, without options
                c = (CastReporting.Reporting.Builder.BlockProcessing.BlockConfiguration)DocData.InvokeStatic(type, "GetBlockConfiguration", null, "GRAPH;NAME");
                Assert.AreEqual("NAME", c.Name);
                Assert.AreEqual(0, c.Options.Count);

                // not enough parts, or nothing
                foreach (var pair in new[] { Tuple.Create("ONLYONE", (string)null), Tuple.Create((string)null, (string)null), Tuple.Create("  ", "  "), Tuple.Create((string)null, "ONE") })
                {
                    c = (CastReporting.Reporting.Builder.BlockProcessing.BlockConfiguration)DocData.InvokeStatic(type, "GetBlockConfiguration", pair.Item1, pair.Item2);
                    Assert.IsNull(c.Type);
                    Assert.IsNull(c.Name);
                }
            }
        }

        [TestMethod]
        public void TestIncrementCellReference()
        {
            Type enumType = ExcelBuilderType.GetNestedType("CellReferencePartEnum");
            Func<string, string, string> inc = (r, part) =>
                (string)DocData.InvokeStatic(ExcelBuilderType, "IncrementCellReference", r, Enum.Parse(enumType, part));
            Assert.AreEqual("B7", inc("A7", "Column"));
            Assert.AreEqual("A8", inc("A7", "Row"));
            Assert.AreEqual("B8", inc("A7", "Both"));
            Assert.AreEqual("A7", inc("A7", "None"));
            Assert.AreEqual("", inc("", "Row"));
            Assert.AreEqual("AA3", inc("Z3", "Column"), "a new letter is added");
            Assert.AreEqual("BA3", inc("AZ3", "Column"), "the carry goes to the previous letter");
            Assert.AreEqual("AAA1", inc("ZZ1", "Column"));
        }

        [TestMethod]
        public void TestGetRowIndex()
        {
            Assert.AreEqual(12U, (uint)DocData.InvokeStatic(ExcelBuilderType, "GetRowIndex", "B12"));
            Assert.AreEqual(3U, (uint)DocData.InvokeStatic(ExcelBuilderType, "GetRowIndex", "AA3"));
            Assert.AreEqual("A", DocData.InvokeStatic(ExcelBuilderType, "GetColumnName", "A12"));
            Assert.AreEqual("ZX", DocData.InvokeStatic(ExcelBuilderType, "GetColumnName", "ZX1"));
        }

        private static Dictionary<string, string> Rows(WorksheetPart wsp)
        {
            return wsp.Worksheet.Descendants<S.Row>().ToDictionary(r => r.RowIndex.Value.ToString(), r => string.Join(",", r.Elements<S.Cell>().Select(c => c.CellReference.Value)));
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestTableRowsShiftTheOverlappedRows()
        {
            using (var tmp = new DocTempDir())
            {
                string template = tmp.PathOf("t.xlsx");
                DocTemplates.CreateXlsx(template, (wb, wsp, sd) =>
                {
                    wsp.Worksheet.Append(new S.MergeCells(new S.MergeCell { Reference = "A3:B3" }, new S.MergeCell { Reference = "A1:B1" }));
                    wsp.Worksheet.Append(new S.Hyperlinks(new S.Hyperlink { Reference = "A3", Location = "x" }));
                }, Cell("A1", "title"), Cell("A2", "RepGen:" + DocData.GenericTableAlias), Cell("F2", "RepGen:" + DocData.GenericTableAlias), Cell("A3", "after"));

                var cells = BuildAndRead(tmp, DocData.WithSnapshot(template), template);

                // two tables on the same row: the second one is written after the rows of the first one
                Assert.AreEqual("title", cells["A1"]);
                Assert.AreEqual("Snapshots", cells["A2"]);
                int height = cells.Keys.Where(k => k.StartsWith("F")).Count();
                Assert.AreEqual("Snapshots", cells["F" + (2 + height)]);
                Assert.AreEqual("after", cells["A" + (3 + 2 * height)]);
                Assert.IsFalse(Directory.GetFiles(Path.GetDirectoryName(template), "*.sheet.tmp").Any(), "temporary files are deleted");

                using (var doc = SpreadsheetDocument.Open(tmp.PathOf("final.xlsx"), false))
                {
                    var worksheet = doc.WorkbookPart.WorksheetParts.Single().Worksheet;
                    var indexes = worksheet.Descendants<S.Row>().Select(r => r.RowIndex.Value).ToArray();
                    CollectionAssert.AreEqual(Enumerable.Range(1, indexes.Length).Select(i => (uint)i).ToArray(), indexes);
                    string after = (3 + 2 * height).ToString();
                    CollectionAssert.AreEqual(new[] { "A" + after + ":B" + after, "A1:B1" }, worksheet.Descendants<S.MergeCell>().Select(m => m.Reference.Value).ToArray());
                    Assert.AreEqual("A" + after, worksheet.Descendants<S.Hyperlink>().Single().Reference.Value);
                }
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestTableExceedingTheRowsOfASheetGoesOnInOtherSheets()
        {
            const string manyRows = "RepGen:TABLE;GENERIC_TABLE;COL1=SNAPSHOTS,ROW1=METRICS,METRICS=60014|60017|60013,SNAPSHOTS=CURRENT";
            var limit = ExcelBuilderType.GetField("_maxRowsPerSheet", BindingFlags.NonPublic | BindingFlags.Static);
            using (var tmp = new DocTempDir())
            {
                string template = tmp.PathOf("t.xlsx");
                DocTemplates.CreateXlsx(template, null, Cell("A1", "title"), Cell("A2", manyRows), Cell("A3", "after"));
                var whole = BuildAndRead(tmp, DocData.WithSnapshot(template), template);
                // header and one row by metric, from the second row
                var table = Enumerable.Range(2, 4).Select(i => whole["A" + i]).ToList();

                File.Delete(tmp.PathOf("final.xlsx"));
                object previousLimit = limit.GetValue(null);
                limit.SetValue(null, 5); // the title and "after" leave room for 2 rows of the table
                try
                {
                    BuildAndRead(tmp, DocData.WithSnapshot(template), template);
                }
                finally
                {
                    limit.SetValue(null, previousLimit);
                }

                using (var doc = SpreadsheetDocument.Open(tmp.PathOf("final.xlsx"), false))
                {
                    var sheets = doc.WorkbookPart.Workbook.Sheets.Elements<S.Sheet>().ToList();
                    Assert.AreEqual(2, sheets.Count);
                    var written = new List<string>();
                    for (int i = 0; i < sheets.Count; i++)
                    {
                        if (i > 0) Assert.AreEqual(sheets[0].Name.Value + " (" + (i + 1) + ")", sheets[i].Name.Value);
                        var rows = ((WorksheetPart)doc.WorkbookPart.GetPartById(sheets[i].Id)).Worksheet.Descendants<S.Row>().ToList();
                        CollectionAssert.AreEqual(Enumerable.Range(1, rows.Count).Select(n => (uint)n).ToArray(), rows.Select(r => r.RowIndex.Value).ToArray());
                        Assert.AreEqual(i == 0 ? 5 : 4, rows.Count, "no row after the limit");
                        var firstCells = rows.Select(r => r.Elements<S.Cell>().FirstOrDefault()?.CellValue?.Text).ToList();
                        if (i == 0)
                        {
                            written.AddRange(firstCells.Skip(1).Take(2));
                            Assert.AreEqual("A5", rows[4].Elements<S.Cell>().Single().CellReference.Value, "the cell below the table has moved down");
                        }
                        else
                        {
                            // each continuation sheet repeats the title and the headers of the table
                            Assert.AreEqual(table[0], firstCells[1]);
                            written.AddRange(firstCells.Skip(2));
                        }
                    }
                    CollectionAssert.AreEqual(table, written);
                }
            }
        }

        [TestMethod]
        public void TestColumnNames()
        {
            foreach (var pair in new[] { Tuple.Create(1, "A"), Tuple.Create(26, "Z"), Tuple.Create(27, "AA"), Tuple.Create(28, "AB"), Tuple.Create(53, "BA"), Tuple.Create(702, "ZZ"), Tuple.Create(16384, "XFD") })
            {
                Assert.AreEqual(pair.Item2, DocData.InvokeStatic(ExcelBuilderType, "GetColumnLetters", pair.Item1));
                Assert.AreEqual(pair.Item1, DocData.InvokeStatic(ExcelBuilderType, "GetColumnNumber", pair.Item2));
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestTableStartingAfterColumnZ()
        {
            using (var tmp = new DocTempDir())
            {
                string template = tmp.PathOf("t.xlsx");
                DocTemplates.CreateXlsx(template, null, Cell("AA2", "RepGen:" + DocData.GenericTableAlias));

                var cells = BuildAndRead(tmp, DocData.WithSnapshot(template), template);

                Assert.AreEqual("Snapshots", cells["AA2"]);
                Assert.AreEqual("Efficiency", cells["AB2"]);
                Assert.AreEqual("Total Quality Index", cells["AC2"]);
                Assert.AreEqual("2.59", cells["AB3"]);
            }
        }

        [TestMethod]
        public void TestRowDeletionUpdatesOfMergedCellsAndHyperlinks()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.xlsx");
                DocTemplates.CreateXlsx(path, (wb, wsp, sd) =>
                {
                    wsp.Worksheet.Append(new S.MergeCells(
                        new S.MergeCell { Reference = "A2:B2" },   // on the deleted row: removed
                        new S.MergeCell { Reference = "A1:A5" },   // spans the deleted row: its end moves up
                        new S.MergeCell { Reference = "A4:B6" },   // after the deleted row: moves up
                        new S.MergeCell { Reference = "A1:B1" })); // before: untouched
                    wsp.Worksheet.Append(new S.Hyperlinks(
                        new S.Hyperlink { Reference = "A4", Location = "b" },   // moves up
                        new S.Hyperlink { Reference = "A2", Location = "a" },   // on the deleted row: removed
                        new S.Hyperlink { Reference = "Q", Location = "d" },    // no row number
                        new S.Hyperlink { Reference = "A1", Location = "c" })); // before
                }, Cell("A1", "one"), Cell("A2", "two"), Cell("A3", "three"));
                using (var doc = SpreadsheetDocument.Open(path, true))
                {
                    var wsp = doc.WorkbookPart.WorksheetParts.Single();
                    DocData.InvokeStatic(ExcelBuilderType, "UpdateMergedCellReferences", wsp, 2U, true, 1U);
                    DocData.InvokeStatic(ExcelBuilderType, "UpdateHyperlinkReferences", wsp, 2U, true, 1U);
                    CollectionAssert.AreEqual(new[] { "A1:A4", "A3:B5", "A1:B1" }, wsp.Worksheet.Descendants<S.MergeCell>().Select(m => m.Reference.Value).ToArray());
                    Assert.AreEqual("A3,Q,A1", string.Join(",", wsp.Worksheet.Descendants<S.Hyperlink>().Select(h => h.Reference.Value).ToArray()));
                }
            }
        }

        [TestMethod]
        public void TestHyperlinkFollowingARemovedHyperlinkIsMovedUp()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.xlsx");
                DocTemplates.CreateXlsx(path, (wb, wsp, sd) =>
                {
                    wsp.Worksheet.Append(new S.Hyperlinks(
                        new S.Hyperlink { Reference = "A2", Location = "a" },   // on the deleted row: removed
                        new S.Hyperlink { Reference = "A4", Location = "b" })); // right after: must move up
                }, Cell("A1", "one"), Cell("A2", "two"), Cell("A3", "three"));
                using (var doc = SpreadsheetDocument.Open(path, true))
                {
                    var wsp = doc.WorkbookPart.WorksheetParts.Single();
                    DocData.InvokeStatic(ExcelBuilderType, "UpdateHyperlinkReferences", wsp, 2U, true, 1U);
                    Assert.AreEqual("A3", string.Join(",", wsp.Worksheet.Descendants<S.Hyperlink>().Select(h => h.Reference.Value).ToArray()));
                }
            }
        }

        [TestMethod]
        public void TestHyperlinksCollectionRemovedWhenEmptyAndNoMergeCells()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.xlsx");
                DocTemplates.CreateXlsx(path, (wb, wsp, sd) =>
                {
                    wsp.Worksheet.Append(new S.Hyperlinks(new S.Hyperlink { Reference = "A2", Location = "a" }));
                }, Cell("A1", "one"), Cell("A2", "two"));
                using (var doc = SpreadsheetDocument.Open(path, true))
                {
                    var wsp = doc.WorkbookPart.WorksheetParts.Single();
                    // no merged cells: nothing happens
                    DocData.InvokeStatic(ExcelBuilderType, "UpdateMergedCellReferences", wsp, 2U, true, 1U);
                    DocData.InvokeStatic(ExcelBuilderType, "UpdateHyperlinkReferences", wsp, 2U, true, 1U);
                    Assert.AreEqual(0, wsp.Worksheet.Descendants<S.Hyperlinks>().Count());
                    // no hyperlink at all: nothing happens
                    DocData.InvokeStatic(ExcelBuilderType, "UpdateHyperlinkReferences", wsp, 2U, true, 1U);
                }
            }
        }
    }
}
