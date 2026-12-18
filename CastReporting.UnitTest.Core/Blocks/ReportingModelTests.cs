using CastReporting.Reporting.Atrributes;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;

namespace CastReporting.UnitTest.Blocks
{
    [TestClass]
    public class ReportingModelTests
    {
        [TestMethod]
        public void ReportData_ReportTypeAndDispose()
        {
            var rd = new ReportData();
            rd.FileName = "a.docx";
            Assert.AreEqual(FormatType.Word, rd.ReportType);
            rd.FileName = "a.xlsx";
            Assert.AreEqual(FormatType.Excel, rd.ReportType);
            rd.FileName = "a.pptx";
            Assert.AreEqual(FormatType.PowerPoint, rd.ReportType);
            rd.FileName = "a.txt";
            Assert.AreEqual((FormatType)0, rd.ReportType);
            rd.SnapshotExplorer = new BlkExplorer();
            rd.RuleExplorer = new BlkRules();
            rd.Dispose();
            new ReportData().Dispose();
        }

        [TestMethod]
        public void TableDefinition_Properties()
        {
            var t = new TableDefinition { DataLabel = new[] { "l" }, GraphDataLabelText = true };
            Assert.AreEqual("l", t.DataLabel.Single());
            Assert.IsTrue(t.GraphDataLabelText);
            Assert.IsFalse(t.HasCellsAttributes());
            t.CellsAttributes = new List<CellAttributes>();
            Assert.IsFalse(t.HasCellsAttributes());
            t.CellsAttributes.Add(new CellAttributes(1, "Red"));
            Assert.IsTrue(t.HasCellsAttributes());
        }

        [TestMethod]
        public void AxisDefinition_HorizontalAxis()
        {
            var a = new AxisDefinition();
            Assert.IsFalse(a.HasDefinitions);
            a.HorizontalAxisMinimal = 1;
            Assert.IsTrue(a.HasDefinitions);
            a.HorizontalAxisMinimal = null;
            a.HorizontalAxisMaximal = 2;
            Assert.IsTrue(a.HasDefinitions);
            Assert.AreEqual(2, a.HorizontalAxisMaximal);
        }

        [TestMethod]
        public void CellAttributes_Constructors()
        {
            var c = new CellAttributes(3, "Red", Color.Blue);
            Assert.AreEqual(3, c.Index);
            Assert.AreEqual("Red", c.BackgroundColor);
            Assert.AreEqual(Color.Blue, c.FontColor);
            Assert.AreEqual(string.Empty, c.Effect);
            Assert.AreEqual("bold", new CellAttributes(1, "Red", "bold").Effect);
            Assert.AreEqual("bold", new CellAttributes(1, "Red", Color.Blue, "bold").Effect);
        }

        [TestMethod]
        public void HeaderDefinition_InsertIndexOfAndReadOnly()
        {
            var h = new HeaderDefinition();
            h.Append("b");
            h.Append("c", false);
            h.Insert(0, "a");
            Assert.AreEqual(1, h.IndexOf("b"));
            Assert.AreEqual(2, h.Count);
            var row = h.CreateDataRow();
            row.Set("a", "1");
            row.Set(1, null);
            row.Set(9, "x");
            row.Set("unknown", "x");
            Assert.AreEqual("1", row.Values.First());
            var viaNonGenericEnumerator = ((System.Collections.IEnumerable)row).GetEnumerator();
            Assert.IsTrue(viaNonGenericEnumerator.MoveNext());
            Assert.AreSame(row, h.CreateDataRow());
            Assert.ThrowsException<InvalidOperationException>(() => h.Insert(0, "z"));
            Assert.ThrowsException<InvalidOperationException>(() => h.Append("z"));
            row.Reset();
            Assert.AreEqual(string.Empty, row.Values.First());
        }

        [TestMethod]
        public void BlockTypeAttribute_Name()
        {
            var a = new BlockTypeAttribute("X");
            Assert.AreEqual("X", a.Name);
            a.Name = "Y";
            Assert.AreEqual("Y", a.Name);
        }

        // ---------------- Labels.Designer ----------------

