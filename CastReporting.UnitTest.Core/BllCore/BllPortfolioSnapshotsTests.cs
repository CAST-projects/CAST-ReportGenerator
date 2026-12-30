using CastReporting.BLL;
using CastReporting.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;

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

        // ---------------------------------------------------------------- parallel loading

        private static Snapshot[] Snaps(int count)
        {
            return Enumerable.Range(1, count).Select(i => BllData.Snap("DOM/applications/1/snapshots/" + i)).ToArray();
        }

        [TestMethod]
        public void SetModules_RequestsAreSentInParallel_WithinTheLimit()
        {
            int running = 0, maximum = 0;
            object sync = new object();
            _repo.On("GetModules", a =>
            {
                lock (sync) maximum = Math.Max(maximum, ++running);
                Thread.Sleep(30);
                lock (sync) running--;
                return new List<CastReporting.Domain.Module> { new CastReporting.Domain.Module { Name = (string)a[0] } };
            });
            var snaps = Snaps(12);
            int limit = BaseBLL.ParallelRequests;
            BaseBLL.ParallelRequests = 3;
            try
            {
                using (var bll = Bll(_cnx, snaps)) Assert.AreEqual(0, bll.SetModules().Count);
            }
            finally
            {
                BaseBLL.ParallelRequests = limit;
            }
            Assert.IsTrue(maximum > 1 && maximum <= 3, "requests running at the same time: " + maximum);
            Assert.IsTrue(snaps.All(s => s.Modules.Single().Name == s.Href), "each snapshot gets its own answer");
        }

        [TestMethod]
        public void SetModules_IgnoredSnapshotsAreListedInTheirOrder()
        {
            _repo.On("GetModules", a =>
            {
                string href = (string)a[0];
                if (href.EndsWith("/2")) { Thread.Sleep(50); throw new WebException("slow"); }
                if (href.EndsWith("/5")) throw new WebException("fast");
                return new List<CastReporting.Domain.Module>();
            });
            var snaps = Snaps(6);
            using (var bll = Bll(_cnx, snaps))
                CollectionAssert.AreEqual(new[] { snaps[1].Href, snaps[4].Href }, bll.SetModules().ToArray());
        }

        [TestMethod]
        public void SetModules_OtherExceptionsAreNotWrapped()
        {
            _repo.Throws("GetModules", new InvalidOperationException("unexpected"));
            using (var bll = Bll(_cnx, Snaps(3)))
                Assert.ThrowsException<InvalidOperationException>(() => bll.SetModules());
        }

        [TestMethod]
        public void SetQualityIndicators_AFailedViolationRequestDoesNotStopTheOthers()
        {
            // new objects for each snapshot: the violations are stored on them
            _repo.On("GetResultsQualityIndicators", a => new[] { BllData.Res(null, BllData.AppRes("business-criteria", 60011)) });
            var snaps = Snaps(2);
            _repo.On("GetRulesViolations", a =>
            {
                if ((string)a[0] == snaps[0].Href && (string)a[1] == "cc") throw new WebException("x");
                return new[] { BllData.Res(null, BllData.AppRes("quality-rules", 1)) };
            });
            using (var bll = Bll(_cnx, snaps))
                CollectionAssert.AreEqual(new[] { snaps[0].Href }, bll.SetQualityIndicators().ToArray());
            Assert.IsNull(snaps[0].BusinessCriteriaResults.Single().CriticalRulesViolation);
            Assert.IsNotNull(snaps[0].BusinessCriteriaResults.Single().NonCriticalRulesViolation);
            Assert.IsNotNull(snaps[1].BusinessCriteriaResults.Single().CriticalRulesViolation);
        }

        [TestMethod]
        public void SetConfigurationBusinessCriterias_AFailedDetailKeepsTheListOfItsSnapshotOnly()
        {
            var snaps = Snaps(2);
            _repo.On("GetConfBusinessCriteriaBySnapshot", a => new[] { new QIBusinessCriteria { HRef = a[1] + "/a" }, new QIBusinessCriteria { HRef = a[1] + "/b" } });
            _repo.On("GetConfBusinessCriteria", a =>
            {
                if ((string)a[0] == "1/b") throw new WebException("x");
                return new QIBusinessCriteria { HRef = (string)a[0], Name = "full " + a[0] };
            });
            using (var bll = Bll(_cnx, snaps))
                CollectionAssert.AreEqual(new[] { snaps[0].Href }, bll.SetConfigurationBusinessCriterias().ToArray());
            Assert.IsTrue(snaps[0].QIBusinessCriterias.All(q => q.Name == null), "no partial detail");
            CollectionAssert.AreEqual(new[] { "full 2/a", "full 2/b" }, snaps[1].QIBusinessCriterias.Select(q => q.Name).ToArray());
        }

        [TestMethod]
        public void SetComplexity_ResultsKeepTheOrderOfTheDistributions()
        {
            var values = (int[])Enum.GetValues(typeof(Constants.QualityDistribution));
            // the first distributions are the slowest to answer
            _repo.On("GetComplexityIndicators", a =>
            {
                int position = Array.IndexOf(values, int.Parse((string)a[1]));
                Thread.Sleep((values.Length - position) * 5);
                return new[] { BllData.Res(null, BllData.AppRes("quality-distributions", position)) };
            });
            var snap = BllData.Snap("S/1");
            using (var bll = Bll(_cnx, snap)) bll.SetComplexity();
            CollectionAssert.AreEqual(Enumerable.Range(0, values.Length).ToArray(), snap.CostComplexityResults.Select(r => r.Reference.Key).ToArray());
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
