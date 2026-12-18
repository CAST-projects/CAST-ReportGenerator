using CastReporting.BLL.Computing.DTO;
using CastReporting.Domain;
using CastReporting.Reporting.Core.Languages;
using CastReporting.Reporting.Helper;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using Module = CastReporting.Domain.Module;

namespace CastReporting.UnitTest.Reporting
{
    [TestClass]
    public class MetricsUtilityTests
    {
        private const string Bc = "60017";
        private const string Tc = "61001";
        private const string Qr = "7000";
        private const string Size = "10151";
        private const string Dist = "65501";

        private static readonly Module Mod1 = new Module { Href = "AAD/modules/1", Name = "Mod1" };
        private static readonly Module Mod2 = new Module { Href = "AAD/modules/2", Name = "Mod2" };

        [TestInitialize]
        public void Init()
        {
            TestUtility.SetCulture("en-US");
        }

        #region builders

        private static ReportData Data()
        {
            return new ReportData { Parameter = new ReportingParameter(), SnapshotExplorer = new SnapshotBLLStub(new WSConnection(), null) };
        }

        private static ResultDetail D(double? grade = null, double? score = null, double? value = null, params Category[] categories)
        {
            return new ResultDetail { Grade = grade, Score = score, Value = value, Categories = categories.Length == 0 ? null : categories };
        }

        private static ApplicationResult R(string key, string name, ResultDetail d, ModuleResult[] modules = null, TechnologyResult[] technos = null)
        {
            return new ApplicationResult
            {
                Reference = new ResultReference { Key = int.Parse(key), Name = name },
                DetailResult = d,
                ModulesResult = modules ?? new ModuleResult[0],
                TechnologyResult = technos ?? new TechnologyResult[0]
            };
        }

        private static ModuleResult M(Module m, ResultDetail d, params TechnologyResult[] technos)
        {
            return new ModuleResult { Module = m, DetailResult = d, TechnologyResults = technos };
        }

        private static TechnologyResult T(string name, ResultDetail d)
        {
            return new TechnologyResult { Technology = name, DetailResult = d };
        }

        private static Snapshot Snap(double bcGrade, double bcScore, double sizing)
        {
            return new Snapshot
            {
                Href = "AAD/applications/1/snapshots/1",
                BusinessCriteriaResults = new[]
                {
                    R(Bc, "TQI", D(bcGrade, bcScore),
                        new[] { M(Mod1, D(bcGrade - 1, bcScore - 0.1), T("Java", D(bcGrade - 2, bcScore - 0.2))), M(Mod2, null) },
                        new[] { T("Java", D(bcGrade + 0.5, bcScore + 0.05)), T("SQL", null) })
                },
                TechnicalCriteriaResults = new[] { R(Tc, "Tech crit", D(2.5, 0.5)) },
                QualityRulesResults = new[] { R(Qr, "Quality rule", D(1.0, 0.25)) },
                SizingMeasuresResults = new[] { R(Size, "Code lines", D(value: sizing)) },
                CostComplexityResults = new[] { R(Dist, "Complexity", D(grade: 2.0, categories: new[] { new Category { key = 65502, Name = "Low", Value = 1234 } })) }
            };
        }

        #endregion

        #region GetMetricName

        [TestMethod]
        public void TestGetMetricName()
        {
            var s = Snap(3.0, 0.9, 100);
            Assert.AreEqual("TQI", MetricsUtility.GetMetricName(Data(), s, Bc));
            Assert.AreEqual("Tech crit", MetricsUtility.GetMetricName(Data(), s, Tc));
            Assert.AreEqual("Quality rule (7000)", MetricsUtility.GetMetricName(Data(), s, Qr), "quality rule names carry the id");
            Assert.AreEqual("Code lines", MetricsUtility.GetMetricName(Data(), s, Size));
            Assert.AreEqual("Complexity", MetricsUtility.GetMetricName(Data(), s, Dist));
            Assert.AreEqual("Low", MetricsUtility.GetMetricName(Data(), s, "65502"), "category");
            Assert.AreEqual(Constants.No_Value, MetricsUtility.GetMetricName(Data(), s, "10152"), "unknown metric and no background fact");
        }

        #endregion

        #region GetMetricNameAndResult

