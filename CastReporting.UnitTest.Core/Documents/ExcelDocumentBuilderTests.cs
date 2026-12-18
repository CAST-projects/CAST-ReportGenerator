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
        public void TestInsertRowVariants()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.xlsx");
                DocTemplates.CreateXlsx(path, null, Cell("A1", "one"), Cell("A2", "two"), Cell("A3", "three"));
                using (var doc = SpreadsheetDocument.Open(path, true))
                {
                    var wsp = doc.WorkbookPart.WorksheetParts.Single();
                    // existing row and nothing to insert: the existing row is returned
                    var existing = (S.Row)DocData.InvokeStatic(ExcelBuilderType, "InsertRow", 2U, wsp, null, false);
                    Assert.AreEqual(2U, existing.RowIndex.Value);
                    Assert.AreEqual(3, wsp.Worksheet.Descendants<S.Row>().Count());

                    // a new empty row is created at the end
                    var added = (S.Row)DocData.InvokeStatic(ExcelBuilderType, "InsertRow", 10U, wsp, null, true);
                    Assert.AreEqual(10U, added.RowIndex.Value);
                    Assert.AreEqual(4, wsp.Worksheet.Descendants<S.Row>().Count());

                    // a new empty row is created in the middle (existing index 2 is not free but isNewLastRow is false: it is returned);
                    // index 5 is free and goes before row 10
                    var middle = (S.Row)DocData.InvokeStatic(ExcelBuilderType, "InsertRow", 5U, wsp, null, false);
                    Assert.AreEqual(5U, middle.RowIndex.Value);
                    CollectionAssert.AreEqual(new[] { 1U, 2U, 3U, 5U, 10U }, wsp.Worksheet.Descendants<S.Row>().Select(r => r.RowIndex.Value).ToArray());

                    // a row with cells is renumbered to the requested index
                    var toInsert = new S.Row(new S.Cell { CellReference = "A1" }, new S.Cell { CellReference = "B1" }) { RowIndex = 1U };
                    var inserted = (S.Row)DocData.InvokeStatic(ExcelBuilderType, "InsertRow", 7U, wsp, toInsert, false);
                    Assert.AreEqual(7U, inserted.RowIndex.Value);
                    CollectionAssert.AreEqual(new[] { "A7", "B7" }, inserted.Elements<S.Cell>().Select(c => c.CellReference.Value).ToArray());

                    // inserting on an existing index shifts the following rows and their merged cells and hyperlinks
                    wsp.Worksheet.Append(new S.MergeCells(new S.MergeCell { Reference = "A3:B3" }, new S.MergeCell { Reference = "A1:A2" }, new S.MergeCell { Reference = "A5:C10" }));
                    wsp.Worksheet.Append(new S.Hyperlinks(new S.Hyperlink { Reference = "A3", Location = "x" }, new S.Hyperlink { Reference = "A1", Location = "y" }, new S.Hyperlink { Reference = "Zz", Location = "z" }));
                    var newRow = new S.Row(new S.Cell { CellReference = "A3" }) { RowIndex = 3U };
                    DocData.InvokeStatic(ExcelBuilderType, "InsertRow", 3U, wsp, newRow, false);
                    CollectionAssert.AreEqual(new[] { 1U, 2U, 3U, 4U, 6U, 8U, 11U }, wsp.Worksheet.Descendants<S.Row>().Select(r => r.RowIndex.Value).ToArray());
                    var merges = wsp.Worksheet.Descendants<S.MergeCell>().Select(m => m.Reference.Value).ToArray();
                    CollectionAssert.AreEqual(new[] { "A4:B4", "A1:A2", "A6:C11" }, merges);
                    var links = wsp.Worksheet.Descendants<S.Hyperlink>().Select(h => h.Reference.Value).ToArray();
                    CollectionAssert.AreEqual(new[] { "A4", "A1", "Zz" }, links);
                }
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
                    DocData.InvokeStatic(ExcelBuilderType, "UpdateMergedCellReferences", wsp, 2U, true);
                    DocData.InvokeStatic(ExcelBuilderType, "UpdateHyperlinkReferences", wsp, 2U, true);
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
                    DocData.InvokeStatic(ExcelBuilderType, "UpdateHyperlinkReferences", wsp, 2U, true);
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
                    DocData.InvokeStatic(ExcelBuilderType, "UpdateMergedCellReferences", wsp, 2U, true);
                    DocData.InvokeStatic(ExcelBuilderType, "UpdateHyperlinkReferences", wsp, 2U, true);
                    Assert.AreEqual(0, wsp.Worksheet.Descendants<S.Hyperlinks>().Count());
                    // no hyperlink at all: nothing happens
                    DocData.InvokeStatic(ExcelBuilderType, "UpdateHyperlinkReferences", wsp, 2U, true);
                }
            }
        }
    }
}
