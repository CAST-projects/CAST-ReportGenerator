using CastReporting.Reporting.ReportingModel;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace CastReporting.UnitTest.Documents
{
    [TestClass]
    public class WordDocumentBuilderTests
    {
        [TestInitialize]
        public void Initialize()
        {
            CastReporting.UnitTest.Reporting.TestUtility.SetCulture("invariant");
        }

        private static string[] CellTexts(string path)
        {
            using (var doc = WordprocessingDocument.Open(path, false))
            {
                return doc.MainDocumentPart.Document.Descendants<W.TableCell>().Select(c => c.InnerText).ToArray();
            }
        }

        [TestMethod]
        public void TestTextInContentControlKeepsRunProperties()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    b.Append(DocTemplates.TextSdt("TEXT;APPLICATION_NAME", null, "placeholder", true));
                });
                DocData.Build(DocData.WithApplication(path, "MyApp"));

                Assert.AreEqual("MyApp", DocTemplates.WordTexts(path));
                using (var doc = WordprocessingDocument.Open(path, false))
                {
                    Assert.AreEqual(0, doc.MainDocumentPart.Document.Descendants<W.SdtRun>().Count(), "the content control is replaced by a run");
                    var run = doc.MainDocumentPart.Document.Descendants<W.Run>().Single();
                    Assert.IsNotNull(run.RunProperties?.Bold, "the format of the placeholder run is kept");
                }
            }
        }

        [TestMethod]
        public void TestTextConfigurationInTagOnly()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    b.Append(DocTemplates.TextSdt(null, "TEXT;APPLICATION_NAME;A=1,B=2", "placeholder", false));
                });
                DocData.Build(DocData.WithApplication(path, "Tagged"));
                Assert.AreEqual("Tagged", DocTemplates.WordTexts(path));
            }
        }

        [TestMethod]
        public void TestTextConfigurationInAliasAndTag()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    // options come from the tag when an alias is given; an option without value is accepted
                    b.Append(DocTemplates.TextSdt("TEXT;APPLICATION_NAME", "A=1,FLAG,C=3", "placeholder", false));
                    b.Append(DocTemplates.TextSdt("TEXT;APPLICATION_NAME;X=1", null, "placeholder", false));
                });
                DocData.Build(DocData.WithApplication(path, "Both"));
                Assert.AreEqual("Both|Both", DocTemplates.WordTexts(path));
            }
        }

        [TestMethod]
        public void TestTextInTextBox()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    var drawing = DocTemplates.WordPlainDrawing("TEXT;APPLICATION_NAME", "box placeholder");
                    b.Append(new W.Paragraph(new W.Run(drawing)));
                });
                DocData.Build(DocData.WithApplication(path, "InBox"));
                using (var doc = WordprocessingDocument.Open(path, false))
                {
                    StringAssert.Contains(doc.MainDocumentPart.Document.InnerXml, "InBox");
                    Assert.IsFalse(doc.MainDocumentPart.Document.InnerXml.Contains("box placeholder"));
                }
            }
        }

        [TestMethod]
        public void TestTextInHeaderAndFooter()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    b.Append(new W.Paragraph(new W.Run(new W.Text("body"))));
                    var header = m.AddNewPart<HeaderPart>();
                    header.Header = new W.Header(DocTemplates.TextSdt("TEXT;APPLICATION_NAME", null, "h", false));
                    header.Header.Save();
                    var footer = m.AddNewPart<FooterPart>();
                    footer.Footer = new W.Footer(DocTemplates.TextSdt("TEXT;APPLICATION_NAME", null, "f", false));
                    footer.Footer.Save();
                });
                DocData.Build(DocData.WithApplication(path, "HF"));
                using (var doc = WordprocessingDocument.Open(path, false))
                {
                    Assert.AreEqual("HF", doc.MainDocumentPart.HeaderParts.Single().Header.InnerText);
                    Assert.AreEqual("HF", doc.MainDocumentPart.FooterParts.Single().Footer.InnerText);
                    Assert.AreEqual("body", doc.MainDocumentPart.Document.InnerText);
                }
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestTableInContentControlWithMoreColumnsInContent()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    // 3 columns in the template, the content needs 4
                    b.Append(DocTemplates.BlockSdt(DocData.GenericTableAlias, null, DocTemplates.WordTable(3, 2, null, true)));
                });
                DocData.Build(DocData.WithSnapshot(path));

                CollectionAssert.AreEqual(DocData.GenericTableValues, CellTexts(path));
                using (var doc = WordprocessingDocument.Open(path, false))
                {
                    var table = doc.MainDocumentPart.Document.Descendants<W.Table>().Single();
                    Assert.AreEqual(4, table.Descendants<W.GridColumn>().Count());
                    Assert.AreEqual(2, table.Descendants<W.TableRow>().Count());
                    Assert.AreEqual(0, doc.MainDocumentPart.Document.Descendants<W.SdtBlock>().Count(), "the content control is replaced by the table");
                }
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestTableWithFewerColumnsInContent()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    // 6 columns in the template, the content needs 4
                    b.Append(DocTemplates.BlockSdt(DocData.GenericTableAlias, null, DocTemplates.WordTable(6, 3, null, false)));
                });
                DocData.Build(DocData.WithSnapshot(path));

                CollectionAssert.AreEqual(DocData.GenericTableValues, CellTexts(path));
                using (var doc = WordprocessingDocument.Open(path, false))
                {
                    Assert.AreEqual(4, doc.MainDocumentPart.Document.Descendants<W.GridColumn>().Count());
                }
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestTableNotInContentControl()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    // the configuration is the description of the table; options are in the third part
                    b.Append(DocTemplates.WordTable(4, 2, DocData.GenericTableAlias, false));
                    b.Append(new W.Paragraph(new W.Run(new W.Text("after"))));
                });
                DocData.Build(DocData.WithSnapshot(path));

                CollectionAssert.AreEqual(DocData.GenericTableValues, CellTexts(path));
                Assert.IsTrue(DocTemplates.WordTexts(path).EndsWith("|after"));
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestTableConfigurationWithOptionsInThirdPart()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    b.Append(DocTemplates.WordTable(4, 2, "TABLE;GENERIC_TABLE;COL1=METRICS,ROW1=SNAPSHOTS,METRICS=60014,SNAPSHOTS=CURRENT", false));
                });
                DocData.Build(DocData.WithSnapshot(path));
                CollectionAssert.AreEqual(new[] { "Snapshots", "Efficiency", "PreVersion 1.5.0 sprint 2 shot 2 - V-1.5.0_Sprint 2_2", "2.59" }, CellTexts(path));
            }
        }

        [TestMethod]
        public void TestUnknownBlockTypeAndNameLeaveTheDocumentUntouched()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    b.Append(DocTemplates.TextSdt("UNKNOWNTYPE;APPLICATION_NAME", null, "one", false));
                    b.Append(DocTemplates.TextSdt("TEXT;NO_SUCH_BLOCK", null, "two", false));
                    b.Append(DocTemplates.TextSdt(null, null, "three", false));
                    b.Append(DocTemplates.TextSdt("ONLYONEPART", null, "four", false));
                });
                DocData.Build(DocData.WithApplication(path, "MyApp"));
                Assert.AreEqual("one|two|three|four", DocTemplates.WordTexts(path));
            }
        }

        [TestMethod]
        [DeploymentItem(@"Data/Sample1Current.json", "Data")]
        public void TestExceptionInBlockProcessingIsPropagated()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                DocTemplates.CreateDocx(path, (m, b) =>
                {
                    // a table with a single row has no row template for the content
                    b.Append(DocTemplates.BlockSdt(DocData.GenericTableAlias, null, DocTemplates.WordTable(3, 1, null, false)));
                });
                Assert.ThrowsException<InvalidOperationException>(() => DocData.Build(DocData.WithSnapshot(path)));
            }
        }

        [TestMethod]
        public void TestWithoutFileNameNothingIsBuilt()
        {
            // an unknown extension is handled as a word document; without a file there is no package to build
            foreach (var name in new[] { "", "   ", null })
            {
                DocData.Build(DocData.WithApplication(name, "MyApp"));
            }
        }

        [TestMethod]
        public void TestCorruptedTemplateIsRejected()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.docx");
                File.WriteAllText(path, "this is not a docx");
                Assert.ThrowsException<FileFormatException>(() => DocData.Build(DocData.WithApplication(path, "MyApp")));
            }
        }
    }
}