        [TestMethod]
        public void TestBusinessCriteriaApplicationLevel()
        {
            var s = Snap(3.14159, 0.9256, 100);
            var grade = MetricsUtility.GetMetricNameAndResult(Data(), s, Bc, null, null, true);
            Assert.AreEqual("TQI", grade.name);
            Assert.AreEqual(MetricType.BusinessCriteria, grade.type);
            Assert.AreEqual(3.14159, grade.result);
            Assert.AreEqual("3.14", grade.resultStr);

            var compliance = MetricsUtility.GetMetricNameAndResult(Data(), s, Bc, null, null, true, true);
            Assert.AreEqual(0.9256, compliance.result);
            Assert.AreEqual("92.6%", compliance.resultStr);
        }

        [TestMethod]
        public void TestBusinessCriteriaModuleTechnologyAndBoth()
        {
            var s = Snap(3.0, 0.9, 100);
            Assert.AreEqual(2.0, MetricsUtility.GetMetricNameAndResult(Data(), s, Bc, Mod1, null, true).result);
            Assert.AreEqual(0.8, MetricsUtility.GetMetricNameAndResult(Data(), s, Bc, Mod1, null, true, true).result.Value, 1e-9);
            Assert.AreEqual(3.5, MetricsUtility.GetMetricNameAndResult(Data(), s, Bc, null, "Java", true).result);
            Assert.AreEqual(0.95, MetricsUtility.GetMetricNameAndResult(Data(), s, Bc, null, "Java", true, true).result.Value, 1e-9);
            Assert.AreEqual(1.0, MetricsUtility.GetMetricNameAndResult(Data(), s, Bc, Mod1, "Java", true).result);
            Assert.AreEqual(0.7, MetricsUtility.GetMetricNameAndResult(Data(), s, Bc, Mod1, "Java", true, true).result.Value, 1e-9);
        }

        [TestMethod]
        public void TestMissingResultsGiveNoValue()
        {
            var s = Snap(3.0, 0.9, 100);
            foreach (var compliance in new[] { false, true })
            {
                var noModuleResult = MetricsUtility.GetMetricNameAndResult(Data(), s, Bc, Mod2, null, true, compliance);
                Assert.IsNull(noModuleResult.result);
                Assert.AreEqual(Constants.No_Value, noModuleResult.resultStr, "table shows n/a");
                Assert.AreEqual("0", MetricsUtility.GetMetricNameAndResult(Data(), s, Bc, Mod2, null, false, compliance).resultStr, "graph shows 0");
                Assert.IsNull(MetricsUtility.GetMetricNameAndResult(Data(), s, Bc, null, "SQL", true, compliance).result);
                Assert.IsNull(MetricsUtility.GetMetricNameAndResult(Data(), s, Bc, null, "Cobol", true, compliance).result);
                Assert.IsNull(MetricsUtility.GetMetricNameAndResult(Data(), s, Bc, Mod1, "Cobol", true, compliance).result);
                Assert.IsNull(MetricsUtility.GetMetricNameAndResult(Data(), s, Bc, new Module { Href = "AAD/modules/9" }, null, true, compliance).result);
            }
        }

        [TestMethod]
        public void TestTechnicalCriteriaAndQualityRule()
        {
            var s = Snap(3.0, 0.9, 100);
            var tc = MetricsUtility.GetMetricNameAndResult(Data(), s, Tc, null, null, true);
            Assert.AreEqual(MetricType.TechnicalCriteria, tc.type);
            Assert.AreEqual("2.50", tc.resultStr);
            Assert.AreEqual("50%", MetricsUtility.GetMetricNameAndResult(Data(), s, Tc, null, null, true, true).resultStr);

            var qr = MetricsUtility.GetMetricNameAndResult(Data(), s, Qr, null, null, true);
            Assert.AreEqual(MetricType.QualityRule, qr.type);
            Assert.AreEqual("Quality rule (7000)", qr.name);
            Assert.AreEqual("1.00", qr.resultStr);
            Assert.AreEqual("25%", MetricsUtility.GetMetricNameAndResult(Data(), s, Qr, null, null, true, true).resultStr);
        }

        [TestMethod]
        public void TestSizingMeasureIsNotAffectedByCompliance()
        {
            var s = Snap(3.0, 0.9, 12345.6);
            var table = MetricsUtility.GetMetricNameAndResult(Data(), s, Size, null, null, true, true);
            Assert.AreEqual(MetricType.SizingMeasure, table.type);
            Assert.AreEqual(12345.6, table.result);
            Assert.AreEqual("12,346", table.resultStr);
            Assert.AreEqual("12345.6", MetricsUtility.GetMetricNameAndResult(Data(), s, Size, null, null, false).resultStr);
        }

