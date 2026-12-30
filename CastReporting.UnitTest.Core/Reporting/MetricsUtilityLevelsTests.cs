using CastReporting.BLL.Computing.DTO;
using CastReporting.Domain;
using CastReporting.Reporting.Helper;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using Module = CastReporting.Domain.Module;

namespace CastReporting.UnitTest.Reporting
{
    /// <summary>
    /// Metric results at module, technology and module x technology levels, for every metric family.
    /// </summary>
    [TestClass]
    public class MetricsUtilityLevelsTests
    {
        private static readonly Module Mod1 = new Module { Href = "AAD/modules/1", Name = "Mod1" };

        [TestInitialize]
        public void Init()
        {
            TestUtility.SetCulture("en-US");
        }

        // value of the app / module / technology / module+technology levels: base, base+1, base+2, base+3
        private static ApplicationResult Leveled(int key, string name, double baseValue, bool grade, double? score = null, string moduleHref = "AAD/modules/1", string techno = "Java")
        {
            Func_ d = v => grade ? new ResultDetail { Grade = v, Score = score.HasValue ? v / 10 : (double?)null } : new ResultDetail { Value = v };
            return new ApplicationResult
            {
                Reference = new ResultReference { Key = key, Name = name },
                DetailResult = d(baseValue),
                ModulesResult = new[]
                {
                    new ModuleResult
                    {
                        Module = new Module { Href = moduleHref, Name = "Mod1" },
                        DetailResult = d(baseValue + 1),
                        TechnologyResults = new[] { new TechnologyResult { Technology = techno, DetailResult = d(baseValue + 3) } }
                    }
                },
                TechnologyResult = new[] { new TechnologyResult { Technology = techno, DetailResult = d(baseValue + 2) } }
            };
        }

        private delegate ResultDetail Func_(double v);

        private static ReportData Data(FakeSnapshotExplorer explorer = null)
        {
            return new ReportData { Parameter = new ReportingParameter(), SnapshotExplorer = explorer ?? new FakeSnapshotExplorer() };
        }

        private static void CheckLevels(Snapshot s, string id, double baseValue, MetricType type, bool compliance = false, double scale = 1)
        {
            var d = Data();
            Assert.AreEqual(baseValue * scale, MetricsUtility.GetMetricNameAndResult(d, s, id, null, null, true, compliance).result.Value, 1e-9, "application");
            Assert.AreEqual((baseValue + 1) * scale, MetricsUtility.GetMetricNameAndResult(d, s, id, Mod1, null, true, compliance).result.Value, 1e-9, "module");
            Assert.AreEqual((baseValue + 2) * scale, MetricsUtility.GetMetricNameAndResult(d, s, id, null, "Java", true, compliance).result.Value, 1e-9, "technology");
            var both = MetricsUtility.GetMetricNameAndResult(d, s, id, Mod1, "Java", true, compliance);
            Assert.AreEqual((baseValue + 3) * scale, both.result.Value, 1e-9, "module x technology");
            Assert.AreEqual(type, both.type);
            Assert.IsNull(MetricsUtility.GetMetricNameAndResult(d, s, id, null, "Cobol", true, compliance).result);
            Assert.IsNull(MetricsUtility.GetMetricNameAndResult(d, s, id, Mod1, "Cobol", true, compliance).result);
        }

        [TestMethod]
        public void TestQualityRuleLevels()
        {
            var s = new Snapshot { Href = "AAD/applications/1/snapshots/1", QualityRulesResults = new[] { Leveled(7000, "Rule", 1, true) } };
            CheckLevels(s, "7000", 1, MetricType.QualityRule);
        }

        [TestMethod]
        public void TestQualityRuleLevelsWithCompliance()
        {
            var s = new Snapshot { Href = "AAD/applications/1/snapshots/1", QualityRulesResults = new[] { Leveled(7000, "Rule", 1, true, score: 1) } };
            CheckLevels(s, "7000", 1, MetricType.QualityRule, compliance: true, scale: 0.1);
        }

        [TestMethod]
        public void TestTechnicalCriteriaLevelsWithCompliance()
        {
            var s = new Snapshot { Href = "AAD/applications/1/snapshots/1", TechnicalCriteriaResults = new[] { Leveled(61001, "Tech", 2, true, score: 1) } };
            CheckLevels(s, "61001", 2, MetricType.TechnicalCriteria, compliance: true, scale: 0.1);
            CheckLevels(s, "61001", 2, MetricType.TechnicalCriteria);
        }

