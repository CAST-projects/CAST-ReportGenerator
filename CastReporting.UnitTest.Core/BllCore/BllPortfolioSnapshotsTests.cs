using CastReporting.BLL;
using CastReporting.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;
using System.Net;

namespace CastReporting.UnitTest.BllCore
{
    [TestClass]
    public class BllPortfolioSnapshotsTests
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

        private static PortfolioSnapshotsBLL Bll(WSConnection c, params Snapshot[] s) { return new PortfolioSnapshotsBLL(c, s); }

        private void ScriptQualityIndicators()
        {
            _repo.Returns("GetResultsQualityIndicators", new[]
            {
                BllData.Res(null, BllData.AppRes("business-criteria", 60011), BllData.AppRes("technical-criteria", 61000),
                                  BllData.AppRes("quality-rules", 7000), BllData.AppRes("quality-distributions", 65501),
                                  BllData.AppRes("quality-measures", 8000)),
                new Result { ApplicationResults = null }
            });
            _repo.Returns("GetRulesViolations", new[] { BllData.Res(null, BllData.AppRes("quality-rules", 1), BllData.AppRes("quality-rules", 2)) });
        }

        [TestMethod]
        public void SetQualityIndicators_SplitsResultsByTypeAndAddsViolations()
        {
            ScriptQualityIndicators();
            var s = BllData.Snap("S/1");
            using (var bll = Bll(_cnx, s))
                Assert.AreEqual(0, bll.SetQualityIndicators().Count);
            Assert.AreEqual(1, s.BusinessCriteriaResults.Count());
            Assert.AreEqual(1, s.TechnicalCriteriaResults.Count());
            Assert.AreEqual(1, s.QualityRulesResults.Count());
            Assert.AreEqual(1, s.QualityDistributionsResults.Count());
            Assert.AreEqual(1, s.QualityMeasuresResults.Count());
            Assert.AreEqual(2, s.BusinessCriteriaResults.First().CriticalRulesViolation.Count());
            Assert.AreEqual(2, s.BusinessCriteriaResults.First().NonCriticalRulesViolation.Count());
            Assert.AreEqual(2, s.TechnicalCriteriaResults.First().RulesViolation.Count());
        }

        [TestMethod]
        public void SetQualityIndicators_NullViolationResults_GiveNullLists()
        {
            ScriptQualityIndicators();
            _repo.Returns("GetRulesViolations", null);
            var s = BllData.Snap("S/1");
            using (var bll = Bll(_cnx, s)) bll.SetQualityIndicators();
            Assert.IsNull(s.BusinessCriteriaResults.First().CriticalRulesViolation);
            Assert.IsNull(s.TechnicalCriteriaResults.First().RulesViolation);
        }

        [TestMethod]
        public void SetQualityIndicators_NoSnapshots_Empty()
        {
            using (var bll = Bll(_cnx)) Assert.AreEqual(0, bll.SetQualityIndicators().Count);
        }

        [TestMethod]
        public void SetQualityIndicators_WebException_ReportsSnapshotAndRuleViolationFailures()
        {
            // pre-set criteria so that the violation steps have something to iterate on
            var s = BllData.Snap("S/1");
            s.BusinessCriteriaResults = new[] { BllData.AppRes("business-criteria", 1) };
            s.TechnicalCriteriaResults = new[] { BllData.AppRes("technical-criteria", 2) };
            _repo.Throws("GetResultsQualityIndicators", new WebException("qi"));
            _repo.Throws("GetRulesViolations", new WebException("viol"));
            using (var bll = Bll(_cnx, s))
            {
                var ignored = bll.SetQualityIndicators();
                // 1 (indicators) + 1 (cc) + 1 (nc) + 1 (technical)
                Assert.AreEqual(4, ignored.Count);
                Assert.IsTrue(ignored.All(h => h == "S/1"));
            }
        }

        [TestMethod]
        public void SetQualityIndicators_WebExceptionWithoutPreviousResults_DoesNotThrow()
        {
            var s = BllData.Snap("S/1");
            _repo.Throws("GetResultsQualityIndicators", new WebException("qi"));
            using (var bll = Bll(_cnx, s))
            {
                var ignored = bll.SetQualityIndicators();
                CollectionAssert.Contains(ignored, "S/1");
            }
            Assert.IsNotNull(s.BusinessCriteriaResults);
            Assert.IsNotNull(s.TechnicalCriteriaResults);
        }

        [TestMethod]
        public void SetModules_FillsAndIgnoresOnWebException()
        {
            var ok = BllData.Snap("S/ok");
            var ko = BllData.Snap("S/ko");
            var modules = new List<CastReporting.Domain.Module>();
            _repo.On("GetModules", a => { if ((string)a[0] == "S/ko") throw new WebException("x"); return modules; });
            using (var bll = Bll(_cnx, ok, ko))
                CollectionAssert.AreEqual(new[] { "S/ko" }, bll.SetModules().ToArray());
            Assert.AreSame(modules, ok.Modules);
            Assert.IsNull(ko.Modules);
        }

        [TestMethod]
        public void SetModules_NoSnapshots_Empty()
        {
            using (var bll = Bll(_cnx)) Assert.AreEqual(0, bll.SetModules().Count);
        }

