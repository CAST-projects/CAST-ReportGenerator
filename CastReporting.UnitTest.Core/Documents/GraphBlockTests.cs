using CastReporting.Reporting.Builder.BlockProcessing;
using CastReporting.Reporting.ReportingModel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml.Linq;
using S = DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace CastReporting.UnitTest.Documents
{
    [TestClass]
    public class GraphBlockTests
    {
        private static readonly XNamespace C = DocTemplates.NsC;
        private static readonly XNamespace Xa = DocTemplates.NsA;

        [TestInitialize]
        public void Initialize()
        {
            CastReporting.UnitTest.Reporting.TestUtility.SetCulture("invariant");
        }

        #region helpers

        private class ChartContent
        {
            public XDocument Chart;
            public Dictionary<string, string> Cells;
            public string TableReference;
            public string[] TableColumns;
            public string TableColumnCount;
        }

        private static ChartContent ReadChart(ChartPart cp)
        {
            var res = new ChartContent();
            using (var s = cp.GetStream()) res.Chart = XDocument.Load(s);
            if (cp.EmbeddedPackagePart != null)
            {
                var ms = new MemoryStream();
                using (var s = cp.EmbeddedPackagePart.GetStream()) s.CopyTo(ms);
                ms.Position = 0;
                res.Cells = DocTemplates.ReadCells(ms);
                ms.Position = 0;
                using (var doc = SpreadsheetDocument.Open(ms, false))
                {
                    var table = doc.WorkbookPart.WorksheetParts.Single().TableDefinitionParts.SingleOrDefault()?.Table;
                    if (table != null)
                    {
                        res.TableReference = table.Reference.Value;
                        res.TableColumns = table.TableColumns.Elements<S.TableColumn>().Select(c => c.Name.Value).ToArray();
                        res.TableColumnCount = table.TableColumns.Count?.Value.ToString();
                    }
                }
            }
            return res;
        }

        private static ChartContent ReadWord(string path)
        {
            using (var doc = WordprocessingDocument.Open(path, false))
            {
                return ReadChart(doc.MainDocumentPart.ChartParts.Single());
            }
        }

        private static ChartContent ReadPpt(string path)
        {
            using (var doc = PresentationDocument.Open(path, false))
            {
                return ReadChart(doc.PresentationPart.SlideParts.Single().ChartParts.Single());
            }
        }

        private static string NewWordChartDoc(DocTempDir tmp, DocTemplates.ChartSpec spec, bool inContentControl)
        {
            string path = tmp.PathOf("t.docx");
            DocTemplates.CreateDocx(path, (m, b) =>
            {
                string rid = DocTemplates.AddChart(m, spec);
                if (inContentControl)
                    b.Append(DocTemplates.BlockSdt(DocData.GenericGraphAlias, null, new W.Paragraph(new W.Run(DocTemplates.WordChartDrawing(rid, null)))));
                else
                    b.Append(new W.Paragraph(new W.Run(DocTemplates.WordChartDrawing(rid, DocData.GenericGraphAlias))));
            });
            return path;
        }

        private static TableDefinition Def(int cols, int rows, params string[] data)
        {
            return new TableDefinition { NbColumns = cols, NbRows = rows, Data = data, HasColumnHeaders = true };
        }

        private static readonly string[] FullData =
        {
            "Categories", "Series A", "Series B",
            "Q1", "10", "20",
            "Q2", "11", "21",
            "Q3", "12", "22"
        };

        /// <summary>
        /// Applies the content on the first block (content control or drawing) of the word document, through the non public ApplyContent
        /// </summary>
        private static void ApplyOnWord(string path, TableDefinition content, bool inContentControl)
        {
            using (var doc = WordprocessingDocument.Open(path, true))
            {
                OpenXmlElement block = inContentControl
                    ? (OpenXmlElement)doc.MainDocumentPart.Document.Descendants<W.SdtBlock>().First()
                    : doc.MainDocumentPart.Document.Descendants<DocumentFormat.OpenXml.Drawing.Wordprocessing.DocProperties>().First().Parent.Parent;
                var item = new BlockItem { OxpBlock = block, XBlock = XElement.Parse(block.OuterXml), Container = doc };
                DocData.InvokeStatic(typeof(GraphBlock), "ApplyContent", DocData.WithApplication(path, "MyApp"), doc, item, content, new Dictionary<string, string>());
            }
        }

        private static string[] Values(XDocument chart, int ser, string part)
        {
            return chart.Descendants(C + "ser").ElementAt(ser).Element(C + part).Descendants(C + "v").Select(v => v.Value).ToArray();
        }

        private static string Formula(XDocument chart, int ser, string part)
        {
            return chart.Descendants(C + "ser").ElementAt(ser).Element(C + part).Descendants(C + "f").Single().Value;
        }

        private static XElement Scaling(ChartContent res)
        {
            return res.Chart.Descendants(C + "valAx").Single().Element(C + "scaling");
        }

        private static readonly string EndToEndAlias = "GRAPH;GENERIC_GRAPH;COL1=METRICS,ROW1=SNAPSHOTS,METRICS=60014|60017,SNAPSHOTS=CURRENT";

        #endregion helpers

        [TestMethod]
        public void TestBlockTypeMatching()
        {
            Assert.IsTrue(GraphBlock.IsMatching("GRAPH"));
            Assert.IsFalse(GraphBlock.IsMatching("TABLE"));
            Assert.IsFalse(GraphBlock.IsMatching(null));
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestWordChartEndToEnd()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    string rid = DocTemplates.AddChart(m, new DocTemplates.ChartSpec());
                    b.Append(DocTemplates.BlockSdt(EndToEndAlias, null, new W.Paragraph(new W.Run(DocTemplates.WordChartDrawing(rid, null)))));
                });
                var before = Thread.CurrentThread.CurrentCulture;
                DocData.Build(DocData.WithSnapshot(path));
                Assert.AreEqual(before, Thread.CurrentThread.CurrentCulture, "the culture is restored");

                var res = ReadWord(path);
                Assert.AreEqual("Snapshots", res.Cells["A1"]);
                Assert.AreEqual("Efficiency", res.Cells["B1"]);
                Assert.AreEqual("Total Quality Index", res.Cells["C1"]);
                Assert.AreEqual("PreVersion 1.5.0 sprint 2 shot 2 - V-1.5.0_Sprint 2_2", res.Cells["A2"]);
                Assert.AreEqual("2.59", res.Cells["B2"]);
                Assert.AreEqual("2.78", res.Cells["C2"]);
                CollectionAssert.AreEqual(new[] { "Efficiency" }, Values(res.Chart, 0, "tx"));
                CollectionAssert.AreEqual(new[] { "PreVersion 1.5.0 sprint 2 shot 2 - V-1.5.0_Sprint 2_2" }, Values(res.Chart, 0, "cat"));
                CollectionAssert.AreEqual(new[] { "2.59" }, Values(res.Chart, 0, "val"));
                CollectionAssert.AreEqual(new[] { "2.78" }, Values(res.Chart, 1, "val"));
                Assert.AreEqual("Sheet1!$B$2:$B$2", Formula(res.Chart, 0, "val"));
                Assert.AreEqual("A1:C2", res.TableReference);
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestWordChartEndToEndNotInContentControl()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    string rid = DocTemplates.AddChart(m, new DocTemplates.ChartSpec());
                    b.Append(new W.Paragraph(new W.Run(DocTemplates.WordChartDrawing(rid, EndToEndAlias))));
                });
                DocData.Build(DocData.WithSnapshot(path));
                var res = ReadWord(path);
                Assert.AreEqual("2.59", res.Cells["B2"]);
                CollectionAssert.AreEqual(new[] { "2.59" }, Values(res.Chart, 0, "val"));
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestPowerpointChartEndToEnd()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.pptx");
                DocTemplates.CreatePptx(path, (sp, tree) =>
                {
                    string rid = DocTemplates.AddChart(sp, new DocTemplates.ChartSpec());
                    tree.Append(DocTemplates.PptChartFrame(2, EndToEndAlias, rid));
                });
                DocData.Build(DocData.WithSnapshot(path));
                var res = ReadPpt(path);
                Assert.AreEqual("Efficiency", res.Cells["B1"]);
                Assert.AreEqual("2.59", res.Cells["B2"]);
                CollectionAssert.AreEqual(new[] { "2.78" }, Values(res.Chart, 1, "val"));
            }
        }

        [TestMethod]
        public void TestUnknownGraphBlockIsIgnored()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    string rid = DocTemplates.AddChart(m, new DocTemplates.ChartSpec());
                    b.Append(DocTemplates.BlockSdt("GRAPH;NO_SUCH_GRAPH", null, new W.Paragraph(new W.Run(DocTemplates.WordChartDrawing(rid, null)))));
                });
                var before = Thread.CurrentThread.CurrentCulture;
                try
                {
                    DocData.Build(DocData.WithSnapshot(path));
                }
                finally
                {
                    Thread.CurrentThread.CurrentCulture = before;
                }
                var res = ReadWord(path);
                Assert.AreEqual("Series 1", res.Cells["B1"], "the embedded workbook is untouched");
            }
        }

        [TestMethod]
        public void TestChartDataAndCachesAreUpdated()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec(), true);
                ApplyOnWord(path, Def(3, 4, FullData), true);
                var res = ReadWord(path);

                Assert.AreEqual("Categories", res.Cells["A1"]);
                Assert.AreEqual("Series A", res.Cells["B1"]);
                Assert.AreEqual("Series B", res.Cells["C1"]);
                Assert.AreEqual("Q1", res.Cells["A2"]);
                Assert.AreEqual("10", res.Cells["B2"]);
                Assert.AreEqual("22", res.Cells["C4"]);
                Assert.AreEqual("A1:C4", res.TableReference);
                CollectionAssert.AreEqual(new[] { "Categories", "Series A", "Series B" }, res.TableColumns);

                CollectionAssert.AreEqual(new[] { "Series A" }, Values(res.Chart, 0, "tx"));
                CollectionAssert.AreEqual(new[] { "Q1", "Q2", "Q3" }, Values(res.Chart, 0, "cat"));
                CollectionAssert.AreEqual(new[] { "10", "11", "12" }, Values(res.Chart, 0, "val"));
                CollectionAssert.AreEqual(new[] { "Series B" }, Values(res.Chart, 1, "tx"));
                CollectionAssert.AreEqual(new[] { "20", "21", "22" }, Values(res.Chart, 1, "val"));
                Assert.AreEqual("3", res.Chart.Descendants(C + "numCache").First().Element(C + "ptCount").Attribute("val").Value);
                Assert.IsNotNull(res.Chart.Descendants(C + "title").FirstOrDefault(), "an existing title is kept");
                Assert.IsNull(res.Chart.Descendants(C + "autoTitleDeleted").FirstOrDefault());
            }
        }

        [TestMethod]
        public void TestChartNotInContentControlAndFewerRows()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec(), false);
                // 2 rows: header + one data row; formulas are reduced and the surplus cached points removed
                ApplyOnWord(path, Def(3, 2, "Categories", "Series A", "Series B", "Q1", "10", "20"), false);
                var res = ReadWord(path);
                Assert.AreEqual("Sheet1!$A$2:$A$2", Formula(res.Chart, 0, "cat"));
                Assert.AreEqual("Sheet1!$B$2:$B$2", Formula(res.Chart, 0, "val"));
                CollectionAssert.AreEqual(new[] { "Q1" }, Values(res.Chart, 0, "cat"));
                CollectionAssert.AreEqual(new[] { "10" }, Values(res.Chart, 0, "val"));
                CollectionAssert.AreEqual(new[] { "20" }, Values(res.Chart, 1, "val"));
                Assert.AreEqual("1", res.Chart.Descendants(C + "numCache").First().Element(C + "ptCount").Attribute("val").Value);
                Assert.AreEqual("A1:C2", res.TableReference);
            }
        }

        [TestMethod]
        public void TestChartWithMoreRowsGetsNewRowsAndExtendedRanges()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec(), true);
                var data = FullData.Concat(new[] { "Q4", "13", "23", "Q5", "14", "24" }).ToArray();
                ApplyOnWord(path, Def(3, 6, data), true);
                var res = ReadWord(path);

                Assert.AreEqual("Q4", res.Cells["A5"]);
                Assert.AreEqual("13", res.Cells["B5"]);
                Assert.AreEqual("24", res.Cells["C6"]);
                Assert.AreEqual("Q5", res.Cells["A6"]);
                Assert.AreEqual("Sheet1!$A$2:$A$6", Formula(res.Chart, 0, "cat"));
                Assert.AreEqual("Sheet1!$B$2:$B$6", Formula(res.Chart, 0, "val"));
                CollectionAssert.AreEqual(new[] { "Q1", "Q2", "Q3", "Q4", "Q5" }, Values(res.Chart, 0, "cat"));
                CollectionAssert.AreEqual(new[] { "10", "11", "12", "13", "14" }, Values(res.Chart, 0, "val"));
                CollectionAssert.AreEqual(new[] { "20", "21", "22", "23", "24" }, Values(res.Chart, 1, "val"));
                Assert.AreEqual("A1:C6", res.TableReference);
            }
        }

        [TestMethod]
        public void TestChartWithFewerColumnsLosesSeries()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec(), true);
                ApplyOnWord(path, Def(2, 4, "Categories", "Series A", "Q1", "10", "Q2", "11", "Q3", "12"), true);
                var res = ReadWord(path);
                Assert.AreEqual(1, res.Chart.Descendants(C + "ser").Count(), "the series outside of the content is removed");
                CollectionAssert.AreEqual(new[] { "10", "11", "12" }, Values(res.Chart, 0, "val"));
                Assert.IsFalse(res.Cells.ContainsKey("C2"), "cells outside of the content are removed");
                Assert.AreEqual("A1:B4", res.TableReference);
                CollectionAssert.AreEqual(new[] { "Categories", "Series A" }, res.TableColumns);
                Assert.AreEqual("2", res.TableColumnCount);
            }
        }

        [TestMethod]
        public void TestChartSeriesOutOfContentRangeIsRemoved()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { OutOfRangeFormula = true }, true);
                ApplyOnWord(path, Def(3, 4, FullData), true);
                var res = ReadWord(path);
                Assert.AreEqual(1, res.Chart.Descendants(C + "ser").Count());
            }
        }

        [TestMethod]
        public void TestDataLabelsAreCompletedAndRenamed()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { DataLabels = true }, true);
                var content = Def(3, 4, FullData);
                content.GraphDataLabelText = true;
                content.DataLabel = new[] { "L0", "L1", "L2" };
                ApplyOnWord(path, content, true);
                var res = ReadWord(path);
                foreach (var ser in res.Chart.Descendants(C + "ser"))
                {
                    var labels = ser.Descendants(C + "dLbl").ToList();
                    Assert.AreEqual(3, labels.Count);
                    CollectionAssert.AreEqual(new[] { "L0", "L1", "L2" }, labels.Select(l => l.Descendants(Xa + "t").Single().Value).ToArray());
                    CollectionAssert.AreEqual(new[] { "0", "1", "2" }, labels.Select(l => l.Element(C + "idx").Attribute("val").Value).ToArray());
                }
            }
        }

        [TestMethod]
        public void TestSurplusDataLabelsAreRemoved()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { DataLabels = true }, true);
                var content = Def(3, 4, FullData);
                content.GraphDataLabelText = true;
                content.DataLabel = new[] { "only" };
                ApplyOnWord(path, content, true);
                var res = ReadWord(path);
                foreach (var ser in res.Chart.Descendants(C + "ser"))
                {
                    var labels = ser.Descendants(C + "dLbl").ToList();
                    Assert.AreEqual(1, labels.Count);
                    Assert.AreEqual("only", labels[0].Descendants(Xa + "t").Single().Value);
                }
            }
        }

        [TestMethod]
        public void TestDataLabelTextWithoutLabelsInTemplate()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec(), true);
                var content = Def(3, 4, FullData);
                content.GraphDataLabelText = true;
                content.DataLabel = new[] { "L0" };
                ApplyOnWord(path, content, true);
                Assert.AreEqual(0, ReadWord(path).Chart.Descendants(C + "dLbl").Count());
            }
        }

        [TestMethod]
        public void TestKeepMarkerAndEmptyTextsAreHandled()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec(), true);
                // <KEEP> leaves the template value; an empty text on a shared string is accepted
                ApplyOnWord(path, Def(3, 2, "<KEEP>", "Series A", "", "Q1", "<KEEP>", "20"), true);
                var res = ReadWord(path);
                Assert.AreEqual("Categories", res.Cells["A1"], "KEEP keeps the template text");
                Assert.AreEqual("Series A", res.Cells["B1"]);
                Assert.AreEqual("", res.Cells["C1"]);
                Assert.AreEqual("Q1", res.Cells["A2"]);
                Assert.AreEqual("1", res.Cells["B2"], "KEEP keeps the template value");
                Assert.AreEqual("20", res.Cells["C2"]);
                CollectionAssert.AreEqual(new[] { "Categories", "Series A", "Series 2" }, res.TableColumns, "KEEP and empty names keep the template names of columns");
            }
        }

        [TestMethod]
        public void TestChartWithoutTitleGetsAutoTitleDeleted()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { WithTitle = false }, true);
                ApplyOnWord(path, Def(3, 4, FullData), true);
                var res = ReadWord(path);
                Assert.AreEqual("1", res.Chart.Descendants(C + "autoTitleDeleted").Single().Attribute("val").Value);
            }
        }

        [TestMethod]
        public void TestChartWithExistingAutoTitleDeletedIsForcedToDeleted()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { WithTitle = false, AutoTitleDeleted = true }, true);
                ApplyOnWord(path, Def(3, 4, FullData), true);
                var res = ReadWord(path);
                Assert.AreEqual("1", res.Chart.Descendants(C + "autoTitleDeleted").Single().Attribute("val").Value);
            }
        }

        [TestMethod]
        public void TestRowsNotDefinedInContentAreInvalidAndDropped()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { DanglingRow = true }, true);
                ApplyOnWord(path, Def(3, 4, FullData), true);
                var res = ReadWord(path);
                Assert.IsFalse(res.Cells.ContainsKey("A5"), "the row with a single cell is removed");
            }
        }

        [TestMethod]
        public void TestShortCachesAreCompleted()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { ShortCaches = true }, true);
                ApplyOnWord(path, Def(3, 4, FullData), true);
                var res = ReadWord(path);
                CollectionAssert.AreEqual(new[] { "Q1", "Q2", "Q3" }, Values(res.Chart, 0, "cat"));
                CollectionAssert.AreEqual(new[] { "10", "11", "12" }, Values(res.Chart, 0, "val"));
            }
        }

        [TestMethod]
        public void TestChartWithoutCachesIsLeftWithoutCaches()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { WithoutCaches = true }, true);
                ApplyOnWord(path, Def(3, 4, FullData), true);
                var res = ReadWord(path);
                Assert.AreEqual(0, res.Chart.Descendants(C + "pt").Count());
                Assert.AreEqual("10", res.Cells["B2"]);
            }
        }

        [TestMethod]
        public void TestSurplusCachedPointsAreRemoved()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { ExtraCachePoints = true }, true);
                ApplyOnWord(path, Def(3, 4, FullData), true);
                var res = ReadWord(path);
                Assert.AreEqual(3, res.Chart.Descendants(C + "ser").First().Element(C + "cat").Descendants(C + "pt").Count());
            }
        }

        [TestMethod]
        public void TestRectangularRangeIsTrimmedToContent()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { Rectangular = true }, true);
                // range B2:C4 is not adapted: the cached cells outside of the 2 x 3 content are removed
                ApplyOnWord(path, Def(2, 3, "Categories", "Series A", "Q1", "10", "Q2", "11"), true);
                var res = ReadWord(path);
                var pts = res.Chart.Descendants(C + "ser").First().Element(C + "val").Descendants(C + "pt").ToList();
                Assert.IsTrue(pts.Count < 6, "points outside of the content are removed");
            }
        }

        [TestMethod]
        public void TestFormulaWithoutSheetNameOrMissingFormulaOfCachedData()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { NoFormula = true }, true);
                ApplyOnWord(path, Def(3, 4, FullData), true);
                CollectionAssert.AreEqual(new[] { "old" }, Values(ReadWord(path).Chart, 0, "tx"), "no formula: the cache of the title is kept");
            }
        }

        [TestMethod]
        public void TestChartWithoutSpreadsheetIdentifierStillGetsAxisOptions()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { WithWorkbook = false }, true);
                var content = Def(3, 4, FullData);
                content.GraphOptions = new GraphOptions { AxisConfiguration = new AxisDefinition { VerticalAxisMinimal = 1, VerticalAxisMaximal = 3 } };
                ApplyOnWord(path, content, true);
                var res = ReadWord(path);
                Assert.IsNull(res.Cells);
                Assert.AreEqual("1", Scaling(res).Element(C + "min").Attribute("val").Value);
                Assert.AreEqual("3", Scaling(res).Element(C + "max").Attribute("val").Value);
            }
        }

        [TestMethod]
        public void TestUnknownEmbeddedPartRaisesAnError()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { BogusExternalId = true }, true);
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => ApplyOnWord(path, Def(3, 4, FullData), true));
            }
        }

        [TestMethod]
        public void TestEmbeddedSheetWithoutRowsRaisesAnError()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { EmptySheetData = true }, true);
                Assert.ThrowsException<InvalidOperationException>(() => ApplyOnWord(path, Def(3, 4, FullData), true));
            }
        }

        [TestMethod]
        public void TestEmbeddedSheetWithoutSheetDataIsReported()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { WithSheetData = false, WithTable = false }, true);
                // the sheet is reported as not correctly formatted, then the cached values cannot be read from it
                Assert.ThrowsException<NullReferenceException>(() => ApplyOnWord(path, Def(3, 4, FullData), true));
            }
        }

        [TestMethod]
        public void TestEmbeddedWorkbookWithoutTableDefinition()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { WithTable = false }, true);
                ApplyOnWord(path, Def(3, 4, FullData), true);
                var res = ReadWord(path);
                Assert.AreEqual("10", res.Cells["B2"]);
            }
        }

        [TestMethod]
        public void TestAxisOptionsReplaceExistingMinAndMax()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { WithMinMax = true }, true);
                var content = Def(3, 4, FullData);
                content.GraphOptions = new GraphOptions { AxisConfiguration = new AxisDefinition { VerticalAxisMinimal = 0.5, VerticalAxisMaximal = 4.5 } };
                ApplyOnWord(path, content, true);
                var res = ReadWord(path);
                Assert.AreEqual("0.5", Scaling(res).Element(C + "min").Attribute("val").Value);
                Assert.AreEqual("4.5", Scaling(res).Element(C + "max").Attribute("val").Value);
            }
        }

        [TestMethod]
        public void TestAxisMinimalOnly()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec(), true);
                var content = Def(3, 4, FullData);
                content.GraphOptions = new GraphOptions { AxisConfiguration = new AxisDefinition { VerticalAxisMinimal = 2 } };
                ApplyOnWord(path, content, true);
                var res = ReadWord(path);
                Assert.AreEqual("2", Scaling(res).Element(C + "min").Attribute("val").Value);
                Assert.IsNull(Scaling(res).Element(C + "max"));
            }
        }

        [TestMethod]
        public void TestAxisMaximalOnlyKeepsAReasonableMajorUnit()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { MajorUnit = 1, WithMinMax = true }, true);
                var content = Def(3, 4, FullData);
                content.GraphOptions = new GraphOptions { AxisConfiguration = new AxisDefinition { VerticalAxisMaximal = 10 } };
                ApplyOnWord(path, content, true);
                var res = ReadWord(path);
                Assert.AreEqual("10", Scaling(res).Element(C + "max").Attribute("val").Value);
                Assert.IsNotNull(res.Chart.Descendants(C + "valAx").Single().Element(C + "majorUnit"), "10 steps of 1 are reasonable");
            }
        }

        [TestMethod]
        public void TestMajorUnitProducingTooManyLabelsIsRemoved()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { MajorUnit = 0.5, WithMinMax = true }, true);
                var content = Def(3, 4, FullData);
                content.GraphOptions = new GraphOptions { AxisConfiguration = new AxisDefinition { VerticalAxisMinimal = 0, VerticalAxisMaximal = 100 } };
                ApplyOnWord(path, content, true);
                var res = ReadWord(path);
                Assert.AreEqual("100", Scaling(res).Element(C + "max").Attribute("val").Value);
                Assert.IsNull(res.Chart.Descendants(C + "valAx").Single().Element(C + "majorUnit"), "the major unit of the template is removed: 200 labels would be drawn");
            }
        }

        [TestMethod]
        public void TestAxisOptionsWithoutValueAxisAreIgnored()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { WithValueAxis = false }, true);
                var content = Def(3, 4, FullData);
                content.GraphOptions = new GraphOptions { AxisConfiguration = new AxisDefinition { VerticalAxisMinimal = 1, VerticalAxisMaximal = 3 } };
                ApplyOnWord(path, content, true);
                Assert.AreEqual(0, ReadWord(path).Chart.Descendants(C + "valAx").Count());
            }
        }

        [TestMethod]
        public void TestGraphOptionsWithoutConfigurationAreIgnored()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { WithMinMax = true }, true);
                var content = Def(3, 4, FullData);
                content.GraphOptions = new GraphOptions { AxisConfiguration = new AxisDefinition() };
                ApplyOnWord(path, content, true);
                var res = ReadWord(path);
                Assert.AreEqual("0", Scaling(res).Element(C + "min").Attribute("val").Value);
                Assert.AreEqual("4", Scaling(res).Element(C + "max").Attribute("val").Value);
            }
        }

        [TestMethod]
        public void TestSheetWithOnlyTheHeaderRowCannotBeExtended()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { HeaderOnly = true }, true);
                ApplyOnWord(path, Def(3, 4, FullData), true);
                var res = ReadWord(path);
                Assert.AreEqual("Categories", res.Cells["A1"]);
                Assert.IsFalse(res.Cells.ContainsKey("A2"), "no model row to copy: no row is added");
            }
        }

        [TestMethod]
        public void TestEmptyNumericCellIsReported()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { EmptyCell = true }, true);
                // 2 columns: the cell B3 has no value to fill; the value of the cells cannot be read for the cached values
                Assert.ThrowsException<NullReferenceException>(() =>
                    ApplyOnWord(path, Def(2, 4, "Categories", "Series A", "Q1", "10", "Q2", "11", "Q3", "12"), true));
            }
        }

        [TestMethod]
        public void TestSeriesInRowsAreTrimmedToTheColumnsOfContent()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { Horizontal = true }, true);
                ApplyOnWord(path, Def(2, 4, "Categories", "Series A", "Q1", "10", "Q2", "11", "Q3", "12"), true);
                var res = ReadWord(path);
                Assert.AreEqual("Sheet1!$B$2:$B$2", Formula(res.Chart, 0, "val"));
            }
        }

        [TestMethod]
        public void TestCachedPointWithoutValueIsReported()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { CachePointWithoutValue = true }, true);
                ApplyOnWord(path, Def(3, 4, FullData), true);
                var res = ReadWord(path);
                // the point without value cannot be updated, the others are
                CollectionAssert.AreEqual(new[] { "11", "12" }, Values(res.Chart, 0, "val"));
            }
        }

        [TestMethod]
        public void TestDataLabelWithoutIndexIsSkipped()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { DataLabels = true, DataLabelNoIdx = true }, true);
                var content = Def(3, 4, FullData);
                content.GraphDataLabelText = true;
                content.DataLabel = new[] { "L0", "L1" };
                ApplyOnWord(path, content, true);
                var res = ReadWord(path);
                Assert.AreEqual(2, res.Chart.Descendants(C + "ser").First().Descendants(C + "dLbl").Count());
                CollectionAssert.AreEqual(new[] { "lbl0", "lbl1" }, res.Chart.Descendants(C + "ser").First().Descendants(C + "dLbl").Select(l => l.Descendants(Xa + "t").Single().Value).ToArray(), "the labels are unchanged");
            }
        }

        [TestMethod]
        public void TestChartWithoutChartElementIsReported()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec { NoChartElement = true }, true);
                ApplyOnWord(path, Def(3, 4, FullData), true);
                Assert.AreEqual(0, ReadWord(path).Chart.Descendants(C + "chart").Count());
            }
        }

        [TestMethod]
        public void TestBlockWithoutContentIsReported()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec(), true);
                using (var doc = WordprocessingDocument.Open(path, true))
                {
                    // an empty paragraph has no child: there is no placeholder content
                    var empty = new W.Paragraph();
                    var item = new BlockItem { OxpBlock = empty, XBlock = XElement.Parse(empty.OuterXml), Container = doc };
                    DocData.InvokeStatic(typeof(GraphBlock), "ApplyContent", DocData.WithApplication(path, "MyApp"), doc, item, Def(3, 4, FullData), new Dictionary<string, string>());
                }
                // an excel report has no placeholder either
                using (var doc = WordprocessingDocument.Open(path, true))
                {
                    var block = doc.MainDocumentPart.Document.Descendants<W.SdtBlock>().First();
                    var item = new BlockItem { OxpBlock = block, XBlock = XElement.Parse(block.OuterXml), Container = doc };
                    DocData.InvokeStatic(typeof(GraphBlock), "ApplyContent", DocData.WithApplication("report.xlsx", "MyApp"), doc, item, Def(3, 4, FullData), new Dictionary<string, string>());
                }
                Assert.AreEqual("Series 1", ReadWord(path).Cells["B1"]);
            }
        }

        private static void ApplyOnBlockWithoutChart(string path, Func<XElement, XElement> parentOf, Action<XElement> check)
        {
            using (var doc = WordprocessingDocument.Open(path, true))
            {
                var block = doc.MainDocumentPart.Document.Descendants<W.SdtBlock>().First();
                var root = new XElement("root", XElement.Parse(block.OuterXml));
                var xblock = parentOf == null ? XElement.Parse(block.OuterXml) : root.Elements().First();
                var item = new BlockItem { OxpBlock = block, XBlock = xblock, Container = doc };
                try
                {
                    DocData.InvokeStatic(typeof(GraphBlock), "ApplyContent", DocData.WithApplication(path, "MyApp"), doc, item, Def(3, 4, FullData), new Dictionary<string, string>());
                }
                finally
                {
                    check?.Invoke(root);
                }
            }
        }

        [TestMethod]
        public void TestPlaceholderWithoutChartReplacesTheBlock()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    b.Append(DocTemplates.BlockSdt(DocData.GenericGraphAlias, null, new W.Paragraph(new W.Run(new W.Text("no graphic here")))));
                });
                ApplyOnBlockWithoutChart(path, e => e, root =>
                {
                    StringAssert.Contains(root.ToString(), "no graphic here");
                    Assert.IsFalse(root.Elements().Any(e => e.Name.LocalName == "sdt"), "the content control is replaced by its content in the xml block");
                });
            }
        }

        [TestMethod]
        public void TestPlaceholderWithoutChartAndWithoutParentFails()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    b.Append(DocTemplates.BlockSdt(DocData.GenericGraphAlias, null, new W.Paragraph(new W.Run(new W.Text("no graphic here")))));
                });
                Assert.ThrowsException<InvalidOperationException>(() => ApplyOnBlockWithoutChart(path, null, null));
            }
        }

        [TestMethod]
        public void TestGraphicWhichIsNotAChart()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    string xml = "<w:drawing xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">" +
                                 "<wp:inline xmlns:wp=\"http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing\"><wp:extent cx=\"1\" cy=\"1\"/><wp:docPr id=\"1\" name=\"p\"/>" +
                                 "<a:graphic xmlns:a=\"" + DocTemplates.NsA + "\"><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"/></a:graphic></wp:inline></w:drawing>";
                    b.Append(DocTemplates.BlockSdt(DocData.GenericGraphAlias, null, new W.Paragraph(new W.Run(new W.Drawing(xml)))));
                });
                ApplyOnBlockWithoutChart(path, e => e, root => Assert.IsFalse(root.Elements().Any(e => e.Name.LocalName == "sdt")));
            }
        }

        [TestMethod]
        public void TestPlaceholderElementsAccessors()
        {
            var type = typeof(GraphBlock);
            var elements = new List<XElement> { new XElement("a") };
            Assert.IsNull(DocData.InvokeStatic(type, "GetElementsInPlaceHolder", DocData.WithApplication("x.xlsx", "n"), elements));
                        Assert.AreEqual(1, ((IEnumerable<XElement>)DocData.InvokeStatic(type, "GetElementsInPlaceHolder", DocData.WithApplication("x.pptx", "n"), elements)).Count());
            Assert.AreEqual(0, ((IEnumerable<XElement>)DocData.InvokeStatic(type, "GetElementsInPlaceHolder", DocData.WithApplication("x.docx", "n"), elements)).Count());

            var para = new W.Paragraph(new W.Run(new W.Text("t")));
            Assert.IsNull(DocData.InvokeStatic(type, "GetElements", para, FormatType.Excel));
            Assert.IsNull(DocData.InvokeStatic(type, "GetElements", para, (FormatType)99));
            Assert.AreEqual(1, ((IEnumerable<XElement>)DocData.InvokeStatic(type, "GetElements", para, FormatType.PowerPoint)).Count());
            Assert.AreEqual(1, ((IEnumerable<XElement>)DocData.InvokeStatic(type, "GetElements", para, FormatType.Word)).Count());
            // a content control gathers the content of its block contents
            var sdtBlock = DocTemplates.BlockSdt("a", null, new W.Paragraph());
            Assert.AreEqual(1, ((IEnumerable<XElement>)DocData.InvokeStatic(type, "GetElements", sdtBlock, FormatType.Word)).Count());
        }

        [TestMethod]
        public void TestGetChartPartForTheDifferentPackages()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewWordChartDoc(tmp, new DocTemplates.ChartSpec(), true);
                using (var doc = WordprocessingDocument.Open(path, false))
                {
                    string rid = doc.MainDocumentPart.GetIdOfPart(doc.MainDocumentPart.ChartParts.Single());
                    var part = DocData.InvokeStatic(typeof(GraphBlock), "GetChartPart", doc, null, rid);
                    Assert.IsInstanceOfType(part, typeof(ChartPart));
                }
                string pptx = tmp.PathOf("t.pptx");
                DocTemplates.CreatePptx(pptx, (sp, tree) => { DocTemplates.AddChart(sp, new DocTemplates.ChartSpec()); });
                using (var doc = PresentationDocument.Open(pptx, false))
                {
                    var slide = doc.PresentationPart.SlideParts.Single();
                    string rid = slide.GetIdOfPart(slide.ChartParts.Single());
                    var item = new BlockItem { Container = slide };
                    Assert.IsInstanceOfType(DocData.InvokeStatic(typeof(GraphBlock), "GetChartPart", doc, item, rid), typeof(ChartPart));
                }
                string xlsx = tmp.PathOf("t.xlsx");
                DocTemplates.CreateXlsx(xlsx, null, Tuple.Create("A1", "x"));
                using (var doc = SpreadsheetDocument.Open(xlsx, true))
                {
                    var sheet = doc.WorkbookPart.WorksheetParts.Single();
                    // the chart is looked for in the worksheet part, which does not own it
                    Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
                        DocData.InvokeStatic(typeof(GraphBlock), "GetChartPart", doc, new BlockItem { Container = sheet }, "rId1"));
                }
            }
        }

        [TestMethod]
        public void TestBuildContentOfUnknownBlockDoesNothing()
        {
            var before = Thread.CurrentThread.CurrentCulture;
            try
            {
                GraphBlock.BuildContent(DocData.WithApplication("x.docx", "n"), null, null, "NO_SUCH_GRAPH", new Dictionary<string, string>());
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }
    }
}