        [TestMethod]
        public void Labels_AllResourcesInSeveralCultures()
        {
            var labels = typeof(ReportData).Assembly.GetTypes().First(_ => _.FullName == "CastReporting.Reporting.Core.Languages.Labels");
            var props = labels.GetProperties(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                              .Where(_ => _.PropertyType == typeof(string) && _.GetIndexParameters().Length == 0).ToList();
            Assert.IsTrue(props.Count > 100);
            var culture = labels.GetProperty("Culture", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            var manager = labels.GetProperty("ResourceManager", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            var old = culture.GetValue(null);
            try
            {
                foreach (var c in new[] { "en-US", "fr-FR", "zh-Hans", "de-DE", "es-ES", "it-IT" })
                {
                    culture.SetValue(null, new CultureInfo(c));
                    foreach (var p in props)
                    {
                        Assert.IsNotNull(p.GetValue(null), c + " " + p.Name);
                    }
                }
                Assert.IsNotNull(manager.GetValue(null));
                // a second read returns the cached resource manager
                Assert.AreSame(manager.GetValue(null), manager.GetValue(null));
            }
            finally
            {
                culture.SetValue(null, old);
            }
            // the default constructor of the generated class is also part of the file
            var ctor = labels.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault();
            if (ctor != null) Assert.IsNotNull(ctor.Invoke(null));
        }

        // ---------------- UriFixer ----------------

        private static MemoryStream BuildPackage(string relsContent, string otherRelsContent)
        {
            var ms = new MemoryStream();
            using (var za = new ZipArchive(ms, ZipArchiveMode.Create, true))
            {
                AddEntry(za, "word/document.xml", "<doc/>");
                AddEntry(za, "word/_rels/document.xml.rels", relsContent);
                if (otherRelsContent != null) AddEntry(za, "word/_rels/other.xml.rels", otherRelsContent);
            }
            ms.Position = 0;
            return ms;
        }

        private static void AddEntry(ZipArchive za, string name, string content)
        {
            var e = za.CreateEntry(name);
            using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(content);
        }

        private const string Ns = "http://schemas.openxmlformats.org/package/2006/relationships";

        [TestMethod]
        public void UriFixer_FixesInvalidExternalTargetsOnly()
        {
            string rels = "<Relationships xmlns=\"" + Ns + "\">"
                + "<Relationship Id=\"r1\" Type=\"t\" Target=\"http://\" TargetMode=\"External\"/>"
                + "<Relationship Id=\"r2\" Type=\"t\" Target=\"http://valid.example.com/\" TargetMode=\"External\"/>"
                + "<Relationship Id=\"r3\" Type=\"t\" Target=\"media/image1.png\"/>"
                + "<Relationship Id=\"r4\" Type=\"t\" TargetMode=\"External\"/>"
                + "</Relationships>";
            string foreign = "<Relationships xmlns=\"urn:other\"><Relationship Id=\"x\" Target=\"http://\" TargetMode=\"External\"/></Relationships>";
            var ms = BuildPackage(rels, foreign);
            var handled = new List<string>();
            UriFixer.FixInvalidUri(ms, s => { handled.Add(s); return new Uri("http://fixed.example.com/"); });
            Assert.AreEqual(1, handled.Count);
            Assert.AreEqual("http://", handled[0]);
            using (var za = new ZipArchive(new MemoryStream(ms.ToArray()), ZipArchiveMode.Read))
            {
                string content;
                using (var r = new StreamReader(za.GetEntry("word/_rels/document.xml.rels").Open())) content = r.ReadToEnd();
                StringAssert.Contains(content, "http://fixed.example.com/");
                StringAssert.Contains(content, "http://valid.example.com/");
                using (var r = new StreamReader(za.GetEntry("word/_rels/other.xml.rels").Open())) content = r.ReadToEnd();
                StringAssert.Contains(content, "Target=\"http://\"");
            }
        }

        [TestMethod]
        public void UriFixer_IgnoresMalformedXmlAndNothingToFix()
        {
            var ms = BuildPackage("<Relationships xmlns=\"" + Ns + "\"><Relationship Id=\"r1\" Target=\"http://ok.example.com/\" TargetMode=\"External\"/></Relationships>", "<not-xml");
            bool called = false;
            UriFixer.FixInvalidUri(ms, s => { called = true; return new Uri("http://x/"); });
            Assert.IsFalse(called);
        }
    }
}
