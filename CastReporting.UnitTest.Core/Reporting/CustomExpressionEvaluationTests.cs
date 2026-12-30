using CastReporting.Domain;
using CastReporting.Reporting.Core.Languages;
using CastReporting.Reporting.Helper;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;

namespace CastReporting.UnitTest.Reporting
{
    [TestClass]
    public class CustomExpressionEvaluationTests
    {
        [TestInitialize]
        public void Init()
        {
            TestUtility.SetCulture("en-US");
        }

        private static ApplicationResult R(int key, double grade, double score)
        {
            return new ApplicationResult
            {
                Reference = new ResultReference { Key = key, Name = "N" + key },
                DetailResult = new ResultDetail { Grade = grade, Score = score },
                ModulesResult = new ModuleResult[0],
                TechnologyResult = new TechnologyResult[0]
            };
        }

        private static ReportData Data()
        {
            return new ReportData { Parameter = new ReportingParameter(), SnapshotExplorer = new SnapshotBLLStub(new WSConnection(), null) };
        }

        private static Snapshot Snap(double gradeA, double scoreA, double gradeB, double scoreB)
        {
            return new Snapshot
            {
                Href = "AAD/applications/1/snapshots/1",
                BusinessCriteriaResults = new[] { R(60013, gradeA, scoreA), R(60014, gradeB, scoreB) },
                SizingMeasuresResults = new[]
                {
                    new ApplicationResult
                    {
                        Reference = new ResultReference { Key = 10151, Name = "Code lines" },
                        DetailResult = new ResultDetail { Value = 1000 },
                        ModulesResult = new ModuleResult[0],
                        TechnologyResult = new TechnologyResult[0]
                    }
                }
            };
        }

        // two parameters A and B bound to metric ids through the options, as in the CUSTOM_EXPRESSION blocks
        private static readonly string[] Params = { "0", "A", "1", "B" };

        private static Dictionary<string, string> Options(string a = "60013", string b = "60014")
        {
            return new Dictionary<string, string> { { "A", a }, { "B", b } };
        }

        [TestMethod]
        public void TestExpressionOnGrades()
        {
            var s = Snap(3.0, 0.9, 2.0, 0.5);
            Assert.AreEqual("2.50", MetricsUtility.CustomExpressionEvaluation(Data(), Options(), Params, s, "(A+B)/2", "N2", null, null));
            Assert.AreEqual("5.00", MetricsUtility.CustomExpressionEvaluation(Data(), Options(), Params, s, "A+B", "N2", null, null));
        }

        [TestMethod]
        public void TestExpressionOnCompliance()
        {
            var s = Snap(3.0, 0.9, 2.0, 0.5);
            Assert.AreEqual("0.70", MetricsUtility.CustomExpressionEvaluation(Data(), Options(), Params, s, "(A+B)/2", "N2", null, null, false, true));
            Assert.AreEqual("70.0%", MetricsUtility.CustomExpressionEvaluation(Data(), Options(), Params, s, "(A+B)/2", "P1", null, null, false, true));
        }

        [TestMethod]
        public void TestGraphFormatIsAPlainNumber()
        {
            var s = Snap(3.0, 0.9, 2.0, 0.5);
            Assert.AreEqual("2.5", MetricsUtility.CustomExpressionEvaluation(Data(), Options(), Params, s, "(A+B)/2", "graph", null, null));
        }

        [TestMethod]
        public void TestSizingMeasureParameter()
        {
            var s = Snap(3.0, 0.9, 2.0, 0.5);
            Assert.AreEqual("500", MetricsUtility.CustomExpressionEvaluation(Data(), Options(b: "10151"), Params, s, "B/2", "N0", null, null));
        }

        [TestMethod]
        public void TestDivisionByZeroIsNoData()
        {
            var s = Snap(3.0, 0.9, 0.0, 0.0);
            Assert.AreEqual(Labels.NoData, MetricsUtility.CustomExpressionEvaluation(Data(), Options(), Params, s, "0.0/B", "N2", null, null), "NaN");
            Assert.AreEqual("0", MetricsUtility.CustomExpressionEvaluation(Data(), Options(), Params, s, "0.0/B", "graph", null, null));
        }

        [TestMethod]
        public void TestInvalidExpressionGivesNoData()
        {
            var s = Snap(3.0, 0.9, 2.0, 0.5);
            Assert.AreEqual(Labels.NoData, MetricsUtility.CustomExpressionEvaluation(Data(), Options(), Params, s, "A +* B", "N2", null, null));
            Assert.AreEqual("0", MetricsUtility.CustomExpressionEvaluation(Data(), Options(), Params, s, "A +* B", "graph", null, null));
            Assert.IsNull(MetricsUtility.CustomExpressionEvaluation(Data(), Options(), Params, s, "A +* B", "N2", null, null, true), "portfolio mode gives null");
        }

        [TestMethod]
        public void TestMissingMetricGivesNoData()
        {
            var s = Snap(3.0, 0.9, 2.0, 0.5);
            Assert.AreEqual(Labels.NoData, MetricsUtility.CustomExpressionEvaluation(Data(), Options(b: "10152"), Params, s, "A+B", "N2", null, null));
        }

        [TestMethod]
        public void TestDoubleEvaluation()
        {
            var s = Snap(3.0, 0.9, 2.0, 0.5);
            Assert.AreEqual(2.5, MetricsUtility.CustomExpressionDoubleEvaluation(Data(), Options(), Params, s, "(A+B)/2", null, null));
            Assert.AreEqual(0.7, MetricsUtility.CustomExpressionDoubleEvaluation(Data(), Options(), Params, s, "(A+B)/2", null, null, true).Value, 1e-9);
            Assert.IsNull(MetricsUtility.CustomExpressionDoubleEvaluation(Data(), Options(), Params, s, "A +* B", null, null));
        }

        [TestMethod]
        public void TestAggregatedEvaluation()
        {
            var s1 = Snap(3.0, 0.9, 2.0, 0.5);
            var s2 = Snap(1.0, 0.1, 1.0, 0.1);
            var snaps = new List<Snapshot> { s1, s2 };
            Assert.AreEqual("3.50", MetricsUtility.CustomExpressionEvaluationAggregated(Data(), Options(), Params, snaps, "A+B", "N2", null, null, "AVERAGE"));
            Assert.AreEqual("7.00", MetricsUtility.CustomExpressionEvaluationAggregated(Data(), Options(), Params, snaps, "A+B", "N2", null, null, "SUM"));
            Assert.AreEqual("7", MetricsUtility.CustomExpressionEvaluationAggregated(Data(), Options(), Params, snaps, "A+B", "graph", null, null, "SUM"));
            Assert.AreEqual(Labels.NoData, MetricsUtility.CustomExpressionEvaluationAggregated(Data(), Options(), Params, snaps, "A +* B", "N2", null, null, "AVERAGE"), "no valid value to average");
        }
    }
}
