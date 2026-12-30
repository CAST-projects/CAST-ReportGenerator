using CastReporting.Domain;
using CastReporting.Reporting.Builder.BlockProcessing;
using CastReporting.Reporting.Block.Graph;
using CastReporting.Reporting.Block.Table;
using CastReporting.Reporting.Block.Text;
using CastReporting.Reporting.Core.Languages;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.UnitTest.Blocks
{
    [TestClass]
    public class GraphTextBlocksTests
    {
        [TestInitialize]
        public void Init()
        {
            Reporting.TestUtility.SetCulture("en-US");
        }

        private static Dictionary<string, string> O(params string[] kv) { return BlkData.Opts(kv); }

        private static ReportData RdPortfolio(bool withBrokenApp)
        {
            var rd = BlkData.Rd(true);
            var apps = new List<Application>();
            for (int i = 0; i < 2; i++)
            {
                var s = BlkData.Snap(30 + i, "S" + i, "V" + i, 5 + i);
                apps.Add(new Application { Name = "App" + i, Href = "AED/applications/" + (30 + i), Snapshots = new List<Snapshot> { s }, Technologies = BlkData.Technos });
            }
            if (withBrokenApp) apps.Add(new Application { Name = "Broken", Href = "AED/applications/99", Snapshots = new List<Snapshot>() });
            rd.Applications = apps.ToArray();
            rd.Snapshots = apps.Where(_ => _.Snapshots.Count() > 0).Select(_ => _.Snapshots.First()).ToArray();
            return rd;
        }

        [TestMethod]
        public void PortfolioTextBlocks_WithBrokenApplicationAndWithoutApplications()
        {
            var rd = RdPortfolio(true);
            var blocks = new TextBlock[] { new OmgTechDebtVsafpPortfolio(), new OmgTechDebtVsKlocPortfolio(), new TechDebtVsafpPortfolio(), new TechDebtVslocPortfolio(), new PortfolioCriticalViolations() };
            foreach (var b in blocks)
            {
                Assert.IsNotNull(b.Content(rd, O()), b.GetType().Name);
                Assert.IsNotNull(b.Content(rd, O("ID", "ISO", "BCID", "60014")), b.GetType().Name);
            }
            var rd2 = RdPortfolio(false);
            foreach (var b in blocks) Assert.IsNotNull(b.Content(rd2, O()));
            rd.Applications = null;
            foreach (var b in blocks) Assert.AreEqual(CastReporting.Domain.Constants.No_Value, b.Content(rd, O()), b.GetType().Name);
        }

        [TestMethod]
        public void PortfolioBarChart_WithBrokenApplication()
        {
            var block = new PortfolioBarChart();
            var rd = RdPortfolio(true);
            var t = block.Content(rd, O("METRIC", "60017"));
            Assert.IsTrue(t.Data.Contains("App0"));
            Assert.IsFalse(t.Data.Contains("Broken"));
        }

        [TestMethod]
        public void PortfolioMetricsReleasePerformance_Branches()
        {
            var block = new PortfolioMetricsReleasePerformance();
            var rd = RdPortfolio(false);
            Assert.IsTrue(block.Content(rd, O("ID", "60017|60014", "TARGETS", "0")).Data.Contains("No target selected. Please review configuration"));
            Assert.IsTrue(block.Content(rd, O("ID", "60017", "TARGETS", "3", "SLA", "1")).Data.Contains("Bad SLA configuration"));
            Assert.IsNotNull(block.Content(rd, O("ID", "60017|60014", "TARGETS", "3", "SLA", "5|20")));
            Assert.IsNotNull(block.Content(rd, O("ID", "60017|60014", "TARGETS", "3|0", "SLA", "5|20")));
            // metric without any result is skipped
            Assert.IsNotNull(block.Content(rd, O("ID", "99999", "TARGETS", "3", "SLA", "5|20")));
            rd.Applications = null;
            Assert.AreEqual(1, block.Content(rd, O("ID", "60017", "TARGETS", "3", "SLA", "5|20")).NbRows);
        }

        [TestMethod]
        public void TcImprovementOpportunity_MissingPar()
        {
            var block = new TCImprovementOpportunity();
            var rd = BlkData.Rd();
            Assert.ThrowsException<System.ArgumentException>(() => block.Content(rd, O()));
            Assert.IsNotNull(block.Content(rd, O("PAR", "60017", "COMPLIANCE", "true", "COUNT", "2")));
        }

        [TestMethod]
        public void TrendMetricId_SingleSnapshotAndBackgroundFacts()
        {
            var block = new TrendMetricId();
            var rd = BlkData.Rd();
            rd.Application.Snapshots = new List<Snapshot> { rd.CurrentSnapshot };
            var t = block.Content(rd, O("QID", "60017|60017", "SID", "10151"));
            Assert.IsTrue(t.NbRows >= 2);
            var t2 = block.Content(rd, O("QID", "60017", "COMPLIANCE", "true"));
            Assert.IsNotNull(t2);
            var t3 = block.Content(rd, O("QID", "60017", "BID", "1234"));
            Assert.IsNotNull(t3);
        }

        [TestMethod]
        public void RadarBlocks_PreviousSnapshotFromApplicationList()
        {
            var rd = BlkData.Rd(true);
            var older = BlkData.Snap(1, "Old", "V1", 3, 100);
            rd.Application.Snapshots = new List<Snapshot> { older };
            rd.PreviousSnapshot = null;
            foreach (var b in new GraphBlock[] { new RadarCompliance2LastSnapshots(), new RadarHealthFactor2LastSnapshots() })
            {
                var withOlder = b.Content(rd, O());
                Assert.AreEqual(3, withOlder.NbColumns, b.GetType().Name);
            }
        }

        [TestMethod]
        public void SimpleTextBlocks_Branches()
        {
            var rd = BlkData.Rd();
            var tv = new TotalViolations();
            Assert.AreEqual(CastReporting.Domain.Constants.No_Value, tv.Content(rd, O("ID", "abc")));
            Assert.AreEqual(CastReporting.Domain.Constants.No_Value, tv.Content(BlkData.Rd(false), O("ID", "60017", "SNAPSHOT", "PREVIOUS")));
            Assert.IsNotNull(tv.Content(rd, O("ID", "60017", "SNAPSHOT", "PREVIOUS", "CRITICAL", "true")));
            Assert.IsNotNull(tv.Content(rd, O("ID", "99999")));
            Assert.IsNotNull(tv.Content(rd, O("ID", "60017", "CRITICAL", "true")));
            Assert.IsFalse(string.IsNullOrEmpty(new RepGenVersion().Content(rd, O())));
            var omg = new OMGTechnicalDebtMetric();
            Assert.AreEqual(CastReporting.Domain.Constants.No_Value, omg.Content(BlkData.Rd(false), O("SNAPSHOT", "PREVIOUS")));
            Assert.AreEqual(CastReporting.Domain.Constants.No_Value, omg.Content(rd, O("ID", "UNKNOWN")));
            Assert.IsNotNull(omg.Content(rd, O()));
        }

        [TestMethod]
        public void MetricEvolution_Branches()
        {
            var block = new MetricEvolution();
            var rd = BlkData.Rd();
            Assert.AreEqual(CastReporting.Domain.Constants.No_Value, block.Content(BlkData.Rd(false), O()));
            Assert.AreEqual(Labels.NoData, block.Content(rd, O("ID", "99999")));
            Assert.IsNotNull(block.Content(rd, O("ID", "60017", "FORMAT", "ABSOLUTE")));
            Assert.IsNotNull(block.Content(rd, O("ID", "60017", "MODULE", "M1", "TECHNO", "Java", "COMPLIANCE", "true")));
            // expression whose parameter does not exist in one of the snapshots: no data
            Assert.AreEqual(Labels.NoData, block.Content(rd, O("PARAMS", "QR a", "a", "99999", "EXPR", "a+1")));
        }
    }
}
