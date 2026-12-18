using CastReporting.Reporting.Builder.BlockProcessing;
using DocumentFormat.OpenXml.Packaging;
using OpenXmlPowerTools;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace CastReporting.UnitTest.Documents
{
    [TestClass]
    public class WorksheetAccessorExtTests
    {
        [TestMethod]
        public void TestFormulaWithSheetAndAbsoluteReferences()
        {
            int sr, sc, er, ec;
            string sheet = WorksheetAccessorExt.GetFormulaCoord("Sheet1!$B$2:$D$10", out sr, out sc, out er, out ec);
            Assert.AreEqual("Sheet1", sheet);
            Assert.AreEqual(2, sr);
            Assert.AreEqual(2, sc);
            Assert.AreEqual(10, er);
            Assert.AreEqual(4, ec);
        }

        [TestMethod]
        public void TestFormulaWithSingleCellAndWithoutSheet()
        {
            int sr, sc, er, ec;
            string sheet = WorksheetAccessorExt.GetFormulaCoord("C7", out sr, out sc, out er, out ec);
            Assert.IsNull(sheet);
            Assert.AreEqual(7, sr);
            Assert.AreEqual(3, sc);
            Assert.AreEqual(7, er);
            Assert.AreEqual(3, ec);
        }

        [TestMethod]
        public void TestFormulaWithSeveralLettersColumns()
        {
            int sr, sc, er, ec;
            WorksheetAccessorExt.GetFormulaCoord("My Sheet!AA5:AB12", out sr, out sc, out er, out ec);
            Assert.AreEqual(5, sr);
            Assert.AreEqual(27, sc);
            Assert.AreEqual(12, er);
            Assert.AreEqual(28, ec);

            int row, col;
            WorksheetAccessorExt.GetRowColumnValue("Z19", out row, out col);
            Assert.AreEqual(19, row);
            Assert.AreEqual(26, col);
        }

        [TestMethod]
        public void TestSetFormula()
        {
            Assert.AreEqual("Sheet1!$B$2:$D$10", WorksheetAccessorExt.SetFormula("Sheet1", 2, 2, 10, 4));
            Assert.AreEqual("$A$1:$A$3", WorksheetAccessorExt.SetFormula(null, 1, 1, 3, 1));
            Assert.AreEqual("A1:C3", WorksheetAccessorExt.SetFormula("", 1, 1, 3, 3, false));
            Assert.AreEqual("S!A1:C3", WorksheetAccessorExt.SetFormula("S", 1, 1, 3, 3, false));
        }

        [TestMethod]
        public void TestClassCannotBeInstantiated()
        {
            var ctor = typeof(WorksheetAccessorExt).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
            Assert.IsNotNull(ctor);
            Assert.IsNotNull(ctor.Invoke(null));
            Assert.AreEqual(0, typeof(WorksheetAccessorExt).GetConstructors().Length, "no public constructor");
        }

        private static SpreadsheetDocument OpenChartWorkbook(MemoryStream ms)
        {
            var bytes = DocTemplates.ChartWorkbook(new DocTemplates.ChartSpec());
            ms.SetLength(0);
            ms.Write(bytes, 0, bytes.Length);
            ms.Position = 0;
            return SpreadsheetDocument.Open(ms, true);
        }

        [TestMethod]
        public void TestGetFormulaFindsTheWorksheet()
        {
            using (var ms = new MemoryStream())
            using (var doc = OpenChartWorkbook(ms))
            {
                int sr, sc, er, ec;
                string sheetName;
                var part = WorksheetAccessorExt.GetFormula(doc, "Sheet1!$B$2:$C$4", out sheetName, out sr, out sc, out er, out ec);
                Assert.IsNotNull(part);
                Assert.AreEqual("Sheet1", sheetName);
                Assert.AreEqual(2, sr);
                Assert.AreEqual(2, sc);
                Assert.AreEqual(4, er);
                Assert.AreEqual(3, ec);
                Assert.AreSame(doc.WorkbookPart.WorksheetParts.Single(), part);
            }
        }

        [TestMethod]
        public void TestSharedStrings()
        {
            using (var ms = new MemoryStream())
            using (var doc = OpenChartWorkbook(ms))
            {
                // the new string is added at the end
                Assert.AreEqual(6, WorksheetAccessorExt.AddSharedStringValue(doc, "new one"));
                Assert.AreEqual(7, WorksheetAccessorExt.AddSharedStringValue(doc, ""));

                Assert.IsTrue(WorksheetAccessorExt.SetSharedStringValue(doc, 1, "changed"));
                Assert.IsTrue(WorksheetAccessorExt.SetSharedStringValue(doc, 6, "changed again"));
                Assert.IsTrue(WorksheetAccessorExt.SetSharedStringValue(doc, 7, "from empty"));

                var strings = doc.WorkbookPart.SharedStringTablePart.SharedStringTable.Elements<DocumentFormat.OpenXml.Spreadsheet.SharedStringItem>().Select(s => s.InnerText).ToArray();
                CollectionAssert.AreEqual(new[] { "Categories", "changed", "Series 2", "Cat A", "Cat B", "Cat C", "changed again", "from empty" }, strings);
            }
        }

        [TestMethod]
        public void TestSharedStringWithoutTextElementReceivesOne()
        {
            using (var ms = new MemoryStream())
            using (var doc = OpenChartWorkbook(ms))
            {
                var sst = doc.WorkbookPart.SharedStringTablePart;
                var x = sst.GetXDocument();
                var s = S.si;
                // a rich text item without any direct text element
                x.Root.Add(new System.Xml.Linq.XElement(s, new System.Xml.Linq.XElement(S.r)));
                sst.PutXDocument(x);
                int index = x.Root.Elements().Count() - 1;
                Assert.IsTrue(WorksheetAccessorExt.SetSharedStringValue(doc, index, "text"));
                var item = doc.WorkbookPart.SharedStringTablePart.SharedStringTable.Elements<DocumentFormat.OpenXml.Spreadsheet.SharedStringItem>().Last();
                StringAssert.Contains(item.InnerXml, "text");
            }
        }

        [TestMethod]
        public void TestSharedStringOutOfRange()
        {
            using (var ms = new MemoryStream())
            using (var doc = OpenChartWorkbook(ms))
            {
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => WorksheetAccessorExt.SetSharedStringValue(doc, 100, "x"));
            }
        }
    }
}
