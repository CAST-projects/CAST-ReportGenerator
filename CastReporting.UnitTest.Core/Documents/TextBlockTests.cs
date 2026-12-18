using CastReporting.Reporting.Block.Text;
using CastReporting.Reporting.Builder.BlockProcessing;
using CastReporting.Reporting.ReportingModel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace CastReporting.UnitTest.Documents
{
    [TestClass]
    public class TextBlockTests
    {
        private static BlockItem ItemOf(OpenXmlElement block, OpenXmlPartContainer container)
        {
            return new BlockItem { OxpBlock = block, XBlock = XElement.Parse(block.OuterXml), Container = container };
        }

        private static string NewDocx(DocTempDir tmp)
        {
            string path = tmp.PathOf("t.docx");
            DocTemplates.CreateDocx(path, (m, b) =>
            {
                b.Append(DocTemplates.TextSdt("TEXT;APPLICATION_NAME", null, "placeholder", true));
            });
            return path;
        }

        private static void ApplyOnWord(string path, string content, Func<WordprocessingDocument, OpenXmlPartContainer> containerOf)
        {
            using (var doc = WordprocessingDocument.Open(path, true))
            {
                var block = doc.MainDocumentPart.Document.Descendants<W.SdtRun>().First();
                TextBlock.ApplyContent(DocData.WithApplication(path, "n"), containerOf(doc), ItemOf(block, doc), content);
            }
        }

        [TestMethod]
        public void TestBlockTypeAndTypedAccess()
        {
            Assert.AreEqual("TEXT", TextBlock.BlockTypeName);
            Assert.IsTrue(TextBlock.IsMatching("TEXT"));
            Assert.IsFalse(TextBlock.IsMatching("TABLE"));
            Assert.IsFalse(TextBlock.IsMatching(null));
            var block = new ApplicationName();
            Assert.AreEqual("MyApp", block.GetContent(DocData.WithApplication("x.docx", "MyApp"), new Dictionary<string, string>()));
        }

        [TestMethod]
        public void TestBuildContentOfUnknownBlockDoesNothing()
        {
            TextBlock.BuildContent(DocData.WithApplication("x.docx", "n"), null, null, "NO_SUCH_TEXT", new Dictionary<string, string>());
        }

        [TestMethod]
        public void TestWordTextWithLeadingOrTrailingSpacesIsPreserved()
        {
            foreach (var content in new[] { " lead", "trail ", " both " })
            {
                using (var tmp = new DocTempDir())
                {
                    string path = NewDocx(tmp);
                    ApplyOnWord(path, content, doc => doc);
                    using (var doc = WordprocessingDocument.Open(path, false))
                    {
                        var text = doc.MainDocumentPart.Document.Descendants<W.Text>().Single();
                        Assert.AreEqual(content, text.Text);
                        Assert.AreEqual(SpaceProcessingModeValues.Preserve, text.Space.Value);
                    }
                }
            }
        }

        [TestMethod]
        public void TestWordTextWithoutSpaceHandlingAndEmptyText()
        {
            foreach (var content in new[] { "plain", "", null })
            {
                using (var tmp = new DocTempDir())
                {
                    string path = NewDocx(tmp);
                    ApplyOnWord(path, content, doc => doc);
                    using (var doc = WordprocessingDocument.Open(path, false))
                    {
                        var text = doc.MainDocumentPart.Document.Descendants<W.Text>().Single();
                        Assert.AreEqual(content ?? "", text.Text);
                        Assert.IsNull(text.Space);
                    }
                }
            }
        }

        [TestMethod]
        public void TestWordTextWhenTheContainerIsNotWordRelated()
        {
            using (var tmp = new DocTempDir())
            {
                string path = NewDocx(tmp);
                string pptx = tmp.PathOf("t.pptx");
                DocTemplates.CreatePptx(pptx, (sp, tree) => { });
                using (var ppt = PresentationDocument.Open(pptx, false))
                {
                    var slide = ppt.PresentationPart.SlideParts.Single();
                    // the text is replaced, but no main document part can be found to save
                    ApplyOnWord(path, "no save", doc => slide);
                }
                Assert.AreEqual("no save", DocTemplates.WordTexts(path));
            }
        }

        [TestMethod]
        public void TestPowerpointText()
        {
            using (var tmp = new DocTempDir())
            {
                string path = tmp.PathOf("t.pptx");
                DocTemplates.CreatePptx(path, (sp, tree) => { tree.Append(DocTemplates.PptTextShape(2, "TEXT;X", "placeholder")); });
                using (var doc = PresentationDocument.Open(path, true))
                {
                    var slide = doc.PresentationPart.SlideParts.Single();
                    var shape = slide.Slide.Descendants<P.Shape>().Single();
                    TextBlock.ApplyContent(DocData.WithApplication(path, "n"), slide, ItemOf(shape, slide), "new text");
                }
                using (var doc = PresentationDocument.Open(path, false))
                {
                    var shape = doc.PresentationPart.SlideParts.Single().Slide.Descendants<P.Shape>().Single();
                    Assert.AreEqual("new text", shape.InnerText);
                    Assert.AreEqual(1, shape.Descendants<A.Run>().Count());
                    Assert.IsTrue(shape.Descendants<A.RunProperties>().Single().Bold.Value);
                }
            }
        }

        [TestMethod]
        public void TestExcelReportHasNoTextContent()
        {
            var block = new W.Paragraph(new W.Run(new W.Text("kept")));
            // nothing happens: the excel texts are managed by the builder
            TextBlock.ApplyContent(DocData.WithApplication("x.xlsx", "n"), null, ItemOf(block, null), "new");
            Assert.AreEqual("kept", block.InnerText);
            Assert.ThrowsException<NotImplementedException>(() =>
                DocData.InvokeStatic(typeof(TextBlock), "UpdateBlock", DocData.WithApplication("x.xlsx", "n"), null, block, "new"));
            Assert.ThrowsException<NotImplementedException>(() =>
                DocData.InvokeStatic(typeof(TextBlock), "UpdateExcelBlock", null, block, "new"));
        }
    }
}