        [TestMethod]
        public void TestDistributionAndCategory()
        {
            var s = Snap(3.0, 0.9, 100);
            var dist = MetricsUtility.GetMetricNameAndResult(Data(), s, Dist, null, null, true);
            Assert.AreEqual(MetricType.Distribution, dist.type);
            Assert.AreEqual("2.00", dist.resultStr);

            var cat = MetricsUtility.GetMetricNameAndResult(Data(), s, "65502", null, null, true);
            Assert.AreEqual(MetricType.Category, cat.type);
            Assert.AreEqual("Low", cat.name);
            Assert.AreEqual("1,234", cat.resultStr);
            Assert.AreEqual("1234", MetricsUtility.GetMetricNameAndResult(Data(), s, "65502", null, null, false).resultStr);
        }

        [TestMethod]
        public void TestUnknownMetric()
        {
            var s = Snap(3.0, 0.9, 100);
            Assert.IsNull(MetricsUtility.GetMetricNameAndResult(Data(), s, "10152", null, null, true));
        }

        #endregion

        #region GetMetricEvolution

        [TestMethod]
        public void TestEvolutionOfAGrade()
        {
            var cur = Snap(3.0, 0.9, 1200);
            var prev = Snap(2.0, 0.6, 1000);
            var e = MetricsUtility.GetMetricEvolution(Data(), cur, prev, Bc, true, null, null, true);
            Assert.AreEqual("TQI", e.name);
            Assert.AreEqual(MetricType.BusinessCriteria, e.type);
            Assert.AreEqual("3.00", e.curResult);
            Assert.AreEqual("2.00", e.prevResult);
            Assert.AreEqual("1.00", e.evolution);
            Assert.AreEqual("+50%", e.evolutionPercent);
        }

        [TestMethod]
        public void TestEvolutionOfASizingMeasure()
        {
            var cur = Snap(3.0, 0.9, 1200);
            var prev = Snap(2.0, 0.6, 1000);
            var table = MetricsUtility.GetMetricEvolution(Data(), cur, prev, Size, true, null, null, true);
            Assert.AreEqual("1,200", table.curResult);
            Assert.AreEqual("1,000", table.prevResult);
            Assert.AreEqual("200", table.evolution);
            Assert.AreEqual("+20%", table.evolutionPercent);

            var graph = MetricsUtility.GetMetricEvolution(Data(), cur, prev, Size, true, null, null, false);
            Assert.AreEqual("1200", graph.curResult);
            Assert.AreEqual("200", graph.evolution);
        }

        [TestMethod]
        public void TestEvolutionWithoutEvolutionColumns()
        {
            var cur = Snap(3.0, 0.9, 1200);
            var prev = Snap(2.0, 0.6, 1000);
            var e = MetricsUtility.GetMetricEvolution(Data(), cur, prev, Bc, false, null, null, true);
            Assert.AreEqual("3.00", e.curResult);
            Assert.AreEqual("2.00", e.prevResult);
            Assert.AreEqual(Constants.No_Value, e.evolution);
            Assert.AreEqual("0", MetricsUtility.GetMetricEvolution(Data(), cur, prev, Bc, false, null, null, false).evolution);
        }

        [TestMethod]
        public void TestEvolutionWithoutPreviousSnapshotOrResult()
        {
            var cur = Snap(3.0, 0.9, 1200);
            var e = MetricsUtility.GetMetricEvolution(Data(), cur, null, Bc, true, null, null, true);
            Assert.AreEqual("3.00", e.curResult);
            Assert.AreEqual(Constants.No_Value, e.prevResult);
            Assert.AreEqual(Constants.No_Value, e.evolution);
            Assert.AreEqual(Constants.No_Value, e.evolutionPercent);

            var graph = MetricsUtility.GetMetricEvolution(Data(), cur, null, Size, true, null, null, false);
            Assert.AreEqual("1200", graph.curResult);
            Assert.AreEqual("0", graph.prevResult);
            Assert.AreEqual("0", graph.evolution);

            Assert.IsNull(MetricsUtility.GetMetricEvolution(Data(), null, cur, Bc, true, null, null, true), "no current snapshot");
            Assert.IsNull(MetricsUtility.GetMetricEvolution(Data(), cur, cur, "10152", true, null, null, true), "unknown metric");
        }

