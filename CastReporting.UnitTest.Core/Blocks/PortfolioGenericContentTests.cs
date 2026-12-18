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
    public class PortfolioGenericContentTests
    {
        [TestInitialize]
        public void Init()
        {
            Reporting.TestUtility.SetCulture("en-US");
        }

        private static readonly string[] Scopes = { "portfolio", "apps", "technos", "appstech" };

        private static ReportData RdPortfolio()
        {
            var rd = BlkData.Rd(true);
            var apps = new List<Application>();
            var techs = new[] { new[] { "Java", "SQL" }, new[] { "Java" }, new[] { "SQL" } };
            for (int i = 0; i < 3; i++)
            {
                var older = BlkData.Snap(40 + i, "Old" + i, "V0", 3 + i);
                var s = BlkData.Snap(50 + i, "S" + i, "V" + i, 5 + i);
                BlkStd.AllBcs(older, 3 + i);
                BlkStd.AllBcs(s, 5 + i);
                foreach (var snap in new[] { older, s })
                {
                    snap.SizingMeasuresResults = snap.SizingMeasuresResults.Concat(new[]
                    {
                        BlkData.Ar("technical-debt-statistics", 68001, "Technical debt", 3 + i),
                        BlkData.Ar("violation-statistics", 67011, "Violations", 3 + i),
                        BlkData.Ar("critical-violation-statistics", 67012, "Critical violations", 3 + i),
                        BlkData.Ar("run-time-statistics", 30001, "Run time", 3 + i)
                    }).ToList();
                    snap.BusinessCriteriaResults = snap.BusinessCriteriaResults.Concat(new[]
                    {
                        BlkData.Ar("business-criteria", 1061000, "ISO-5055", 3 + i),
                        BlkData.Ar("business-criteria", 1062100, "CISQ", 3 + i)
                    }).ToList();
                }
                s.Technologies = techs[i];
                older.Technologies = techs[i];
                foreach (var snap in new[] { older, s })
                {
                    var tqi = snap.BusinessCriteriaResults.First(_ => _.Reference.Key == 60017);
                    tqi.CriticalRulesViolation = new List<ApplicationResult> { BlkData.Ar("quality-rules", 7424, "Rule A", 4 + i, true) };
                    tqi.NonCriticalRulesViolation = new List<ApplicationResult> { BlkData.Ar("quality-rules", 7430, "Rule B", 2) };
                }
                apps.Add(new Application { Name = "App" + i, Href = "AED/applications/" + (50 + i), Snapshots = new List<Snapshot> { older, s }, Technologies = s.Technologies });
            }
            rd.Applications = apps.ToArray();
            rd.Snapshots = apps.Select(_ => _.Snapshots.Last()).ToArray();
            return rd;
        }

        private static Dictionary<string, string> Layout(string kind, string scope, bool kindInColumns, string metricsOption = "60017")
        {
            var o = new Dictionary<string, string>();
            // the scope dimensions
            var scopeDims = new List<KeyValuePair<string, string>>();
            switch (scope)
            {
                case "portfolio": scopeDims.Add(new KeyValuePair<string, string>("APPLICATIONS", "ALL")); break;
                case "apps": scopeDims.Add(new KeyValuePair<string, string>("APPLICATIONS", "EACH")); break;
                case "technos": scopeDims.Add(new KeyValuePair<string, string>("TECHNOLOGIES", "EACH")); break;
                default:
                    scopeDims.Add(new KeyValuePair<string, string>("APPLICATIONS", "EACH"));
                    scopeDims.Add(new KeyValuePair<string, string>("TECHNOLOGIES", "EACH"));
                    break;
            }
            string kindType; string kindItems;
            switch (kind)
            {
                case "metrics": kindType = "METRICS"; kindItems = metricsOption; break;
                case "viol": kindType = "VIOLATIONS"; kindItems = "TOTAL|ADDED|REMOVED"; break;
                case "crit": kindType = "CRITICAL_VIOLATIONS"; kindItems = "TOTAL|ADDED|REMOVED"; break;
                case "omg": kindType = "OMG_TECHNICAL_DEBT"; kindItems = "TOTAL|ADDED|REMOVED"; break;
                default: kindType = "CUSTOM_EXPRESSIONS"; kindItems = "a+b|a-b"; break;
            }
            var cols = new List<KeyValuePair<string, string>>();
            var rows = new List<KeyValuePair<string, string>>();
            var kindDim = new KeyValuePair<string, string>(kindType, kindItems);
            if (kindInColumns) { cols.Add(kindDim); rows.AddRange(scopeDims); }
            else { cols.AddRange(scopeDims); rows.Add(kindDim); }
            if (cols.Count > 0) { o["COL1"] = cols[0].Key; o[cols[0].Key] = cols[0].Value; }
            if (cols.Count > 1) { o["COL11"] = cols[1].Key; o[cols[1].Key] = cols[1].Value; }
            if (rows.Count > 0) { o["ROW1"] = rows[0].Key; o[rows[0].Key] = rows[0].Value; }
            if (rows.Count > 1) { o["ROW11"] = rows[1].Key; o[rows[1].Key] = rows[1].Value; }
            if (kind == "viol" || kind == "crit" || kind == "omg") { o["METRICS"] = kind == "omg" ? "ISO" : "60017"; }
            if (kind == "expr")
            {
                o["PARAMS"] = "QR a QR b";
                o["a"] = "60017";
                o["b"] = "60014";
                o["FORMAT"] = "N1|N2";
                o["AGGREGATORS"] = "AVERAGE|SUM";
            }
            return o;
        }

        [TestMethod]
        public void MatrixOfKindsScopesAndLayouts()
        {
            var rd = RdPortfolio();
            foreach (var kind in new[] { "metrics", "viol", "crit", "omg" })
            {
                foreach (var scope in Scopes)
                {
                    foreach (var inColumns in new[] { false, true })
                    {
                        foreach (var format in new[] { true, false })
                        {
                            var o = Layout(kind, scope, inColumns);
                            TableDefinition t = null;
                            try { t = PortfolioGenericContent.Content(rd, o, format); }
                            catch (Exception e) { Assert.Fail(kind + "/" + scope + "/" + inColumns + "/" + format + ": " + e); }
                            Assert.IsNotNull(t, kind + scope);
                            Assert.IsTrue(t.Data.Any(), kind + scope);
                        }
                    }
                }
            }
        }

        [TestMethod]
        public void MatrixOfExpressionsAndGraphFormat()
        {
            var rd = RdPortfolio();
            foreach (var scope in Scopes)
            {
                foreach (var format in new[] { true, false })
                {
                    var t = PortfolioGenericContent.Content(rd, Layout("expr", scope, false), format);
                    Assert.IsNotNull(t, scope);
                }
            }
            var noAgg = Layout("expr", "apps", true);
            noAgg.Remove("AGGREGATORS");
            noAgg["FORMAT"] = "N1";
            Assert.IsNotNull(PortfolioGenericContent.Content(rd, noAgg, true));
        }

        [TestMethod]
        public void MetricsGroupsAndAggregators()
        {
            var rd = RdPortfolio();
            // default metrics (health factors) when no parameter is given
            var o = new Dictionary<string, string> { { "COL1", "METRICS" }, { "ROW1", "APPLICATIONS" }, { "APPLICATIONS", "EACH" } };
            Assert.IsNotNull(PortfolioGenericContent.Content(rd, o, true));
            foreach (var group in new[] { "HEALTH_FACTOR", "BUSINESS_CRITERIA", "TECHNICAL_CRITERIA", "CRITICAL_QUALITY_RULES", "QUALITY_RULES", "TECHNICAL_SIZING", "FUNCTIONAL_WEIGHT", "TECHNICAL_DEBT", "VIOLATION", "CRITICAL_VIOLATION", "RUN_TIME", "ISO", "CISQ", "AIP", "60017|60014" })
            {
                foreach (var agg in new[] { null, "AVERAGE", "SUM|AVERAGE", "SUM" })
                {
                    var opts = new Dictionary<string, string> { { "COL1", "METRICS" }, { "METRICS", group }, { "ROW1", "APPLICATIONS" }, { "APPLICATIONS", "ALL" } };
                    if (agg != null) opts["AGGREGATORS"] = agg;
                    try { Assert.IsNotNull(PortfolioGenericContent.Content(rd, opts, true), group + agg); }
                    catch (ArgumentOutOfRangeException) when (group == "ISO" || group == "CISQ") { /* no aggregator for these groups */ }
                }
                // implicit metrics (violations on a list of metrics keeps only the first one)
                var impl = new Dictionary<string, string> { { "COL1", "VIOLATIONS" }, { "METRICS", group + "|60014" }, { "ROW1", "APPLICATIONS" }, { "APPLICATIONS", "EACH" } };
                try { PortfolioGenericContent.Content(rd, impl, true); }
                catch (System.ArgumentException) { /* the same metric twice in the list */ }
                catch (FormatException) { /* a group of metrics which is not numeric */ }
            }
            // implicit default metric: the TQI
            var nometric = new Dictionary<string, string> { { "COL1", "VIOLATIONS" }, { "ROW1", "APPLICATIONS" }, { "APPLICATIONS", "ALL" } };
            Assert.IsNotNull(PortfolioGenericContent.Content(rd, nometric, true));
            var oneApp = new Dictionary<string, string> { { "COL1", "METRICS" }, { "METRICS", "60017" }, { "ROW1", "APPLICATIONS" }, { "APPLICATIONS", "App1|App2" } };
            Assert.IsNotNull(PortfolioGenericContent.Content(rd, oneApp, true));
            var tech = new Dictionary<string, string> { { "COL1", "METRICS" }, { "METRICS", "60017" }, { "ROW1", "TECHNOLOGIES" }, { "TECHNOLOGIES", "Java|SQL" } };
            Assert.IsNotNull(PortfolioGenericContent.Content(rd, tech, true));
        }

        [TestMethod]
        public void DuplicatedKindItemsAndUnknownItems()
        {
            var rd = RdPortfolio();
            foreach (var kind in new[] { "viol", "crit", "omg" })
            {
                foreach (var scope in Scopes)
                {
                    var o = Layout(kind, scope, false);
                    var key = kind == "viol" ? "VIOLATIONS" : kind == "crit" ? "CRITICAL_VIOLATIONS" : "OMG_TECHNICAL_DEBT";
                    o[key] = "TOTAL|TOTAL|ADDED";
                    Assert.IsNotNull(PortfolioGenericContent.Content(rd, o, true), kind + scope);
                    o[key] = "BOGUS";
                    try { PortfolioGenericContent.Content(rd, o, true); Assert.Fail("no exception " + kind + scope); }
                    catch (ArgumentException) { }
                }
            }
            // two metrics with the same name give the same key in the results: the metric is removed
            foreach (var app in rd.Applications)
                foreach (var snap in app.Snapshots)
                    snap.BusinessCriteriaResults.First(_ => _.Reference.Key == 60014).Reference.Name = "Total Quality Index";
            foreach (var kind in new[] { "metrics", "viol", "crit", "omg" })
            {
                foreach (var scope in Scopes)
                {
                    foreach (var inColumns in new[] { false, true })
                    {
                        var o = Layout(kind, scope, inColumns, "60017|60014");
                        if (kind != "metrics")
                        {
                            string slot = o.ContainsKey("ROW11") ? "COL11" : "ROW11";
                            o[slot] = "METRICS";
                            o["METRICS"] = "60017|60014";
                        }
                        foreach (var format in new[] { true, false })
                        {
                            try { Assert.IsNotNull(PortfolioGenericContent.Content(rd, o, format), kind + scope); }
                            catch (ArgumentException) { /* duplicated metric in the list of metrics */ }
                        }
                    }
                }
            }
            // unknown metrics
            foreach (var scope in Scopes)
            {
                var o = Layout("metrics", scope, false, "60017|60014");
                Assert.IsNotNull(PortfolioGenericContent.Content(rd, o, true), scope);
                var o2 = Layout("metrics", scope, true, "60014");
                Assert.IsNotNull(PortfolioGenericContent.Content(rd, o2, false), scope);
            }
            // unknown types
            var bogus = new Dictionary<string, string> { { "COL1", "BOGUS" }, { "ROW1", "METRICS" } };
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => PortfolioGenericContent.Content(rd, bogus, true));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => PortfolioGenericContent.GetTypeName("BOGUS"));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => PortfolioGenericContent.GetItemName("BOGUS", "x", rd));
            foreach (var type in new[] { "VIOLATIONS", "CRITICAL_VIOLATIONS", "OMG_TECHNICAL_DEBT" })
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => PortfolioGenericContent.GetItemName(type, "BOGUS", rd), type);
            // custom expressions require parameters and items
            var noParam = new Dictionary<string, string> { { "COL1", "CUSTOM_EXPRESSIONS" }, { "ROW1", "APPLICATIONS" } };
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => PortfolioGenericContent.Content(rd, noParam, true));
            // violations and critical violations together are functionally impossible, whatever the scope
            foreach (var scope in new[] { "apps", "technos", "appstech" })
            {
                var o = Layout("viol", scope, false);
                o["ROW11"] = "CRITICAL_VIOLATIONS";
                o["CRITICAL_VIOLATIONS"] = "TOTAL";
                if (scope == "appstech") { o.Remove("ROW11"); o["COL11"] = "CRITICAL_VIOLATIONS"; }
                Assert.IsNull(PortfolioGenericContent.Content(rd, o, true), scope);
            }
            // violations and critical violations together are functionally impossible
            var both = new Dictionary<string, string> { { "COL1", "VIOLATIONS" }, { "ROW1", "CRITICAL_VIOLATIONS" }, { "METRICS", "60017" } };
            Assert.IsNull(PortfolioGenericContent.Content(rd, both, true));
        }

        [TestMethod]
        public void TypeAndItemNames()
        {
            var rd = RdPortfolio();
            foreach (var type in new[] { "METRICS", "APPLICATIONS", "VIOLATIONS", "CRITICAL_VIOLATIONS", "TECHNOLOGIES", "CUSTOM_EXPRESSIONS", "OMG_TECHNICAL_DEBT" })
                Assert.IsNotNull(PortfolioGenericContent.GetTypeName(type), type);
            foreach (var item in new[] { "TOTAL", "ADDED", "REMOVED" })
            {
                foreach (var type in new[] { "VIOLATIONS", "CRITICAL_VIOLATIONS", "OMG_TECHNICAL_DEBT" })
                    Assert.IsFalse(string.IsNullOrEmpty(PortfolioGenericContent.GetItemName(type, item, rd)), type + item);
            }
            Assert.AreEqual("App1", PortfolioGenericContent.GetItemName("APPLICATIONS", "App1", rd));
            Assert.AreEqual("Java", PortfolioGenericContent.GetItemName("TECHNOLOGIES", "Java", rd));
            Assert.AreEqual("a+b", PortfolioGenericContent.GetItemName("CUSTOM_EXPRESSIONS", "a+b", rd));
            Assert.AreEqual("Total Quality Index", PortfolioGenericContent.GetItemName("METRICS", "60017", rd));
            Assert.AreEqual(CastReporting.Domain.Constants.No_Value, PortfolioGenericContent.GetItemName("METRICS", "99999", rd));
        }

        [TestMethod]
        public void ApplicationSnapshotsHelpers()
        {
            var rd = RdPortfolio();
            var last = new Dictionary<Application, Snapshot>();
            PortfolioGenericContent.BuildApplicationSnapshots(last, rd);
            Assert.AreEqual(3, last.Count);
            Assert.IsTrue(last.Values.All(_ => _.Name.StartsWith("S")));
            // previous quarter: the snapshots are dated in 2017, the previous one of an application with only recent snapshots does not exist
            var prev = new Dictionary<Application, Snapshot>();
            PortfolioGenericContent.BuildApplicationPreviousQuarterSnapshots(prev, rd);
            Assert.AreEqual(3, prev.Count);
            rd.Applications[0].Snapshots = new List<Snapshot> { BlkData.Snap(77, "Future", "V", 1, (DateTime.Now.AddDays(5) - new DateTime(1970, 1, 1)).TotalMilliseconds) };
            var prev2 = new Dictionary<Application, Snapshot>();
            PortfolioGenericContent.BuildApplicationPreviousQuarterSnapshots(prev2, rd);
            Assert.AreEqual(2, prev2.Count);
        }
    }
}
