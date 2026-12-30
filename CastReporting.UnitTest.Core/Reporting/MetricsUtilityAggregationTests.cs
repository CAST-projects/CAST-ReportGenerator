using CastReporting.BLL.Computing.DTO;
using CastReporting.Domain;
using CastReporting.Domain.Interfaces;
using CastReporting.Reporting.Helper;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.UnitTest.Reporting
{
    [TestClass]
    public class MetricsUtilityAggregationTests
    {
        private class FakeRuleExplorer : IRuleExplorer
        {
            public List<RuleDetails> Rules = new List<RuleDetails>();
            public List<Contributor> Contributors = new List<Contributor>();

            public IEnumerable<RuleDetails> GetRulesDetails(string domain, int businessCriteria, long snapshotId) { return Rules; }
            public IEnumerable<Contributor> GetCriteriaContributors(string domain, string technicalCriteria, long snapshotHRef) { return Contributors; }
            public void PrefetchRules(string domain, IEnumerable<string> ruleIds) { }
            public void PrefetchCriteriaContributors(string domain, IEnumerable<string> criteriaIds, long snapshotId) { }

            public RuleDescription GetSpecificRule(string domain, string ruleId) { throw new NotImplementedException(); }
            public IEnumerable<StandardTag> GetQualityStandardTagsApplicabilityByCategory(string domain, string category) { throw new NotImplementedException(); }
            public IEnumerable<Result> GetRulesViolations(string snapshotHRef, string ruleId) { throw new NotImplementedException(); }
            public IEnumerable<DeltaComponent> GetDeltaComponents(string href, string status, string currentSnapshotId, string previousSnapshotId, string technology) { throw new NotImplementedException(); }
            public void Dispose() { }
        }

        [TestInitialize]
        public void Init()
        {
            TestUtility.SetCulture("en-US");
        }

        private static ApplicationResult R(int key, string name, double? grade = null, double? value = null, TechnologyResult[] technos = null)
        {
            return new ApplicationResult
            {
                Reference = new ResultReference { Key = key, Name = name },
                DetailResult = new ResultDetail { Grade = grade, Value = value },
                ModulesResult = new ModuleResult[0],
                TechnologyResult = technos ?? new TechnologyResult[0]
            };
        }

        private static Snapshot Snap(string href, double grade, double lines, double? javaLines = null)
        {
            return new Snapshot
            {
                Href = href,
                BusinessCriteriaResults = new[] { R(60017, "TQI", grade) },
                SizingMeasuresResults = new[]
                {
                    R(10151, "Code lines", value: lines,
                        technos: javaLines.HasValue ? new[] { new TechnologyResult { Technology = "Java", DetailResult = new ResultDetail { Value = javaLines } } } : null)
                }
            };
        }

        private static ReportData Data(params Application[] apps)
        {
            return new ReportData
            {
                Parameter = new ReportingParameter(),
                Applications = apps,
                SnapshotExplorer = new SnapshotBLLStub(new WSConnection(), null)
            };
        }

        [TestMethod]
        public void TestAggregatedGradeIsTheAverageByDefault()
        {
            Application a = new Application { Href = "a" }, b = new Application { Href = "b" }, c = new Application { Href = "c" };
            var last = new Dictionary<Application, Snapshot> { { a, Snap("a/s", 2.0, 100) }, { b, Snap("b/s", 4.0, 300) } };

            var r = MetricsUtility.GetAggregatedMetric(Data(a, b, c), last, "60017", null, null, true);
            Assert.AreEqual("TQI", r.name);
            Assert.AreEqual(MetricType.BusinessCriteria, r.type);
            Assert.AreEqual(3.0, r.result);
            Assert.AreEqual("3.00", r.resultStr, "application c has no snapshot: ignored");
        }

        [TestMethod]
        public void TestAggregatedSizingIsTheSumByDefault()
        {
            Application a = new Application { Href = "a" }, b = new Application { Href = "b" };
            var last = new Dictionary<Application, Snapshot> { { a, Snap("a/s", 2.0, 1000) }, { b, Snap("b/s", 4.0, 2500) } };

            var r = MetricsUtility.GetAggregatedMetric(Data(a, b), last, "10151", null, null, true);
            Assert.AreEqual(3500.0, r.result);
            Assert.AreEqual("3,500", r.resultStr);
            Assert.AreEqual("3500", MetricsUtility.GetAggregatedMetric(Data(a, b), last, "10151", null, null, false).resultStr);
        }

        [TestMethod]
        public void TestAggregatorOverride()
        {
            Application a = new Application { Href = "a" }, b = new Application { Href = "b" };
            var last = new Dictionary<Application, Snapshot> { { a, Snap("a/s", 2.0, 1000) }, { b, Snap("b/s", 4.0, 2500) } };

            Assert.AreEqual(1750.0, MetricsUtility.GetAggregatedMetric(Data(a, b), last, "10151", null, "AVERAGE", true).result);
            Assert.AreEqual(6.0, MetricsUtility.GetAggregatedMetric(Data(a, b), last, "60017", null, "SUM", true).result);
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => MetricsUtility.GetAggregatedMetric(Data(a, b), last, "10151", null, "MAX", true));
        }

        [TestMethod]
        public void TestAggregatedByTechnology()
        {
            Application a = new Application { Href = "a" }, b = new Application { Href = "b" };
            var last = new Dictionary<Application, Snapshot> { { a, Snap("a/s", 2.0, 1000, 600) }, { b, Snap("b/s", 4.0, 2500, 400) } };
            Assert.AreEqual(1000.0, MetricsUtility.GetAggregatedMetric(Data(a, b), last, "10151", "Java", null, true).result);
        }

        [TestMethod]
        public void TestAggregatedWithoutData()
        {
            Application a = new Application { Href = "a" };
            Assert.IsNull(MetricsUtility.GetAggregatedMetric(Data(a), new Dictionary<Application, Snapshot>(), "60017", null, null, true), "no snapshot");
            var last = new Dictionary<Application, Snapshot> { { a, Snap("a/s", 2.0, 1000) } };
            Assert.IsNull(MetricsUtility.GetAggregatedMetric(Data(a), last, "10152", null, null, true), "unknown metric");
        }

        [TestMethod]
        public void TestBuildRulesListFromIds()
        {
            var explorer = new FakeRuleExplorer();
            explorer.Rules = new List<RuleDetails>
            {
                new RuleDetails { Key = 1, Critical = true }, new RuleDetails { Key = 2, Critical = false }
            };
            explorer.Contributors = new List<Contributor>
            {
                new Contributor { Key = 3, Critical = true }, new Contributor { Key = 4, Critical = false }
            };
            var snapshot = new Snapshot
            {
                Href = "DOM/applications/1/snapshots/5",
                BusinessCriteriaResults = new[] { R(60017, "TQI") },
                TechnicalCriteriaResults = new[] { R(61001, "Tech") },
                QualityRulesResults = new[] { R(7000, "Rule") }
            };
            var data = new ReportData { CurrentSnapshot = snapshot, RuleExplorer = explorer };

            CollectionAssert.AreEqual(new[] { "1", "2" }, MetricsUtility.BuildRulesList(data, new List<string> { "60017" }, false));
            CollectionAssert.AreEqual(new[] { "1" }, MetricsUtility.BuildRulesList(data, new List<string> { "60017" }, true), "critical only");
            CollectionAssert.AreEqual(new[] { "3", "4" }, MetricsUtility.BuildRulesList(data, new List<string> { "61001" }, false));
            CollectionAssert.AreEqual(new[] { "3" }, MetricsUtility.BuildRulesList(data, new List<string> { "61001" }, true));
            CollectionAssert.AreEqual(new[] { "7000" }, MetricsUtility.BuildRulesList(data, new List<string> { "7000" }, false));
            CollectionAssert.AreEqual(new string[0], MetricsUtility.BuildRulesList(data, new List<string> { "99999" }, false), "unknown id");
        }

        [TestMethod]
        public void TestBuildRulesListRemovesDuplicates()
        {
            var explorer = new FakeRuleExplorer { Rules = new List<RuleDetails> { new RuleDetails { Key = 1 }, new RuleDetails { Key = 2 } } };
            var snapshot = new Snapshot
            {
                Href = "DOM/applications/1/snapshots/5",
                BusinessCriteriaResults = new[] { R(60017, "TQI"), R(60016, "Security") },
                QualityRulesResults = new[] { R(2, "Rule 2") }
            };
            var data = new ReportData { CurrentSnapshot = snapshot, RuleExplorer = explorer };
            var list = MetricsUtility.BuildRulesList(data, new List<string> { "60017", "60016", "2" }, false);
            CollectionAssert.AreEqual(new[] { "1", "2" }, list);
        }

        [TestMethod]
        public void TestBuildRulesListFromBusinessCriteriaName()
        {
            var explorer = new FakeRuleExplorer { Rules = new List<RuleDetails> { new RuleDetails { Key = 1, Critical = true }, new RuleDetails { Key = 2 } } };
            var snapshot = new Snapshot
            {
                Href = "DOM/applications/1/snapshots/5",
                BusinessCriteriaResults = new[] { R(60017, "CISQ-Index") }
            };
            var data = new ReportData { CurrentSnapshot = snapshot, RuleExplorer = explorer };
            CollectionAssert.AreEqual(new[] { "1", "2" }, MetricsUtility.BuildRulesList(data, new List<string> { "CISQ-Index" }, false));
            CollectionAssert.AreEqual(new[] { "1" }, MetricsUtility.BuildRulesList(data, new List<string> { "CISQ-Index" }, true));
        }
    }
}
