using CastReporting.Domain;
using CastReporting.Reporting.Builder.BlockProcessing;
using CastReporting.Reporting.Block.Table;
using CastReporting.Reporting.Core.Languages;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using Component = CastReporting.Domain.Component;

namespace CastReporting.UnitTest.Blocks
{
    [TestClass]
    public class TopBlocksTests
    {
        [TestInitialize]
        public void Init()
        {
            Reporting.TestUtility.SetCulture("en-US");
        }

        private static Dictionary<string, string> O(params string[] kv) { return BlkData.Opts(kv); }

        /// <summary>Critical and non critical rules violations for every business criterion, populated for the TQI.</summary>
        private static void PrepViolations(Snapshot s, double seed)
        {
            foreach (var bc in s.BusinessCriteriaResults)
            {
                bc.CriticalRulesViolation = new List<ApplicationResult>();
                bc.NonCriticalRulesViolation = new List<ApplicationResult>();
            }
            var tqi = s.BusinessCriteriaResults.First(_ => _.Reference.Key == 60017);
            tqi.CriticalRulesViolation = new List<ApplicationResult>
            {
                BlkData.Ar("quality-rules", 7424, "Critical A", seed, true),
                BlkData.Ar("quality-rules", 7425, "Critical B", seed / 2, true),
                BlkData.Ar("quality-rules", 7426, "Critical C", 0, true)
            };
            tqi.NonCriticalRulesViolation = new List<ApplicationResult>
            {
                BlkData.Ar("quality-rules", 7430, "Non critical A", seed),
                BlkData.Ar("quality-rules", 7431, "Non critical B", 0)
            };
        }

        private static ReportData RdViolations(BlkExplorer expl = null, bool withPrevious = true)
        {
            var rd = BlkData.Rd(withPrevious, expl);
            PrepViolations(rd.CurrentSnapshot, 10);
            if (rd.PreviousSnapshot != null) PrepViolations(rd.PreviousSnapshot, 4);
            return rd;
        }

        // ---------------- TOP_(NON_)CRITICAL_VIOLATIONS ----------------

        [TestMethod]
        public void TopViolations_WithAndWithoutResults()
        {
            foreach (var block in new TableBlock[] { new TopCriticalViolations(), new TopNonCriticalViolations() })
            {
                var rd = RdViolations();
                var all = block.Content(rd, O());
                Assert.AreEqual(2, all.NbColumns);
                Assert.IsTrue(all.NbRows >= 1);
                var byBc = block.Content(rd, O("BC-ID", "60017", "COUNT", "1"));
                Assert.IsTrue(byBc.Data.Count() >= 4);
                var byPar = block.Content(rd, O("PAR", "60017"));
                Assert.IsTrue(byPar.Data.Count() >= 4);
                // no business criteria results at all
                rd.CurrentSnapshot.BusinessCriteriaResults = null;
                var none = block.Content(rd, O());
                Assert.IsTrue(none.Data.Contains(Labels.NoItem));
            }
        }

        [TestMethod]
        public void TopViolationsEvolution_WithAndWithoutPrevious()
        {
            foreach (var block in new TableBlock[] { new TopCriticalViolationsEvolution(), new TopNonCriticalViolationsEvolution() })
            {
                foreach (var withPrevious in new[] { true, false })
                {
                    var rd = RdViolations(null, withPrevious);
                    var all = block.Content(rd, O());
                    Assert.AreEqual(5, all.NbColumns);
                    var byBc = block.Content(rd, O("BC-ID", "60017", "COUNT", "5"));
                    Assert.IsTrue(byBc.Data.Count() > 5);
                    var byPar = block.Content(rd, O("PAR", "60017"));
                    Assert.IsTrue(byPar.Data.Count() > 5);
                }
                var rd2 = RdViolations();
                rd2.CurrentSnapshot.BusinessCriteriaResults = null;
                var none = block.Content(rd2, O("PAR", "60017"));
                Assert.IsTrue(none.Data.Contains(Labels.NoItem));
                Assert.AreEqual(2, none.NbRows);
            }
        }

        // ---------------- METRIC_TOP_ARTEFACT and RULE_NAME_DESCRIPTION_TOPCRITVIOL ----------------

