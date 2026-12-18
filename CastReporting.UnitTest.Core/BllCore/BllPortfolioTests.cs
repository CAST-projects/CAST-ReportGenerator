using CastReporting.BLL;
using CastReporting.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;
using System.Net;

namespace CastReporting.UnitTest.BllCore
{
    [TestClass]
    public class BllPortfolioTests
    {
        private WSConnection _cnx;
        private BllFakeRepository _repo;

        [TestInitialize]
        public void Init()
        {
            BllHarness.Reset();
            _cnx = BllHarness.NewConnection();
            _repo = BllHarness.Install(_cnx);
        }

        [TestCleanup]
        public void Clean() { BllHarness.Reset(); }

        private static Application[] Apps(string v1 = "8.3.10", string v2 = "7.3.0")
        {
            var a1 = BllData.App("D/applications/1", "app1", v1); a1.AdgVersion = v1;
            var a2 = BllData.App("D/applications/2", "app2", v2); a2.AdgVersion = v2;
            return new[] { a1, a2 };
        }

        [TestMethod]
        public void SetSnapshots_FillsEachApplication()
        {
            var apps = Apps();
            var snaps = new[] { BllData.Snap("S/1") };
            _repo.Returns("GetSnapshotsByApplication", snaps).Returns("GetSystemsByApplication", new List<CastReporting.Domain.System>());
            using (var bll = new PortfolioBLL(_cnx, apps)) Assert.AreEqual(0, bll.SetSnapshots().Count);
            Assert.IsTrue(apps.All(a => a.Snapshots == snaps && a.Systems != null));
        }

        [TestMethod]
        public void SetSnapshots_NoApplications_DoesNothing()
        {
            using (var bll = new PortfolioBLL(_cnx, new Application[0])) Assert.AreEqual(0, bll.SetSnapshots().Count);
            Assert.AreEqual(0, _repo.Calls.Count);
        }

        [TestMethod]
        public void SetSnapshots_WebException_IgnoresApplication()
        {
            var apps = Apps();
            _repo.On("GetSnapshotsByApplication", a => { if ((string)a[0] == "D/applications/1") throw new WebException("x"); return new Snapshot[0]; });
            using (var bll = new PortfolioBLL(_cnx, apps))
                CollectionAssert.AreEqual(new[] { "app1" }, bll.SetSnapshots().ToArray());
        }

        [TestMethod]
        public void SetQualityIndicators_MapsResultsToSnapshots()
        {
            var apps = Apps();
            var s1 = BllData.Snap("S/1");
            apps[0].Snapshots = new[] { s1 };
            apps[1].Snapshots = null; // skipped in the mapping step
            var ar = BllData.AppRes("business-criteria", 1);
            _repo.On("GetResultsQualityIndicators", a => (string)a[0] == "D/applications/1" ? new[] { BllData.Res(s1, ar) } : null);
            using (var bll = new PortfolioBLL(_cnx, apps)) Assert.AreEqual(0, bll.SetQualityIndicators().Count);
            Assert.AreSame(ar, s1.BusinessCriteriaResults.Single());
            Assert.IsNull(apps[1].BusinessCriteriaResults);
        }

        [TestMethod]
        public void SetQualityIndicators_WebException_IgnoresApplication()
        {
            var apps = Apps();
            _repo.On("GetResultsQualityIndicators", a => { if ((string)a[0] == "D/applications/2") throw new WebException("x"); return null; });
            using (var bll = new PortfolioBLL(_cnx, apps))
                CollectionAssert.AreEqual(new[] { "app2" }, bll.SetQualityIndicators().ToArray());
        }

        [TestMethod]
        public void SetQualityIndicators_NoApplications_Empty()
        {
            using (var bll = new PortfolioBLL(_cnx, new Application[0])) Assert.AreEqual(0, bll.SetQualityIndicators().Count);
        }