        [TestMethod]
        public void SetSizingMeasure_VersionDependentListAndIgnore()
        {
            var recent = BllData.Snap("S/new", "8.3.10");
            var old = BllData.Snap("S/old", "7.3.0");
            var ko = BllData.Snap("S/ko", "8.3.10");
            _repo.On("GetResultsSizingMeasures", a =>
            {
                if ((string)a[0] == "S/ko") throw new WebException("x");
                return new[] { BllData.Res(null, BllData.AppRes("technical-size-measures", 1)) };
            });
            using (var bll = Bll(_cnx, recent, old, ko))
                CollectionAssert.AreEqual(new[] { "S/ko" }, bll.SetSizingMeasure().ToArray());
            var calls = _repo.Calls.ToDictionary(c => (string)c.Value[0], c => (string)c.Value[1]);
            Assert.IsTrue(calls["S/new"].EndsWith(",violation-statistics"));
            Assert.IsFalse(calls["S/old"].EndsWith(",violation-statistics"));
            Assert.AreEqual(1, recent.SizingMeasuresResults.Count());
            Assert.AreEqual(1, old.SizingMeasuresResults.Count());
        }

        [TestMethod]
        public void SetSizingMeasure_NoSnapshots_Empty()
        {
            using (var bll = Bll(_cnx)) Assert.AreEqual(0, bll.SetSizingMeasure().Count);
        }

        [TestMethod]
        public void SetConfigurationBusinessCriterias_LoadsFullCriteria()
        {
            var ok = BllData.Snap("DOM/applications/1/snapshots/5");
            var ko = BllData.Snap("DOM/applications/1/snapshots/6");
            var partial = new[] { new QIBusinessCriteria { HRef = "bc/1" }, new QIBusinessCriteria { HRef = "bc/2" } };
            _repo.On("GetConfBusinessCriteriaBySnapshot", a => { if ((long)a[1] == 6) throw new WebException("x"); return partial; });
            _repo.On("GetConfBusinessCriteria", a => new QIBusinessCriteria { HRef = (string)a[0], Name = "full " + a[0] });
            using (var bll = Bll(_cnx, ok, ko))
                CollectionAssert.AreEqual(new[] { ko.Href }, bll.SetConfigurationBusinessCriterias().ToArray());
            CollectionAssert.AreEqual(new[] { "full bc/1", "full bc/2" }, ok.QIBusinessCriterias.Select(q => q.Name).ToArray());
        }

        [TestMethod]
        public void SetConfigurationBusinessCriterias_NoSnapshots_Empty()
        {
            using (var bll = Bll(_cnx)) Assert.AreEqual(0, bll.SetConfigurationBusinessCriterias().Count);
        }

        [TestMethod]
        public void SetComplexity_AggregatesAllDistributions()
        {
            var s = BllData.Snap("S/1");
            int distributions = System.Enum.GetValues(typeof(Constants.QualityDistribution)).Length;
            int n = 0;
            _repo.On("GetComplexityIndicators", a =>
            {
                n++;
                if (n == 1) return null; // null result is skipped
                return new[] { BllData.Res(null, BllData.AppRes("quality-distributions", n)) };
            });
            using (var bll = Bll(_cnx, s)) Assert.AreEqual(0, bll.SetComplexity().Count);
            Assert.AreEqual(distributions, _repo.CountOf("GetComplexityIndicators"));
            Assert.AreEqual(distributions - 1, s.CostComplexityResults.Count());
        }

        [TestMethod]
        public void SetComplexity_WebException_IgnoresSnapshot()
        {
            var s = BllData.Snap("S/1");
            _repo.Throws("GetComplexityIndicators", new WebException("x"));
            using (var bll = Bll(_cnx, s))
                CollectionAssert.AreEqual(new[] { "S/1" }, bll.SetComplexity().ToArray());
        }

        [TestMethod]
        public void SetComplexity_NoSnapshots_Empty()
        {
            using (var bll = Bll(_cnx)) Assert.AreEqual(0, bll.SetComplexity().Count);
        }

        [TestMethod]
        public void BuildSnapshotResult_RunsEveryStep()
        {
            ScriptQualityIndicators();
            var s = BllData.Snap("DOM/applications/1/snapshots/5");
            _repo.Returns("GetModules", new List<CastReporting.Domain.Module>())
                 .Returns("GetResultsSizingMeasures", new[] { BllData.Res(null, BllData.AppRes("technical-size-measures", 1)) })
                 .Returns("GetConfBusinessCriteriaBySnapshot", new[] { new QIBusinessCriteria { HRef = "bc/1" } })
                 .Returns("GetConfBusinessCriteria", new QIBusinessCriteria { HRef = "bc/1" })
                 .Returns("GetComplexityIndicators", new Result[0]);
            var ignored = PortfolioSnapshotsBLL.BuildSnapshotResult(_cnx, new[] { s }, true);
            Assert.AreEqual(0, ignored.Length);
            Assert.IsNotNull(s.Modules);
            Assert.IsNotNull(s.BusinessCriteriaResults);
            Assert.IsNotNull(s.SizingMeasuresResults);
            Assert.IsNotNull(s.QIBusinessCriterias);
            Assert.IsNotNull(s.CostComplexityResults);
        }
    }
}