        [TestMethod]
        public void MetricTopArtefact_ArtefactsIndexAndNoItem()
        {
            var block = new CastReporting.Reporting.Block.Table.MetricTopArtifact();
            var expl = new BlkExplorer();
            expl.MetricTopArtefacts = new List<CastReporting.Domain.MetricTopArtifact>
            {
                new CastReporting.Domain.MetricTopArtifact { ObjectNameLocation = "loc1" },
                new CastReporting.Domain.MetricTopArtifact { ObjectNameLocation = "loc2" },
                new CastReporting.Domain.MetricTopArtifact { ObjectNameLocation = "loc3" }
            };
            var rd = RdViolations(expl);
            var t = block.Content(rd, O("COUNT", "2"));
            Assert.IsTrue(t.Data.Contains("loc1"));
            Assert.IsFalse(t.Data.Contains("loc3"));
            // an index larger than the default count extends the count
            var idx = block.Content(rd, O("IDX", "12"));
            Assert.IsNotNull(idx);
            var idx0 = block.Content(rd, O("IDX", "0", "PAR", "60017|abc"));
            Assert.AreEqual(1, idx0.Data.Count(_ => _.StartsWith("Sample Violating")));
            // no artefact
            expl.MetricTopArtefacts = new List<CastReporting.Domain.MetricTopArtifact>();
            var none = block.Content(rd, O());
            Assert.IsTrue(none.Data.Contains(Labels.NoItem));
            // no business criterion found
            var none2 = block.Content(rd, O("PAR", "99999"));
            Assert.IsTrue(none2.Data.Contains(Labels.NoItem));
        }

        [TestMethod]
        public void RulesDescriptionsOfTopCriticalViolations_Variants()
        {
            var block = new RulesDescriptionsOfTopCriticalViolations();
            var rd = RdViolations();
            var def = block.Content(rd, O());
            Assert.IsTrue(def.Data.Contains("Critical A"));
            Assert.IsTrue(def.Data.Contains("Description 7424"));
            var idx = block.Content(rd, O("IDX", "12"));
            Assert.IsFalse(idx.Data.Contains("Critical A"));
            var idx0 = block.Content(rd, O("IDX", "0", "COUNT", "3", "PAR", "60017|x"));
            Assert.IsTrue(idx0.Data.Contains("Critical A"));
            Assert.IsFalse(idx0.Data.Contains("Critical B"));
            Assert.IsNotNull(block.Content(rd, null));
            var rules = new BlkRules { SpecificRuleFunc = (d, id) => new RuleDescription { Key = id, Name = id, Remediation = " " } };
            var rd2 = RdViolations();
            rd2.RuleExplorer = rules;
            Assert.IsTrue(block.Content(rd2, O()).Data.Contains(CastReporting.Domain.Constants.No_Value));
            // unknown criterion
            var none = block.Content(rd, O("PAR", "99999"));
            Assert.AreEqual(2, none.Data.Count());
        }

        // ---------------- TOP_RISKIEST_COMPONENTS / TRANSACTIONS ----------------

        [TestMethod]
        public void TopRiskiestComponents_SourcesAndModules()
        {
            var block = new TopRiskiestComponents();
            var expl = new BlkExplorer();
            expl.Components.Add(new Component { Name = "C1", PropagationRiskIndex = 1234 });
            expl.ComponentsByModule.Add(new Component { Name = "MC1", PropagationRiskIndex = 5 });
            var rd = BlkData.Rd(true, expl);
            foreach (var src in new[] { "ARCH", "CHAN", "DOC", "PERF", "PROG", "ROB", "SEC", "MAIN", "TQI", "TRAN", "OTHER" })
            {
                var t = block.Content(rd, O("SRC", src, "COUNT", "3"));
                Assert.IsTrue(t.Data.Contains("C1"), src);
            }
            var module = block.Content(rd, O("MOD", "7"));
            Assert.IsTrue(module.Data.Contains("MC1"));
            var badModule = block.Content(rd, O("MOD", "abc"));
            Assert.IsTrue(badModule.Data.Contains("C1"));
            Assert.IsTrue(block.Content(rd, null).Data.Contains("1,234"));
            expl.Components = new List<Component>();
            Assert.IsTrue(block.Content(rd, O()).Data.Contains(Labels.NoItem));
            expl.Components = null;
            Assert.IsTrue(block.Content(rd, O()).Data.Contains(Labels.NoItem));
            rd.CurrentSnapshot = null;
            Assert.IsNull(block.Content(rd, O()));
        }

        [TestMethod]
        public void TopRiskiestTransactions_Sources()
        {
            var block = new TopRiskiestTransactions();
            var expl = new BlkExplorer();
            expl.Transactions.Add(new Transaction { Name = "T1", TransactionRiskIndex = 42 });
            var rd = BlkData.Rd(true, expl);
            Assert.IsTrue(block.Content(rd, O("SRC", "PERF")).Data.Contains("T1"));
            Assert.IsTrue(block.Content(rd, O("SRC", "ROB", "COUNT", "2")).Data.Contains("T1"));
            // no SEC business criterion in the snapshot: only the header
            Assert.AreEqual(2, block.Content(rd, O("SRC", "SEC")).Data.Count());
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => block.Content(rd, O("SRC", "BOGUS")));
            expl.Transactions.Clear();
            Assert.IsTrue(block.Content(rd, O("SRC", "PERF")).Data.Contains(Labels.NoItem));
        }

