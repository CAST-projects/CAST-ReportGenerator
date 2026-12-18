using CastReporting.Domain;
using CastReporting.Reporting.Builder.BlockProcessing;
using CastReporting.Reporting.ReportingModel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Xml.Linq;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace CastReporting.UnitTest.Documents
{
    [TestClass]
    public class TableBlockTests
    {
        /// <summary>
        /// Table block giving access to the protected helpers
        /// </summary>
        private class DocTestTable : TableBlock
        {
            public override TableDefinition Content(ReportData client, Dictionary<string, string> options)
            {
                return new TableDefinition { NbColumns = 1, NbRows = 1, Data = new[] { "x" } };
            }

            public static string Pct(double? v, bool sign) { return FormatPercent(v, sign); }
            public static string Pct(double? v) { return FormatPercent(v); }
            public static string Evo(long v) { return FormatEvolution(v); }
            public static string Evo(decimal v) { return FormatEvolution(v); }
            public static string Evo(double? v) { return FormatEvolution(v); }
        }

        [TestInitialize]
        public void Initialize()
        {
            CastReporting.UnitTest.Reporting.TestUtility.SetCulture("en-US");
        }

        private static readonly string[] Data6 = { "A", "B", "C", "1", "2", "3" };

        private static TableDefinition Def(int cols, int rows, params string[] data)
        {
            return new TableDefinition { NbColumns = cols, NbRows = rows, Data = data, HasColumnHeaders = true };
        }

        private static BlockItem ItemOf(OpenXmlElement block, OpenXmlPartContainer container)
        {
            return new BlockItem { OxpBlock = block, XBlock = XElement.Parse(block.OuterXml), Container = container };
        }

        [TestMethod]
        public void TestBlockTypeAndTypedAccess()
        {
            Assert.AreEqual("TABLE", TableBlock.BlockTypeName);
            Assert.IsTrue(TableBlock.IsMatching("TABLE"));
            Assert.IsFalse(TableBlock.IsMatching("GRAPH"));
            var block = new DocTestTable();
            Assert.AreEqual("x", block.GetContent(null, null).Data.Single());
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestGetContentByBlockName()
        {
            var data = DocData.WithSnapshot("x.docx");
            var options = new Dictionary<string, string>
            {
                { "COL1", "METRICS" }, { "ROW1", "SNAPSHOTS" }, { "METRICS", "60014" }, { "SNAPSHOTS", "CURRENT" }
            };
            var table = TableBlock.GetContent("GENERIC_TABLE", data, options);
            Assert.IsNotNull(table);
            Assert.AreEqual(2, table.NbColumns);
            Assert.IsNull(TableBlock.GetContent("NO_SUCH_TABLE", data, options));
        }

        [TestMethod]
        public void TestFormatHelpersOfTheBlock()
        {
            Assert.AreEqual("+3.65%", DocTestTable.Pct(0.0365, true));
            Assert.AreEqual("3.65%", DocTestTable.Pct(0.0365, false));
            Assert.AreEqual("+50%", DocTestTable.Pct(0.5));
            Assert.AreEqual("", DocTestTable.Pct(null));
            Assert.AreEqual(((long)12).FormatEvolution(), DocTestTable.Evo(12L));
            Assert.AreEqual(1.5m.FormatEvolution(), DocTestTable.Evo(1.5m));
            Assert.AreEqual(((double?)2.5).FormatEvolution(), DocTestTable.Evo((double?)2.5));
        }

        [TestMethod]
        public void TestBuildContentOfUnknownBlockDoesNothing()
        {
            TableBlock.BuildContent(DocData.WithApplication("x.docx", "n"), null, null, "NO_SUCH_TABLE", new Dictionary<string, string>());
        }

        [TestMethod]
        public void TestExcelAndUnknownFormatsAreNotSupported()
        {
            var item = new BlockItem { OxpBlock = new W.Table() };
            Assert.ThrowsException<NotImplementedException>(() =>
                TableBlock.ApplyContent(DocData.WithApplication("x.xlsx", "n"), null, item, Def(1, 1, "a"), null));
            // the update methods themselves are not available for excel
            var client = DocData.WithApplication("x.xlsx", "n");
            Assert.ThrowsException<NotImplementedException>(() =>
                DocData.InvokeStatic(typeof(TableBlock), "UpdateBlock", client, null, item.OxpBlock, Def(1, 1, "a"), null));
            Assert.ThrowsException<NotImplementedException>(() =>
                DocData.InvokeStatic(typeof(TableBlock), "UpdateExcelBlock", client, null, item.OxpBlock, Def(1, 1, "a"), null));
        }

        #region Word

        private static string NewDocx(DocTempDir tmp, int cols, int rows, bool headerBold, bool inContentControl)
        {
            string path = tmp.PathOf("t.docx");
            DocTemplates.CreateDocx(path, (m, b) =>
            {
                var table = DocTemplates.WordTable(cols, rows, null, headerBold);
                if (inContentControl) b.Append(DocTemplates.BlockSdt("TABLE;X", null, table));
                else b.Append(table);
                b.Append(new W.Paragraph(new W.Run(new W.Text("end"))));
            });
            return path;
        }

        private static void ApplyOnWord(string path, TableDefinition content, Func<WordprocessingDocument, OpenXmlElement> blockOf)
        {
            using (var doc = WordprocessingDocument.Open(path, true))
            {
                var block = blockOf(doc);
                TableBlock.ApplyContent(DocData.WithApplication(path, "n"), doc, ItemOf(block, doc), content, new Dictionary<string, string>());
            }
        }

        private static OpenXmlElement FirstTable(WordprocessingDocument doc)
        {
            return doc.MainDocumentPart.Document.Descendants<W.Table>().First();
        }

        private static W.Table ReadTable(string path, Action<W.Table> check)
        {
            using (var doc = WordprocessingDocument.Open(path, false))
            {
                var table = doc.MainDocumentPart.Document.Descendants<W.Table>().Single();
                check(table);
                return table;
            }
        }

        [TestMethod]
        public void TestWordTableWithCellAttributes()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewDocx(tmp, 3, 2, true, false);
                var content = Def(3, 2, Data6);
                content.CellsAttributes = new List<CellAttributes>
                {
                    new CellAttributes(0, "FFFF00", Color.FromArgb(255, 0, 0), "bold"),            // header cell, template run is bold
                    new CellAttributes(1, "00FFFF", Color.FromArgb(0, 0, 255), "italic"),
                    new CellAttributes(3, "FF0000", Color.FromArgb(0, 0, 255), "bold+italic"),
                    new CellAttributes(4, "00FF00", Color.FromArgb(1, 2, 3), "underline"),          // unknown effect: only the color
                    new CellAttributes(5, "0000FF", Color.FromArgb(1, 2, 3), string.Empty)          // no effect: nothing on the run
                };
                ApplyOnWord(path, content, FirstTable);
                ReadTable(path, table =>
                {
                    var cells = table.Descendants<W.TableCell>().ToList();
                    CollectionAssert.AreEqual(Data6, cells.Select(c => c.InnerText).ToArray());
                    Assert.AreEqual("FFFF00", cells[0].Descendants<W.Shading>().Single().Fill.Value);
                    Assert.AreEqual("FF0000", cells[0].Descendants<W.Color>().Single().Val.Value);
                    Assert.IsNotNull(cells[0].Descendants<W.Bold>().FirstOrDefault());
                    Assert.IsNotNull(cells[1].Descendants<W.Italic>().FirstOrDefault());
                    Assert.IsNull(cells[1].Descendants<W.Bold>().FirstOrDefault() == null ? null : cells[1].Descendants<W.Bold>().FirstOrDefault().Val, "the bold of the header template is kept");
                    Assert.AreEqual("FF0000", cells[3].Descendants<W.Shading>().Single().Fill.Value);
                    Assert.IsNotNull(cells[3].Descendants<W.Bold>().FirstOrDefault());
                    Assert.IsNotNull(cells[3].Descendants<W.Italic>().FirstOrDefault());
                    Assert.AreEqual("010203", cells[4].Descendants<W.Color>().Single().Val.Value);
                    Assert.IsNull(cells[4].Descendants<W.Bold>().FirstOrDefault());
                    Assert.AreEqual(0, cells[5].Descendants<W.Color>().Count());
                    Assert.AreEqual(0, cells[2].Descendants<W.Shading>().Count(), "a cell without attribute is not changed");
                });
            }
        }

        [TestMethod]
        public void TestWordTableWithoutColumnHeaders()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewDocx(tmp, 3, 2, true, true);
                var content = Def(3, 2, Data6);
                content.HasColumnHeaders = false;
                content.CellsAttributes = new List<CellAttributes> { new CellAttributes(99, "FFFF00", Color.Red, "bold") };
                ApplyOnWord(path, content, doc => doc.MainDocumentPart.Document.Descendants<W.SdtBlock>().First());
                ReadTable(path, table =>
                {
                    var cells = table.Descendants<W.TableCell>().ToList();
                    CollectionAssert.AreEqual(Data6, cells.Select(c => c.InnerText).ToArray());
                    Assert.AreEqual(0, cells.Take(3).SelectMany(c => c.Descendants<W.Bold>()).Count(), "the first row uses the content row template");
                    Assert.AreEqual(0, table.Descendants<W.Shading>().Count(), "no cell matches the attribute");
                });
            }
        }

        [TestMethod]
        public void TestWordTableWithEmptyAndIncompleteData()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewDocx(tmp, 3, 2, false, false);
                // a null item has no cell; the last incomplete row is not written; spaces around a text are preserved
                ApplyOnWord(path, Def(3, 3, "A", null, "C", " 1 ", "2", "3", "x", "y"), FirstTable);
                ReadTable(path, table =>
                {
                    var rows = table.Elements<W.TableRow>().ToList();
                    Assert.AreEqual(2, rows.Count);
                    Assert.AreEqual(2, rows[0].Elements<W.TableCell>().Count());
                    Assert.AreEqual("AC", rows[0].InnerText);
                    var spaced = rows[1].Descendants<W.Text>().First();
                    Assert.AreEqual(" 1 ", spaced.Text);
                    Assert.AreEqual(SpaceProcessingModeValues.Preserve, spaced.Space.Value);
                });
            }
        }

        [TestMethod]
        public void TestWordTableWithoutDataKeepsOnlyHeaderRow()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewDocx(tmp, 3, 2, false, false);
                ApplyOnWord(path, Def(3, 0), FirstTable);
                ReadTable(path, table => Assert.AreEqual(0, table.Elements<W.TableRow>().Count()));
            }
        }

        [TestMethod]
        public void TestWordTemplateWithoutParagraphInCells()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    // cells with no paragraph: they cannot receive text and are written empty
                    var table = new W.Table(new W.TableProperties(), new W.TableGrid(new W.GridColumn(), new W.GridColumn()));
                    for (int r = 0; r < 2; r++)
                        table.Append(new W.TableRow(new W.TableCell(), new W.TableCell()));
                    b.Append(table);
                });
                ApplyOnWord(path, Def(2, 2, "a", "b", "c", "d"), FirstTable);
                ReadTable(path, table =>
                {
                    Assert.AreEqual(2, table.Elements<W.TableRow>().Count());
                    Assert.AreEqual("", table.InnerText);
                });
            }
        }

        [TestMethod]
        public void TestWordTemplateWithCellsWithoutRun()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    var table = new W.Table(new W.TableProperties(), new W.TableGrid(new W.GridColumn(), new W.GridColumn()));
                    for (int r = 0; r < 2; r++)
                        table.Append(new W.TableRow(new W.TableCell(new W.Paragraph()), new W.TableCell(new W.Paragraph())));
                    b.Append(table);
                });
                var content = Def(2, 2, "a", "b", "c", "d");
                content.CellsAttributes = new List<CellAttributes> { new CellAttributes(0, "FFFFFF", Color.Red, "bold") };
                ApplyOnWord(path, content, FirstTable);
                ReadTable(path, table =>
                {
                    CollectionAssert.AreEqual(new[] { "a", "b", "c", "d" }, table.Descendants<W.TableCell>().Select(c => c.InnerText).ToArray());
                    Assert.IsNotNull(table.Descendants<W.Bold>().FirstOrDefault());
                });
            }
        }

        [TestMethod]
        public void TestPowerpointCellsWithSeveralRunsKeepOnlyOne()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.pptx");
                DocTemplates.CreatePptx(path, (sp, tree) => { tree.Append(DocTemplates.PptTable(2, "TABLE;X", 3, 2, false, true, false, true)); });
                ApplyOnPpt(path, Def(3, 2, Data6), false);
                A.Table table;
                var cells = PptCells(path, out table);
                CollectionAssert.AreEqual(Data6, cells.Select(c => c.InnerText).ToArray());
            }
        }

        [TestMethod]
        public void TestWordBlockWhichIsNotATableIsReported()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewDocx(tmp, 3, 2, false, false);
                using (var doc = WordprocessingDocument.Open(path, true))
                {
                    var paragraph = doc.MainDocumentPart.Document.Descendants<W.Paragraph>().Last();
                    TableBlock.ApplyContent(DocData.WithApplication(path, "n"), doc, ItemOf(paragraph, doc), Def(3, 2, Data6), null);
                    // null content as well
                    TableBlock.ApplyContent(DocData.WithApplication(path, "n"), doc, ItemOf(FirstTable(doc), doc), null, null);
                }
                ReadTable(path, table => Assert.AreEqual("H0H1H2C0C1C2", table.InnerText));
            }
        }

        #endregion Word

        #region PowerPoint

        private static string NewPptx(DocTempDir tmp, int cols, int rows, bool withRowIds, bool withCellProps, bool odd)
        {
            string path = tmp.PathOf("t.pptx");
            DocTemplates.CreatePptx(path, (sp, tree) =>
            {
                tree.Append(DocTemplates.PptTable(2, "TABLE;X", cols, rows, withRowIds, withCellProps, odd));
                tree.Append(DocTemplates.PptTextShape(3, "TEXT;X", "shape"));
            });
            return path;
        }

        private static void ApplyOnPpt(string path, TableDefinition content, bool onShape)
        {
            using (var doc = PresentationDocument.Open(path, true))
            {
                var slide = doc.PresentationPart.SlideParts.Single();
                OpenXmlElement block = onShape ? (OpenXmlElement)slide.Slide.Descendants<P.Shape>().First() : slide.Slide.Descendants<P.GraphicFrame>().First();
                TableBlock.ApplyContent(DocData.WithApplication(path, "n"), slide, ItemOf(block, slide), content, new Dictionary<string, string>());
            }
        }

        private static List<A.TableCell> PptCells(string path, out A.Table table)
        {
            using (var doc = PresentationDocument.Open(path, false))
            {
                table = doc.PresentationPart.SlideParts.Single().Slide.Descendants<A.Table>().Single();
                return table.Descendants<A.TableCell>().Select(c => (A.TableCell)c.CloneNode(true)).ToList();
            }
        }

        [TestMethod]
        public void TestPowerpointTableWithCellAttributes()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewPptx(tmp, 3, 2, false, true, false);
                var content = Def(3, 2, Data6);
                content.CellsAttributes = new List<CellAttributes>
                {
                    new CellAttributes(0, "Gray", Color.Red),
                    new CellAttributes(3, "Lavender", Color.Red),
                    new CellAttributes(4, null, Color.Red),         // no background: unchanged
                    new CellAttributes(5, "Unknown", Color.Red),    // unknown names are white
                };
                ApplyOnPpt(path, content, false);
                A.Table table;
                var cells = PptCells(path, out table);
                CollectionAssert.AreEqual(Data6, cells.Select(c => c.InnerText).ToArray());
                Assert.AreEqual(Color.Gray.R.ToString("X2") + Color.Gray.G.ToString("X2") + Color.Gray.B.ToString("X2"),
                                cells[0].Descendants<A.RgbColorModelHex>().Single().Val.Value);
                Assert.AreEqual("E6E6FA", cells[3].Descendants<A.RgbColorModelHex>().Single().Val.Value);
                Assert.AreEqual("00FF00", cells[4].Descendants<A.RgbColorModelHex>().Single().Val.Value, "no background: the template fill is kept");
                Assert.AreEqual("FFFFFF", cells[5].Descendants<A.RgbColorModelHex>().Single().Val.Value);
                Assert.AreEqual(1, cells[0].Descendants<A.SolidFill>().Count(), "the previous fill is replaced");
            }
        }

        [TestMethod]
        public void TestPowerpointTableCellsWithoutPropertiesGetThem()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewPptx(tmp, 3, 2, false, false, false);
                var content = Def(3, 2, Data6);
                content.CellsAttributes = new List<CellAttributes> { new CellAttributes(1, "Beige", Color.Red) };
                ApplyOnPpt(path, content, false);
                A.Table table;
                var cells = PptCells(path, out table);
                Assert.AreEqual("F5F5DC", cells[1].Descendants<A.RgbColorModelHex>().Single().Val.Value);
                Assert.AreEqual(0, cells[0].Descendants<A.TableCellProperties>().Count());
            }
        }

        [TestMethod]
        public void TestPowerpointTableWithUnusualCells()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewPptx(tmp, 3, 2, false, true, true);
                var content = Def(3, 2, Data6);
                content.CellsAttributes = new List<CellAttributes> { new CellAttributes(0, "White", Color.Red), null };
                ApplyOnPpt(path, content, false);
                A.Table table;
                var cells = PptCells(path, out table);
                Assert.AreEqual(6, cells.Count);
                Assert.AreEqual(2, table.Elements<A.TableRow>().Count());
            }
        }

        [TestMethod]
        public void TestPowerpointTableWithRowIdentifiers()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewPptx(tmp, 3, 3, true, true, false);
                ApplyOnPpt(path, Def(3, 3, "A", "B", "C", "1", "2", "3", "4", "5", "6"), false);
                A.Table table;
                PptCells(path, out table);
                Assert.AreEqual(3, table.Elements<A.TableRow>().Count());
                var ids = table.Descendants<OpenXmlUnknownElement>().Select(u => u.GetAttributes().First().Value).ToList();
                Assert.AreEqual(3, ids.Count);
                Assert.AreEqual(3, ids.Distinct().Count(), "each row receives its own identifier");
            }
        }

        [TestMethod]
        public void TestPowerpointBlockWhichIsNotATableIsReported()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewPptx(tmp, 3, 2, false, true, false);
                ApplyOnPpt(path, Def(3, 2, Data6), true);
                ApplyOnPpt(path, null, false);
                A.Table table;
                var cells = PptCells(path, out table);
                CollectionAssert.AreEqual(new[] { "H0", "H1", "H2", "C0", "C1", "C2" }, cells.Select(c => c.InnerText).ToArray());
            }
        }

        [TestMethod]
        public void TestPowerpointTableWithMoreColumnsThanTemplateAndOneColumnWidthZero()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.pptx");
                DocTemplates.CreatePptx(path, (sp, tree) =>
                {
                    var frame = DocTemplates.PptTable(2, "TABLE;X", 2, 2, false);
                    frame.Descendants<A.GridColumn>().First().Width = 0L;
                    tree.Append(frame);
                });
                ApplyOnPpt(path, Def(3, 2, Data6), false);
                A.Table table;
                var cells = PptCells(path, out table);
                CollectionAssert.AreEqual(Data6, cells.Select(c => c.InnerText).ToArray());
                Assert.AreEqual(3, table.TableGrid.Elements<A.GridColumn>().Count());
            }
        }

        #endregion PowerPoint
    }
}