        [TestMethod]
        public void TestEvolutionPercentWithNullPreviousValue()
        {
            var cur = Snap(3.0, 0.9, 1200);
            var prev = Snap(0.0, 0.0, 0);
            var e = MetricsUtility.GetMetricEvolution(Data(), cur, prev, Bc, true, null, null, true);
            Assert.AreEqual("3.00", e.evolution);
            Assert.AreEqual(Constants.No_Value, e.evolutionPercent, "no relative variation from zero");
        }

        #endregion

        #region GetMetricComplianceEvolution

        [TestMethod]
        public void TestComplianceEvolutionTable()
        {
            var cur = Snap(3.0, 0.9256, 1200);
            var prev = Snap(2.0, 0.8, 1000);
            var e = MetricsUtility.GetMetricComplianceEvolution(Data(), cur, prev, Bc, null, null, true);
            Assert.AreEqual("TQI", e.name);
            Assert.AreEqual("92.6%", e.curResult);
            Assert.AreEqual("80%", e.prevResult);
            Assert.AreEqual("+12.6%", e.evolution, "difference in points");
            Assert.AreEqual("+15.7%", e.evolutionPercent, "relative variation");
        }

        [TestMethod]
        public void TestComplianceEvolutionGraph()
        {
            var cur = Snap(3.0, 0.9256, 1200);
            var prev = Snap(2.0, 0.8, 1000);
            var e = MetricsUtility.GetMetricComplianceEvolution(Data(), cur, prev, Bc, null, null, false);
            Assert.AreEqual("92.6", e.curResult);
            Assert.AreEqual("80.0", e.prevResult);
            Assert.AreEqual("12.6", e.evolution);
        }

        [TestMethod]
        public void TestComplianceEvolutionMissingData()
        {
            var cur = Snap(3.0, 0.9, 1200);
            var table = MetricsUtility.GetMetricComplianceEvolution(Data(), cur, null, Bc, null, null, true);
            Assert.AreEqual("90%", table.curResult);
            Assert.AreEqual(Constants.No_Value, table.prevResult);
            Assert.AreEqual(Constants.No_Value, table.evolution);
            Assert.AreEqual(Constants.No_Value, table.evolutionPercent);

            var graph = MetricsUtility.GetMetricComplianceEvolution(Data(), cur, null, Bc, null, null, false);
            Assert.AreEqual("0", graph.prevResult);
            Assert.AreEqual("0", graph.evolution);

            var noModule = MetricsUtility.GetMetricComplianceEvolution(Data(), cur, cur, Bc, Mod2, null, true);
            Assert.AreEqual(Constants.No_Value, noModule.curResult);
            Assert.IsNull(MetricsUtility.GetMetricComplianceEvolution(Data(), null, cur, Bc, null, null, true));
        }

        [TestMethod]
        public void TestComplianceEvolutionFromZeroHasNoRelativeVariation()
        {
            var e = MetricsUtility.GetMetricComplianceEvolution(Data(), Snap(3.0, 0.5, 1), Snap(2.0, 0.0, 1), Bc, null, null, true);
            Assert.AreEqual("+50%", e.evolution);
            Assert.AreEqual(Constants.No_Value, e.evolutionPercent);
        }

        [TestMethod]
        public void TestComplianceEvolutionOfOtherMetricsIsTheUsualEvolution()
        {
            var cur = Snap(3.0, 0.9, 1200);
            var prev = Snap(2.0, 0.6, 1000);
            var e = MetricsUtility.GetMetricComplianceEvolution(Data(), cur, prev, Size, null, null, true);
            var usual = MetricsUtility.GetMetricEvolution(Data(), cur, prev, Size, true, null, null, true);
            Assert.AreEqual(usual.curResult, e.curResult);
            Assert.AreEqual(usual.evolution, e.evolution);
            Assert.AreEqual(usual.evolutionPercent, e.evolutionPercent);
        }

        #endregion

        #region aggregation, labels and descriptions