        // ---------------- PF_TOP_RISKIEST_APPS ----------------

        private static ReportData RdPortfolio(int nbApps)
        {
            var rd = BlkData.Rd(true);
            var apps = new List<Application>();
            var snaps = new List<Snapshot>();
            for (int i = 0; i < nbApps; i++)
            {
                var s1 = BlkData.Snap(10 + i, "S" + i, "V" + i, 5 + i);
                var s2 = BlkData.Snap(20 + i, "S" + i + "b", "V" + i, 7 + i);
                foreach (var bc in new[] { 60011, 60012, 60016 })
                {
                    s1.BusinessCriteriaResults = s1.BusinessCriteriaResults.Concat(new[] { BlkData.Ar("business-criteria", bc, "BC" + bc, 5 + i) }).ToList();
                    s2.BusinessCriteriaResults = s2.BusinessCriteriaResults.Concat(new[] { BlkData.Ar("business-criteria", bc, "BC" + bc, 6 + i) }).ToList();
                }
                var app = new Application { Name = "App" + i, Href = "AED/applications/" + (10 + i), Snapshots = new List<Snapshot> { s1, s2 }, Technologies = BlkData.Technos };
                apps.Add(app);
                snaps.Add(s2);
            }
            rd.Applications = apps.ToArray();
            rd.Snapshots = snaps.ToArray();
            return rd;
        }

        [TestMethod]
        public void PortfolioTopRiskiestApps_AllCriteria()
        {
            var block = new PortfolioTopRiskiestApps();
            var rd = RdPortfolio(3);
            foreach (var alt in new[] { "60012", "60014", "60013", "60016", "60011", "60017", "12345" })
            {
                var t = block.Content(rd, O("ALT", alt, "COUNT", "2"));
                Assert.AreEqual(4, t.NbColumns, alt);
                Assert.IsTrue(t.Data.Count() >= 4, alt);
            }
            // more rows requested than applications
            var many = block.Content(rd, O("COUNT", "20"));
            Assert.AreEqual(4, many.NbRows);
            // an application without snapshot is ignored
            rd.Applications = rd.Applications.Concat(new[] { new Application { Name = "Empty", Href = "AED/applications/99", Snapshots = new List<Snapshot>() } }).ToArray();
            var withEmpty = block.Content(rd, O("COUNT", "20"));
            Assert.AreEqual(4, withEmpty.NbRows);
            rd.Applications = null;
            Assert.IsNull(block.Content(rd, O()));
        }

        // ---------------- TECHNICAL_CRITERIA_RULES ----------------

        [TestMethod]
        public void TechnicalCriteriaRules_OptionsAndRules()
        {
            var block = new TechnicalCriteriaRules();
            var rd = RdViolations();
            Assert.ThrowsException<ArgumentException>(() => block.Content(rd, null));
            Assert.ThrowsException<ArgumentException>(() => block.Content(rd, O("BZID", "60017")));
            Assert.ThrowsException<ArgumentException>(() => block.Content(rd, O("TCID", "7424")));
            // the technical criterion must be one of the rules keys of the business criterion
            var tc = BlkData.Ar("technical-criteria", 7424, "Fake TC", 3);
            tc.RulesViolation = new List<ApplicationResult>
            {
                BlkData.Ar("quality-rules", 7425, "Rule with violations", 5),
                BlkData.Ar("quality-rules", 7426, "Rule without violation", 0)
            };
            rd.CurrentSnapshot.TechnicalCriteriaResults = rd.CurrentSnapshot.TechnicalCriteriaResults.Concat(new[] { tc }).ToList();
            var table = block.Content(rd, O("TCID", "7424", "BZID", "60017", "CNT", "5"));
            Assert.AreEqual(3, table.NbRows);
            Assert.IsTrue(table.Data.Contains("Description 7425"));
            var defaultCount = block.Content(rd, O("TCID", "7424", "BZID", "60017"));
            Assert.AreEqual(3, defaultCount.NbRows);
            // unknown business criterion or technical criterion: no item
            var none = block.Content(rd, O("TCID", "7424", "BZID", "99999"));
            Assert.IsTrue(none.Data.Contains(Labels.NoItem));
            var none2 = block.Content(rd, O("TCID", "99999", "BZID", "60017"));
            Assert.IsTrue(none2.Data.Contains(Labels.NoItem));
        }
    }
}
