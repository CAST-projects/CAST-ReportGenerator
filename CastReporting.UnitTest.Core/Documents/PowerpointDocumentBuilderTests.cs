using CastReporting.Reporting.ReportingModel;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace CastReporting.UnitTest.Documents
{
    [TestClass]
    public class PowerpointDocumentBuilderTests
    {
        [TestInitialize]
        public void Initialize()
        {
            CastReporting.UnitTest.Reporting.TestUtility.SetCulture("invariant");
        }

        private static string[] CellTexts(string path)
        {
            using (var doc = PresentationDocument.Open(path, false))
            {
                var slide = doc.PresentationPart.SlideParts.Single().Slide;
                return slide.Descendants<A.TableCell>().Select(c => c.InnerText).ToArray();
            }
        }

        [TestMethod]
        public void TestTextShapeIsReplacedAndEmptyRunsCorrected()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.pptx");
                DocTemplates.CreatePptx(path, (sp, tree) =>
                {
                    tree.Append(DocTemplates.PptTextShape(2, "TEXT;APPLICATION_NAME", "placeholder"));
                    tree.Append(DocTemplates.PptTextShape(3, null, ""));            // no block, but an empty run
                    tree.Append(DocTemplates.PptTextShape(4, "TEXT;NO_SUCH_BLOCK", "unchanged"));
                });
                DocData.Build(DocData.WithApplication(path, "MyApp"));

                using (var doc = PresentationDocument.Open(path, false))
                {
                    var shapes = doc.PresentationPart.SlideParts.Single().Slide.Descendants<P.Shape>().ToList();
                    Assert.AreEqual(3, shapes.Count);
                    Assert.AreEqual("MyApp", shapes[0].InnerText);
                    Assert.AreEqual(true, shapes[0].Descendants<A.RunProperties>().First().Bold.Value, "run format is kept");
                    Assert.AreEqual(" ", shapes[1].InnerText, "an empty run receives a space");
                    Assert.AreEqual("unchanged", shapes[2].InnerText);
                }
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestTableGetsMissingColumns()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.pptx");
                DocTemplates.CreatePptx(path, (sp, tree) =>
                {
                    // 3 columns in the template, 4 needed
                    tree.Append(DocTemplates.PptTable(2, DocData.GenericTableAlias, 3, 3, true));
                });
                DocData.Build(DocData.WithSnapshot(path));

                CollectionAssert.AreEqual(DocData.GenericTableValues, CellTexts(path));
                using (var doc = PresentationDocument.Open(path, false))
                {
                    var table = doc.PresentationPart.SlideParts.Single().Slide.Descendants<A.Table>().Single();
                    Assert.AreEqual(4, table.TableGrid.Elements<A.GridColumn>().Count());
                    Assert.AreEqual(2, table.Elements<A.TableRow>().Count());
                    Assert.IsTrue(table.TableGrid.Elements<A.GridColumn>().All(c => c.Width.Value > 0));
                }
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestTableLosesExtraColumns()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.pptx");
                DocTemplates.CreatePptx(path, (sp, tree) =>
                {
                    tree.Append(DocTemplates.PptTable(2, DocData.GenericTableAlias, 6, 3, false));
                });
                DocData.Build(DocData.WithSnapshot(path));

                CollectionAssert.AreEqual(DocData.GenericTableValues, CellTexts(path));
                using (var doc = PresentationDocument.Open(path, false))
                {
                    var table = doc.PresentationPart.SlideParts.Single().Slide.Descendants<A.Table>().Single();
                    Assert.AreEqual(4, table.TableGrid.Elements<A.GridColumn>().Count());
                }
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestTableWithSameColumnCount()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.pptx");
                DocTemplates.CreatePptx(path, (sp, tree) =>
                {
                    tree.Append(DocTemplates.PptTable(2, DocData.GenericTableAlias, 4, 2, false));
                });
                DocData.Build(DocData.WithSnapshot(path));
                CollectionAssert.AreEqual(DocData.GenericTableValues, CellTexts(path));
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestTableWithSingleRowIsLeftAsIs()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.pptx");
                DocTemplates.CreatePptx(path, (sp, tree) =>
                {
                    // a table without a content row cannot be used: the error is logged, the slide is kept
                    tree.Append(DocTemplates.PptTable(2, DocData.GenericTableAlias, 3, 1, false));
                });
                DocData.Build(DocData.WithSnapshot(path));
                CollectionAssert.AreEqual(new[] { "H0", "H1", "H2" }, CellTexts(path));
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestTableWithoutRowIsLeftAsIs()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.pptx");
                DocTemplates.CreatePptx(path, (sp, tree) =>
                {
                    tree.Append(DocTemplates.PptTable(2, DocData.GenericTableAlias, 3, 0, false));
                });
                DocData.Build(DocData.WithSnapshot(path));
                Assert.AreEqual(0, CellTexts(path).Length);
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestTableBlockOnAShapeAndOnAFrameWithoutTable()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.pptx");
                DocTemplates.CreatePptx(path, (sp, tree) =>
                {
                    // a shape is not a table: nothing can be loaded
                    tree.Append(DocTemplates.PptTextShape(2, DocData.GenericTableAlias, "shape"));
                    // a frame holding a chart is not a table either
                    string rid = DocTemplates.AddChart(sp, new DocTemplates.ChartSpec());
                    tree.Append(DocTemplates.PptChartFrame(3, DocData.GenericTableAlias, rid));
                });
                DocData.Build(DocData.WithSnapshot(path));
                using (var doc = PresentationDocument.Open(path, false))
                {
                    var slide = doc.PresentationPart.SlideParts.Single().Slide;
                    Assert.AreEqual("shape", slide.Descendants<P.Shape>().Single().InnerText);
                    Assert.AreEqual(1, slide.Descendants<P.GraphicFrame>().Count());
                }
            }
        }

        [TestMethod]
        public void TestUnknownBlockTypeIsIgnored()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.pptx");
                DocTemplates.CreatePptx(path, (sp, tree) =>
                {
                    tree.Append(DocTemplates.PptTextShape(2, "WHATEVER;APPLICATION_NAME", "kept"));
                });
                DocData.Build(DocData.WithApplication(path, "MyApp"));
                using (var doc = PresentationDocument.Open(path, false))
                {
                    Assert.AreEqual("kept", doc.PresentationPart.SlideParts.Single().Slide.Descendants<P.Shape>().Single().InnerText);
                }
            }
        }

        [TestMethod]
        public void TestPresentationWithoutSlideIsAccepted()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.pptx");
                using (var doc = PresentationDocument.Create(path, DocumentFormat.OpenXml.PresentationDocumentType.Presentation))
                {
                    var pp = doc.AddPresentationPart();
                    pp.Presentation = new P.Presentation();
                    pp.Presentation.Save();
                }
                DocData.Build(DocData.WithApplication(path, "MyApp"));
            }
        }
    }
}