        [TestMethod]
        public void SetSizingMeasure_UsesVersionDependentMeasureList()
        {
            var apps = Apps();
            var s1 = BllData.Snap("S/1");
            apps[0].Snapshots = new[] { s1 };
            apps[1].Snapshots = null;
            _repo.On("GetResultsSizingMeasures", a => new[] { BllData.Res(s1, BllData.AppRes("technical-size-measures", 1)) });
            using (var bll = new PortfolioBLL(_cnx, apps)) Assert.AreEqual(0, bll.SetSizingMeasure().Count);
            var lists = _repo.Calls.Select(c => (string)c.Value[1]).ToList();
            Assert.IsTrue(lists[0].EndsWith(",violation-statistics"));
            Assert.IsFalse(lists[1].EndsWith(",violation-statistics"));
            Assert.IsNotNull(s1.SizingMeasuresResults);
        }

        [TestMethod]
        public void SetSizingMeasure_WebException_RetriesWithLegacyList_ThenIgnores()
        {
            var apps = Apps("8.3.10", "8.3.10");
            int n = 0;
            _repo.On("GetResultsSizingMeasures", a =>
            {
                n++;
                // app1: first call fails, retry succeeds. app2: both calls fail -> ignored.
                if ((string)a[0] == "D/applications/1" && n == 1) throw new WebException("1");
                if ((string)a[0] == "D/applications/2") throw new WebException("2");
                return null;
            });
            using (var bll = new PortfolioBLL(_cnx, apps))
                CollectionAssert.AreEqual(new[] { "app2" }, bll.SetSizingMeasure().ToArray());
            Assert.AreEqual(4, _repo.CountOf("GetResultsSizingMeasures"));
        }

        [TestMethod]
        public void SetSizingMeasure_NoApplications_Empty()
        {
            using (var bll = new PortfolioBLL(_cnx, new Application[0])) Assert.AreEqual(0, bll.SetSizingMeasure().Count);
        }

        private static IEnumerable<Snapshot> ThrowingSnapshots()
        {
            throw new WebException("lazy failure");
#pragma warning disable CS0162
            yield break;
#pragma warning restore CS0162
        }

        [TestMethod]
        public void SetQualityIndicators_FailureWhileMappingSnapshots_IgnoresApplication()
        {
            var apps = Apps();
            apps[0].Snapshots = ThrowingSnapshots();
            _repo.Returns("GetResultsQualityIndicators", new[] { BllData.Res(BllData.Snap("S/1"), BllData.AppRes("business-criteria", 1)) });
            using (var bll = new PortfolioBLL(_cnx, apps))
                CollectionAssert.AreEqual(new[] { "app1" }, bll.SetQualityIndicators().ToArray());
        }

        [TestMethod]
        public void SetSizingMeasure_FailureWhileMappingSnapshots_IgnoresApplication()
        {
            var apps = Apps();
            apps[1].Snapshots = ThrowingSnapshots();
            _repo.Returns("GetResultsSizingMeasures", new[] { BllData.Res(BllData.Snap("S/1"), BllData.AppRes("technical-size-measures", 1)) });
            using (var bll = new PortfolioBLL(_cnx, apps))
                CollectionAssert.AreEqual(new[] { "app2" }, bll.SetSizingMeasure().ToArray());
        }

        [TestMethod]
        public void BuildPortfolioResult_AggregatesIgnoredApps()
        {
            var apps = Apps();
            var s1 = BllData.Snap("S/1");
            _repo.On("GetSnapshotsByApplication", a => { if ((string)a[0] == "D/applications/2") throw new WebException("x"); return new[] { s1 }; });
            _repo.Returns("GetResultsQualityIndicators", new[] { BllData.Res(s1, BllData.AppRes("business-criteria", 1)) });
            _repo.Returns("GetResultsSizingMeasures", new[] { BllData.Res(s1, BllData.AppRes("technical-size-measures", 1)) });
            var ignored = PortfolioBLL.BuildPortfolioResult(_cnx, apps);
            CollectionAssert.AreEqual(new[] { "app2" }, ignored);
            Assert.IsNotNull(s1.BusinessCriteriaResults);
        }
    }
}
