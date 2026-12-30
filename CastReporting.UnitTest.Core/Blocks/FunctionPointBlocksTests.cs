using CastReporting.Domain;
using CastReporting.Reporting.Block.Table;
using CastReporting.Reporting.Core.Languages;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.UnitTest.Blocks
{
    [TestClass]
    public class FunctionPointBlocksTests
    {
        [TestInitialize]
        public void Init()
        {
            Reporting.TestUtility.SetCulture("en-US");
        }

        private static Dictionary<string, string> O(params string[] kv) { return BlkData.Opts(kv); }

        // ---------------- IFPUG_FUNCTIONS ----------------

        private static List<IfpugFunction> Ifpug()
        {
            return new List<IfpugFunction>
            {
                new IfpugFunction { ElementType = "Data Function", ObjectName = "O1", ObjectType = "T1", NbOfFPs = "5", FPDetails = "d", ModuleName = "M", Technology = "Java" },
                new IfpugFunction { ElementType = "Transaction", ObjectName = "O2", ObjectType = "T2", NbOfFPs = null, NoOfFPs = "3" },
                new IfpugFunction { ElementType = "Transaction", ObjectName = "O3", ObjectType = "T3", Afps = "2" },
                new IfpugFunction { ElementType = "Transaction", ObjectName = "O4", ObjectType = "T4" },
                new IfpugFunction { ElementType = null, ObjectName = null, ObjectType = "T5", NbOfFPs = "0" }
            };
        }

        [TestMethod]
        public void IfpugFunctions_TypesZeroAndPrevious()
        {
            var block = new IfpugFunctions();
            var expl = new BlkExplorer();
            expl.IfpugFunctions = Ifpug();
            var rd = BlkData.Rd(true, expl);

            var all = block.Content(rd, O());
            Assert.AreEqual(7, all.NbColumns);
            Assert.AreEqual(6, all.NbRows);

            var bogus = block.Content(rd, O("TYPE", "bogus", "HEADER", "NO"));
            Assert.IsFalse(bogus.HasColumnHeaders);
            Assert.AreEqual(5, bogus.NbRows);

            var tf = block.Content(rd, O("TYPE", "TF", "COUNT", "2"));
            Assert.AreEqual(3, tf.NbRows);
            var df = block.Content(rd, O("TYPE", "df"));
            Assert.AreEqual(2, df.NbRows);

            // zero values are removed; the filters of the 3 kinds of number of function points
            var nonZero = block.Content(rd, O("ZERO", "false"));
            Assert.AreEqual(4, nonZero.NbRows);
            var nonZeroTf = block.Content(rd, O("ZERO", "false", "TYPE", "TF"));
            Assert.AreEqual(3, nonZeroTf.NbRows);

            // previous snapshot, with matching and non matching objects
            expl.IfpugFunctions = Ifpug().Take(4).ToList();
            var prev = block.Content(rd, O("PREVIOUS", "true"));
            Assert.AreEqual(8, prev.NbColumns);
            Assert.AreEqual(5, prev.NbRows);

            // previous requested without any previous snapshot
            var rdNoPrev = BlkData.Rd(false, expl);
            var noPrev = block.Content(rdNoPrev, O("PREVIOUS", "true"));
            Assert.AreEqual(8, noPrev.NbColumns);
            Assert.AreEqual(5, noPrev.NbRows);
        }

        [TestMethod]
        public void IfpugFunctions_PreviousWithMissingObjects()
        {
            var block = new IfpugFunctions();
            var expl = new BlkExplorer();
            expl.IfpugFunctions = new List<IfpugFunction>
            {
                new IfpugFunction { ElementType = "Transaction", ObjectName = "O1", ObjectType = "T1", NbOfFPs = "5" }
            };
            var rd = BlkData.Rd(true, expl);
            // the explorer returns the same list for both snapshots: the object is found
            var found = block.Content(rd, O("PREVIOUS", "true"));
            Assert.IsTrue(found.Data.Count(_ => _ == "5") >= 2);
            // not found: nothing in the previous list matches
            var expl2 = new BlkExplorer();
            expl2.IfpugFunc = (h, c) => h.EndsWith("/3")
                ? new List<IfpugFunction> { new IfpugFunction { ElementType = "Transaction", ObjectName = "Other", ObjectType = "Other", NbOfFPs = "1" } }
                : new List<IfpugFunction> { new IfpugFunction { ElementType = "Transaction", ObjectName = "O1", ObjectType = "T1", NbOfFPs = "5" } };
            var rd2 = BlkData.Rd(true, expl2);
            var notFound = block.Content(rd2, O("PREVIOUS", "true"));
            Assert.IsTrue(notFound.Data.Contains(" "));
        }

        [TestMethod]
        public void IfpugFunctions_NoItem()
        {
            var block = new IfpugFunctions();
            var rd = BlkData.Rd();
            var none = block.Content(rd, O());
            Assert.IsTrue(none.Data.Contains(Labels.NoItem));
            ((BlkExplorer)rd.SnapshotExplorer).IfpugFunctions = null;
            Assert.IsTrue(block.Content(rd, O("ZERO", "false")).Data.Contains(Labels.NoItem));
        }

        // ---------------- AEFP_LIST ----------------

        private static List<OmgFunction> Omg()
        {
            return new List<OmgFunction>
            {
                new OmgFunction { ElementType = "Data Function Added", FunctionName = "F1", ObjectName = "O1", ObjectType = "T1", Technology = "Java", ModuleName = "M1", Aeps = "4", ComplexityFactor = "1.5", UpdatedArtifacts = "2" },
                new OmgFunction { ElementType = "Transactional Modified", FunctionName = "F2", ObjectName = "O2", ObjectType = "T2", NoOfFPs = "3" },
                new OmgFunction { ElementType = "Transactional Deleted", FunctionName = "F3", ObjectName = "O3", ObjectType = "T3", Aeps = "0" },
                new OmgFunction { ElementType = "Transactional Added", FunctionName = "F4", ObjectName = "O4", ObjectType = "T4" },
                new OmgFunction { ElementType = "Other", FunctionName = null, ObjectName = "O5", ObjectType = "T5", Aeps = "1", NoOfFPs = "0" }
            };
        }

        [TestMethod]
        public void AefpList_TypesStatusZeroAndPrevious()
        {
            var block = new AEFPList();
            var expl = new BlkExplorer { OmgFunctionsEvolutions = Omg() };
            var rd = BlkData.Rd(true, expl);

            var all = block.Content(rd, O());
            Assert.AreEqual(10, all.NbColumns);
            Assert.AreEqual(6, all.NbRows);

            Assert.AreEqual(9, block.Content(rd, O("TYPE", "DF")).NbColumns);
            Assert.AreEqual(9, block.Content(rd, O("TYPE", "tf")).NbColumns);
            Assert.AreEqual(10, block.Content(rd, O("TYPE", "bogus")).NbColumns);
            foreach (var status in new[] { "added", "deleted", "modified", "bogus" })
            {
                var t = block.Content(rd, O("STATUS", status));
                Assert.IsTrue(t.NbRows >= 1, status);
            }
            Assert.AreEqual(2, block.Content(rd, O("STATUS", "added", "TYPE", "DF")).NbRows);

            var nonZero = block.Content(rd, O("ZERO", "false"));
            Assert.AreEqual(3, nonZero.NbRows);

            var limited = block.Content(rd, O("COUNT", "2"));
            Assert.AreEqual(3, limited.NbRows);
            var unlimited = block.Content(rd, O("COUNT", "0"));
            Assert.AreEqual(6, unlimited.NbRows);

            var prev = block.Content(rd, O("PREVIOUS", "true"));
            Assert.AreEqual(11, prev.NbColumns);
            // previous snapshot requested but unknown
            var rdNoPrev = BlkData.Rd(false, expl);
            var noPrev = block.Content(rdNoPrev, O("PREVIOUS", "true"));
            Assert.AreEqual(11, noPrev.NbColumns);
            Assert.AreEqual(6, noPrev.NbRows);
        }

        [TestMethod]
        public void AefpList_PreviousNotFoundNoItemAndOldServer()
        {
            var block = new AEFPList();
            var expl = new BlkExplorer();
            expl.OmgEvolFunc = (h, c) => h.EndsWith("/3")
                ? new List<OmgFunction> { new OmgFunction { ObjectName = "Other", ObjectType = "Other", Aeps = "1" } }
                : new List<OmgFunction> { new OmgFunction { ElementType = "Transactional Added", FunctionName = "F", ObjectName = "O", ObjectType = "T", Aeps = "2" } };
            var rd = BlkData.Rd(true, expl);
            var t = block.Content(rd, O("PREVIOUS", "true"));
            Assert.IsTrue(t.Data.Contains(" "));

            var empty = BlkData.Rd();
            var none = block.Content(empty, O("PREVIOUS", "true"));
            Assert.IsTrue(none.Data.Contains(Labels.NoItem));
            var noneWithType = block.Content(empty, O("TYPE", "DF"));
            Assert.IsTrue(noneWithType.Data.Contains(Labels.NoItem));

            empty.ServerVersion = "1.0.0-1";
            var old = block.Content(empty, O());
            Assert.IsTrue(old.Data.Contains(Labels.NoData));
            var oldType = block.Content(empty, O("TYPE", "DF"));
            Assert.AreEqual(9, oldType.NbColumns);
        }

        // ---------------- AETP_LIST ----------------

        [TestMethod]
        public void AetpList_FormatsAndNoItem()
        {
            var block = new AETPList();
            var expl = new BlkExplorer();
            expl.OmgFunctionsTechnical = new List<OmgFunctionTechnical>
            {
                new OmgFunctionTechnical { ObjectName = "O1", ObjectFullName = "Full1", ObjectType = "T", ObjectStatus = "added", EffortComplexity = "1.234", EquivalenceRatio = "abc", AepCount = "12" },
                new OmgFunctionTechnical { }
            };
            var rd = BlkData.Rd(true, expl);
            var t = block.Content(rd, O("FORMAT", "N1"));
            Assert.AreEqual(7, t.NbColumns);
            Assert.AreEqual(3, t.NbRows);
            Assert.IsTrue(t.Data.Contains("1.2"));
            Assert.IsTrue(t.Data.Contains("abc"));
            Assert.IsTrue(t.Data.Contains("12.0"));

            expl.OmgFunctionsTechnical = new List<OmgFunctionTechnical>();
            Assert.IsTrue(block.Content(rd, O()).Data.Contains(Labels.NoItem));
            expl.OmgFunctionsTechnical = null;
            Assert.IsTrue(block.Content(rd, O()).Data.Contains(Labels.NoItem));

            rd.ServerVersion = "1.0.0-1";
            Assert.IsTrue(block.Content(rd, O()).Data.Contains(Labels.NoData));
        }

    }
}