        [TestMethod]
        public void TestAggregateValues()
        {
            Assert.AreEqual(6.0, MetricsUtility.AggregateValues("SUM", new List<double?> { 1, 2, 3 }));
            Assert.AreEqual(4.0, MetricsUtility.AggregateValues("SUM", new List<double?> { 1, null, 3 }), "null values are ignored");
            Assert.AreEqual(0.0, MetricsUtility.AggregateValues("SUM", new List<double?>()));
            Assert.AreEqual(2.0, MetricsUtility.AggregateValues("AVERAGE", new List<double?> { 1, 2, 3 }));
            Assert.AreEqual(2.0, MetricsUtility.AggregateValues("AVERAGE", new List<double?> { 1, null, 3 }), "null values do not count");
            Assert.IsNull(MetricsUtility.AggregateValues("AVERAGE", new List<double?> { null, null }));
            Assert.IsNull(MetricsUtility.AggregateValues("AVERAGE", new List<double?>()));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => MetricsUtility.AggregateValues("MAX", new List<double?> { 1 }));
        }

        [TestMethod]
        public void TestGetPropertyName()
        {
            Assert.AreEqual(Labels.codeLines, MetricsUtility.GetPropertyName("codeLines"));
            Assert.AreEqual(Labels.commentedCodeLines, MetricsUtility.GetPropertyName("commentedCodeLines"));
            Assert.AreEqual(Labels.cyclomaticComplexity, MetricsUtility.GetPropertyName("cyclomaticComplexity"));
            Assert.AreEqual(Labels.halsteadVolume, MetricsUtility.GetPropertyName("halsteadVolume"));
            Assert.AreEqual(Labels.fanIn, MetricsUtility.GetPropertyName("fanIn"));
            Assert.AreEqual(Labels.fanOut, MetricsUtility.GetPropertyName("fanOut"));
            Assert.AreEqual(string.Empty, MetricsUtility.GetPropertyName("unknown"));
            Assert.AreEqual(string.Empty, MetricsUtility.GetPropertyName(null));
        }

        private static RuleDescription Rule()
        {
            return new RuleDescription
            {
                Rationale = "Why",
                Description = "Line 1\nLine 2",
                Remediation = "Fix",
                Reference = "http://ref",
                Sample = "code",
                RemediationSample = "better code",
                Output = "out",
                AssociatedValueName = "assoc",
                Total = "tot"
            };
        }

        [TestMethod]
        public void TestAddSimpleDescription()
        {
            var rows = new List<string>();
            var props = new List<CellAttributes>();
            var idx = MetricsUtility.AddSimpleDescription(rows, props, 10, Rule());
            // empty cell, "Rationale:" + 1 line, "Description:" + 2 lines, "Remediation:" + 1 line
            CollectionAssert.AreEqual(new[] { "", Labels.Rationale + ": ", "Why", Labels.Description + ": ", "Line 1", "Line 2", Labels.Remediation + ": ", "Fix" }, rows);
            Assert.AreEqual(10 + rows.Count, idx);
            Assert.AreEqual(rows.Count - 1, props.Count, "no attributes for the first empty cell");
            Assert.AreEqual("LightGrey", props[0].BackgroundColor, "titles are grey");
            Assert.AreEqual(11, props[0].Index);
            Assert.AreEqual("White", props[1].BackgroundColor);
        }

        [TestMethod]
        public void TestAddFullDescriptionAddsTheOtherSections()
        {
            var rows = new List<string>();
            var props = new List<CellAttributes>();
            var idx = MetricsUtility.AddFullDescription(rows, props, 0, Rule());
            CollectionAssert.Contains(rows, Labels.Reference + ": ");
            CollectionAssert.Contains(rows, "http://ref");
            CollectionAssert.Contains(rows, Labels.Sample + ": ");
            CollectionAssert.Contains(rows, Labels.RemediationSample + ": ");
            CollectionAssert.Contains(rows, Labels.Output + ": ");
            CollectionAssert.Contains(rows, Labels.AssociatedValue + ": ");
            CollectionAssert.Contains(rows, Labels.Total + ": ");
            Assert.AreEqual(rows.Count, idx);
        }

        [TestMethod]
        public void TestDescriptionSkipsEmptySections()
        {
            var rows = new List<string>();
            var props = new List<CellAttributes>();
            MetricsUtility.AddFullDescription(rows, props, 0, new RuleDescription { Description = "Only" });
            CollectionAssert.AreEqual(new[] { "", Labels.Description + ": ", "Only" }, rows);
        }

        #endregion
    }
}
