using CastReporting.Domain;
using CastReporting.Reporting.Helper;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.UnitTest.Blocks
{
    [TestClass]
    public class GenericContentTests
    {
        [TestInitialize]
        public void Init()
        {
            Reporting.TestUtility.SetCulture("en-US");
        }

        private static readonly string[] Scopes = { "app", "mod", "tech", "modtech" };
        private static readonly string[] Kinds = { "metrics", "viol", "crit", "omg", "expr" };

        private static string KindType(string kind)
        {
            switch (kind)
            {
                case "viol": return "VIOLATIONS";
                case "crit": return "CRITICAL_VIOLATIONS";
                case "omg": return "OMG_TECHNICAL_DEBT";
                case "expr": return "CUSTOM_EXPRESSIONS";
                default: return "METRICS";
            }
        }

        /// <summary>Builds a layout (COL1, COL11, ROW1, ROW11) for a kind of content and a scope.</summary>
        private static Dictionary<string, string> Layout(string kind, string scope, string snaps, bool snapshotsAsDimension, string items = null, bool metricsAsDimension = true)
        {
            var dims = new List<string>();
            dims.Add(KindType(kind));
            if (kind != "metrics" && kind != "expr" && metricsAsDimension) dims.Add("METRICS");
            if (snapshotsAsDimension) dims.Add("SNAPSHOTS");
            if (scope == "mod" || scope == "modtech") dims.Add("MODULES");
            if (scope == "tech" || scope == "modtech") dims.Add("TECHNOLOGIES");
            while (dims.Count > 4) dims.Remove("METRICS");
            string[] keys = { "COL1", "COL11", "ROW1", "ROW11" };
            // the first dimension is a column, the following ones are rows first (a table needs at least ROW1)
            var order = new[] { 0, 2, 3, 1 };
            var o = new Dictionary<string, string>();
            for (int i = 0; i < dims.Count; i++) o[keys[order[i]]] = dims[i];
            if (!o.ContainsKey("ROW1")) o["ROW1"] = "SNAPSHOTS";
            o["SNAPSHOTS"] = snaps;
            o["METRICS"] = "60017|60014";
            if (kind == "expr")
            {
                o["CUSTOM_EXPRESSIONS"] = "a+b|a-b";
                o["PARAMS"] = "QR a QR b";
                o["a"] = "60017";
                o["b"] = "60014";
                o["FORMAT"] = "N1|N2";
            }
            if (items != null && kind != "metrics" && kind != "expr") o[KindType(kind)] = items;
            return o;
        }

        private static void AssertThrowsArgument(Action action, string message)
        {
            try
            {
                action();
            }
            catch (ArgumentException)
            {
                return;
            }
            Assert.Fail("ArgumentException expected: " + message);
        }

        [TestMethod]
        public void TypeAndItemNames()
        {
            var rd = BlkData.Rd();
            foreach (var t in new[] { "SNAPSHOTS", "METRICS", "MODULES", "TECHNOLOGIES", "VIOLATIONS", "CRITICAL_VIOLATIONS", "CUSTOM_EXPRESSIONS", "OMG_TECHNICAL_DEBT" })
                Assert.IsFalse(string.IsNullOrEmpty(GenericContent.GetTypeName(t)), t);
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => GenericContent.GetTypeName("BOGUS"));

            foreach (var i in new[] { "CURRENT", "PREVIOUS", "EVOL", "EVOL_PERCENT" })
                Assert.IsFalse(string.IsNullOrEmpty(GenericContent.GetItemName("SNAPSHOTS", i, rd)), i);
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => GenericContent.GetItemName("SNAPSHOTS", "BOGUS", rd));
            Assert.AreEqual("Total Quality Index", GenericContent.GetItemName("METRICS", "60017", rd));
            Assert.AreEqual("x", GenericContent.GetItemName("MODULES", "x", rd));
            Assert.AreEqual("x", GenericContent.GetItemName("TECHNOLOGIES", "x", rd));
            Assert.AreEqual("x", GenericContent.GetItemName("CUSTOM_EXPRESSIONS", "x", rd));
            foreach (var t in new[] { "VIOLATIONS", "CRITICAL_VIOLATIONS", "OMG_TECHNICAL_DEBT" })
            {
                foreach (var i in new[] { "ADDED", "REMOVED", "TOTAL" })
                    Assert.IsFalse(string.IsNullOrEmpty(GenericContent.GetItemName(t, i, rd)), t + i);
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => GenericContent.GetItemName(t, "BOGUS", rd));
            }
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => GenericContent.GetItemName("BOGUS", "x", rd));
        }

        [TestMethod]
        public void MatrixOfLayoutsWithTwoSnapshots()
        {
            var rd = BlkData.Rd();
            int nbTables = 0;
            foreach (var kind in Kinds)
            {
                foreach (var scope in Scopes)
                {
                    var configs = kind == "expr" ? new[] { "CURRENT|PREVIOUS|EVOL|EVOL_PERCENT" } : new[] { "CURRENT", "CURRENT|PREVIOUS|EVOL|EVOL_PERCENT", "PREVIOUS", "ALL" };
                    foreach (var snaps in configs)
                    {
                        foreach (var asDim in new[] { true, false })
                        {
                            foreach (var format in new[] { true, false })
                            {
                                if (kind == "expr" && !asDim) continue;
                                var opts = Layout(kind, scope, snaps, asDim);
                                var table = GenericContent.Content(rd, opts, format);
                                Assert.IsNotNull(table, kind + scope + snaps);
                                Assert.IsTrue(table.NbColumns > 0);
                                Assert.IsTrue(table.NbRows > 0);
                                Assert.IsTrue(table.Data.Count() >= table.NbColumns, "header");
                                nbTables++;
                            }
                        }
                    }
                }
            }
            Assert.IsTrue(nbTables > 100);
        }

        [TestMethod]
        public void MatrixOfLayoutsWithoutPreviousSnapshot()
        {
            var rd = BlkData.Rd(false);
            foreach (var kind in Kinds)
            {
                foreach (var scope in Scopes)
                {
                    foreach (var snaps in new[] { "CURRENT|PREVIOUS", "CURRENT|PREVIOUS|EVOL|EVOL_PERCENT", "PREVIOUS" })
                    {
                        foreach (var asDim in new[] { true, false })
                        {
                            if (kind == "expr" && (snaps == "PREVIOUS" || !asDim)) continue;
                            var opts = Layout(kind, scope, snaps, asDim);
                            var table = GenericContent.Content(rd, opts, true);
                            Assert.IsNotNull(table, kind + scope + snaps);
                        }
                    }
                }
            }
        }

        [TestMethod]
        public void BogusItemsThrow()
        {
            var rd = BlkData.Rd();
            foreach (var scope in Scopes)
            {
                // unknown snapshot parameter for grades and custom expressions
                var exprOpts = Layout("expr", scope, "BOGUS", false);
                AssertThrowsArgument(() => GenericContent.Content(rd, exprOpts, true), "expr" + scope);
                // for grades the exception is swallowed (the metric is removed from the table)
                var metricOpts = Layout("metrics", scope, "BOGUS", false);
                try { GenericContent.Content(rd, metricOpts, true); } catch (ArgumentException) { /* thrown by the row label only for some scopes */ }
                // unknown violations item
                foreach (var kind in new[] { "viol", "crit", "omg" })
                {
                    var opts = Layout(kind, scope, "CURRENT", true, "BOGUS", false);
                    AssertThrowsArgument(() => GenericContent.Content(rd, opts, true), kind + scope);
                }
            }
        }

        [TestMethod]
        public void DuplicatedItemsAreIgnored()
        {
            var rd = BlkData.Rd();
            foreach (var scope in Scopes)
            {
                foreach (var kind in new[] { "viol", "crit", "omg" })
                {
                    var opts = Layout(kind, scope, "CURRENT", true, "TOTAL|TOTAL", false);
                    Assert.IsNotNull(GenericContent.Content(rd, opts, true), kind + scope);
                    Assert.IsNotNull(GenericContent.Content(rd, opts, false), kind + scope);
                }
                // same snapshot twice for grades
                var metrics = Layout("metrics", scope, "CURRENT|CURRENT", false);
                Assert.IsNotNull(GenericContent.Content(rd, metrics, true), scope);
            }
        }

        [TestMethod]
        public void ViolationsAndCriticalViolationsTogetherReturnNull()
        {
            var rd = BlkData.Rd();
            foreach (var scope in Scopes)
            {
                var opts = new Dictionary<string, string>
                {
                    { "COL1", "VIOLATIONS" }, { "COL11", "CRITICAL_VIOLATIONS" }, { "ROW1", "METRICS" }, { "ROW11", "SNAPSHOTS" },
                    { "METRICS", "60017" }, { "SNAPSHOTS", "CURRENT" }
                };
                if (scope == "mod" || scope == "modtech") opts["ROW11"] = "MODULES";
                if (scope == "tech") opts["ROW11"] = "TECHNOLOGIES";
                if (scope == "modtech") { opts["ROW1"] = "MODULES"; opts["ROW11"] = "TECHNOLOGIES"; }
                Assert.IsNull(GenericContent.Content(rd, opts, true), scope);
            }
        }

        [TestMethod]
        public void ModulesAndTechnologiesSelection()
        {
            var rd = BlkData.Rd();
            // explicit modules and technologies, with CURRENT only, then PREVIOUS only
            foreach (var snaps in new[] { "CURRENT", "PREVIOUS", "CURRENT|PREVIOUS" })
            {
                var opts = Layout("metrics", "modtech", snaps, true);
                opts["MODULES"] = "M1";
                opts["TECHNOLOGIES"] = "Java";
                var table = GenericContent.Content(rd, opts, true);
                Assert.IsNotNull(table);
                Assert.IsTrue(table.Data.Any(_ => _.Trim() == "M1"), snaps);
                Assert.IsFalse(table.Data.Any(_ => _.Trim() == "M2"), snaps);
                Assert.IsFalse(table.Data.Any(_ => _.Trim() == "SQL"), snaps);
            }
            // modules and technologies with ALL (without SNAPSHOTS option the current snapshot is used)
            var all = Layout("metrics", "modtech", "CURRENT", true);
            all.Remove("SNAPSHOTS");
            all["MODULES"] = "ALL";
            all["TECHNOLOGIES"] = "ALL";
            var t2 = GenericContent.Content(rd, all, true);
            Assert.IsTrue(t2.Data.Any(_ => _.Trim() == "M2"));
            Assert.IsNotNull(t2);
            // ALL both snapshots, with a module only known in the previous snapshot
            rd.PreviousSnapshot.Modules = new List<Module> { BlkData.Mod(1), BlkData.Mod(3) };
            rd.PreviousSnapshot.Technologies = new[] { "Java", "Cobol" };
            var both = Layout("metrics", "modtech", "ALL", false);
            both["MODULES"] = "ALL";
            both["TECHNOLOGIES"] = "ALL";
            both["COL1"] = "METRICS";
            both["COL11"] = "SNAPSHOTS";
            both["SNAPSHOTS"] = "CURRENT|PREVIOUS|ALL";
            var t3 = GenericContent.Content(rd, both, true);
            Assert.IsTrue(t3.Data.Any(_ => _.Trim() == "M3"));
            Assert.IsTrue(t3.Data.Any(_ => _.Trim() == "Cobol"));
            // no SNAPSHOTS option at all with a previous snapshot only module, technologies defaults
            var onlyCol = new Dictionary<string, string> { { "COL1", "METRICS" }, { "ROW1", "MODULES" }, { "ROW11", "TECHNOLOGIES" }, { "METRICS", "60017" } };
            var t4 = GenericContent.Content(rd, onlyCol, true);
            Assert.IsNotNull(t4);
            var onlyPrevious = new Dictionary<string, string> { { "COL1", "METRICS" }, { "ROW1", "MODULES" }, { "METRICS", "60017" }, { "SNAPSHOTS", "PREVIOUS" }, { "MODULES", "M3" } };
            var t5 = GenericContent.Content(rd, onlyPrevious, true);
            Assert.IsNotNull(t5);
            var onlyPrevTechno = new Dictionary<string, string> { { "COL1", "METRICS" }, { "ROW1", "TECHNOLOGIES" }, { "METRICS", "60017" }, { "SNAPSHOTS", "PREVIOUS" } };
            Assert.IsNotNull(GenericContent.Content(rd, onlyPrevTechno, true));
        }

        [TestMethod]
        public void MetricsKeywordsAndStandardTags()
        {
            var expl = new BlkExplorer { StandardsRulesListFunc = (h, tag) => tag == "CWE" ? new List<string> { "7424" } : new List<string>() };
            var rd = BlkData.Rd(true, expl);
            // critical rules of the TQI
            rd.CurrentSnapshot.BusinessCriteriaResults.First(_ => _.Reference.Key == 60017).CriticalRulesViolation =
                new List<ApplicationResult> { BlkData.Ar("quality-rules", 7424, "Avoid using SQL queries inside a loop", 3) };
            // sizing of every type
            var sizing = rd.CurrentSnapshot.SizingMeasuresResults.ToList();
            foreach (var type in new[] { "technical-debt-statistics", "violation-statistics", "critical-violation-statistics", "run-time-statistics" })
                sizing.Add(BlkData.Ar(type, 20000 + sizing.Count, type, 2));
            rd.CurrentSnapshot.SizingMeasuresResults = sizing;
            foreach (var key in new[] { "HEALTH_FACTOR", "BUSINESS_CRITERIA", "TECHNICAL_CRITERIA", "CRITICAL_QUALITY_RULES", "QUALITY_RULES", "TECHNICAL_SIZING", "FUNCTIONAL_WEIGHT",
                "TECHNICAL_DEBT", "AIP", "ISO", "CISQ", "VIOLATION", "CRITICAL_VIOLATION", "RUN_TIME", "CWE" })
            {
                var list = GenericContent.BuildMetricsList(rd, new List<string> { key });
                Assert.IsNotNull(list, key);
            }
            Assert.AreEqual(5, GenericContent.BuildMetricsList(rd, new List<string> { "HEALTH_FACTOR" }).Count);
            CollectionAssert.AreEqual(new[] { "60017" }, GenericContent.BuildMetricsList(rd, new List<string> { "AIP" }));
            CollectionAssert.AreEqual(new[] { "1061000" }, GenericContent.BuildMetricsList(rd, new List<string> { "ISO" }));
            CollectionAssert.AreEqual(new[] { "1062100" }, GenericContent.BuildMetricsList(rd, new List<string> { "CISQ" }));
            CollectionAssert.AreEqual(new[] { "7424" }, GenericContent.BuildMetricsList(rd, new List<string> { "CWE" }));
            // no METRICS parameter: default health factors; with a keyword and the implicit metric
            var def = new Dictionary<string, string> { { "COL1", "METRICS" }, { "ROW1", "SNAPSHOTS" }, { "SNAPSHOTS", "CURRENT" } };
            Assert.IsNotNull(GenericContent.Content(rd, def, true));
            var implicitMetric = new Dictionary<string, string> { { "COL1", "SNAPSHOTS" }, { "ROW1", "SNAPSHOTS" }, { "METRICS", "HEALTH_FACTOR" } };
            Assert.IsNotNull(GenericContent.Content(rd, implicitMetric, true));
            var noMetric = new Dictionary<string, string> { { "COL1", "SNAPSHOTS" }, { "ROW1", "MODULES" } };
            Assert.IsNotNull(GenericContent.Content(rd, noMetric, true));
        }

        [TestMethod]
        public void CustomExpressionsMissingParametersThrow()
        {
            var rd = BlkData.Rd();
            var opts = new Dictionary<string, string> { { "COL1", "CUSTOM_EXPRESSIONS" }, { "ROW1", "SNAPSHOTS" }, { "CUSTOM_EXPRESSIONS", "a+b" } };
            // without PARAMS the evaluation of the expression fails
            Assert.ThrowsException<IndexOutOfRangeException>(() => GenericContent.Content(rd, opts, true));
            var noExpr = new Dictionary<string, string> { { "COL1", "CUSTOM_EXPRESSIONS" }, { "ROW1", "SNAPSHOTS" }, { "PARAMS", "QR a" }, { "a", "60017" } };
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => GenericContent.Content(rd, noExpr, true));
            var bogusType = new Dictionary<string, string> { { "COL1", "BOGUS" }, { "ROW1", "SNAPSHOTS" } };
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => GenericContent.Content(rd, bogusType, true));
        }

        [TestMethod]
        public void ComplianceGraphOptionsAndEvolutionsAndNoData()
        {
            var rd = BlkData.Rd();
            var opts = Layout("metrics", "app", "CURRENT|PREVIOUS", true);
            opts["COMPLIANCE"] = "true";
            var graph = GenericContent.Content(rd, opts, false);
            Assert.IsNotNull(graph.GraphOptions);
            Assert.AreEqual(100, graph.GraphOptions.AxisConfiguration.VerticalAxisMaximal);
            opts["SNAPSHOTS"] = "CURRENT|EVOL";
            Assert.IsNull(GenericContent.Content(rd, opts, false).GraphOptions);
            // compliance with modules and technologies and custom expressions
            foreach (var scope in Scopes)
            {
                var o = Layout("expr", scope, "CURRENT|PREVIOUS|EVOL|EVOL_PERCENT", true);
                o["COMPLIANCE"] = "true";
                Assert.IsNotNull(GenericContent.Content(rd, o, true));
                var m = Layout("metrics", scope, "CURRENT|PREVIOUS|EVOL", true);
                m["COMPLIANCE"] = "true";
                Assert.IsNotNull(GenericContent.Content(rd, m, true));
            }
            // unknown metric: the table has no data
            var unknown = new Dictionary<string, string> { { "COL1", "SNAPSHOTS" }, { "ROW1", "METRICS" }, { "METRICS", "99999" }, { "SNAPSHOTS", "CURRENT" } };
            var empty = GenericContent.Content(rd, unknown, true);
            Assert.IsTrue(empty.Data.Contains(CastReporting.Reporting.Core.Languages.Labels.NoItem));
        }
    }
}