        [TestMethod]
        public void TestSizingMeasureLevels()
        {
            var s = new Snapshot { Href = "AAD/applications/1/snapshots/1", SizingMeasuresResults = new[] { Leveled(10151, "Lines", 100, false) } };
            CheckLevels(s, "10151", 100, MetricType.SizingMeasure);
        }

        [TestMethod]
        public void TestDistributionLevels()
        {
            var s = new Snapshot { Href = "AAD/applications/1/snapshots/1", CostComplexityResults = new[] { Leveled(65501, "Complexity", 2, true) } };
            CheckLevels(s, "65501", 2, MetricType.Distribution);
        }

        [TestMethod]
        public void TestCategoryLevels()
        {
            var cat = new ApplicationResult
            {
                Reference = new ResultReference { Key = 65501, Name = "Complexity" },
                DetailResult = new ResultDetail { Categories = new[] { new Category { key = 65502, Name = "Low", Value = 10 } } },
                ModulesResult = new[]
                {
                    new ModuleResult
                    {
                        Module = Mod1,
                        DetailResult = new ResultDetail { Categories = new[] { new Category { key = 65502, Name = "Low", Value = 11 } } },
                        TechnologyResults = new[] { new TechnologyResult { Technology = "Java", DetailResult = new ResultDetail { Categories = new[] { new Category { key = 65502, Name = "Low", Value = 13 } } } } }
                    }
                },
                TechnologyResult = new[] { new TechnologyResult { Technology = "Java", DetailResult = new ResultDetail { Categories = new[] { new Category { key = 65502, Name = "Low", Value = 12 } } } } }
            };
            var s = new Snapshot { Href = "AAD/applications/1/snapshots/1", CostComplexityResults = new[] { cat } };
            CheckLevels(s, "65502", 10, MetricType.Category);
        }

        [TestMethod]
        public void TestBackgroundFactLevels()
        {
            var bf = new Result
            {
                ApplicationResults = new[] { Leveled(66061, "Background fact", 100, false) }
            };
            var explorer = new FakeSnapshotExplorer { BackgroundFacts = new List<Result> { bf } };
            var s = new Snapshot { Href = "AAD/applications/1/snapshots/1" };
            var d = Data(explorer);

            var app = MetricsUtility.GetMetricNameAndResult(d, s, "66061", null, null, true);
            Assert.AreEqual(MetricType.BackgroundFact, app.type);
            Assert.AreEqual("Background fact", app.name);
            Assert.AreEqual(100.0, app.result);
            Assert.AreEqual("100", app.resultStr);
            Assert.AreEqual(101.0, MetricsUtility.GetMetricNameAndResult(d, s, "66061", Mod1, null, true).result);
            Assert.AreEqual(102.0, MetricsUtility.GetMetricNameAndResult(d, s, "66061", null, "Java", true).result);
            Assert.AreEqual(103.0, MetricsUtility.GetMetricNameAndResult(d, s, "66061", Mod1, "Java", true).result);
            Assert.IsNull(MetricsUtility.GetMetricNameAndResult(d, s, "66061", null, "Cobol", true).result);
            Assert.AreEqual("0", MetricsUtility.GetMetricNameAndResult(d, s, "66061", null, "Cobol", false).resultStr);

            Assert.AreEqual("Background fact", MetricsUtility.GetMetricName(d, s, "66061"), "name found through the background facts");
        }

        [TestMethod]
        public void TestUnknownBackgroundFact()
        {
            var s = new Snapshot { Href = "AAD/applications/1/snapshots/1" };
            Assert.IsNull(MetricsUtility.GetMetricNameAndResult(Data(), s, "66061", null, null, true));
            Assert.AreEqual(Constants.No_Value, MetricsUtility.GetMetricName(Data(), s, "66061"));
            var noName = new FakeSnapshotExplorer { BackgroundFacts = new List<Result> { new Result { ApplicationResults = new[] { new ApplicationResult { Reference = new ResultReference { Key = 1 } } } } } };
            Assert.AreEqual(Constants.No_Value, MetricsUtility.GetMetricName(Data(noName), s, "66061"));
        }
    }
}
