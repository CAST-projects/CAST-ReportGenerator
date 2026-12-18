using CastReporting.Domain;
using CastReporting.Reporting.Block.Table;
using CastReporting.Reporting.Core.Languages;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.UnitTest.Blocks
{
    [TestClass]
    public class SimpleTableBlocksTests
    {
        [TestInitialize]
        public void Init()
        {
            Reporting.TestUtility.SetCulture("en-US");
        }

        private static Dictionary<string, string> O(params string[] kv) { return BlkData.Opts(kv); }

        // ---------------- OMG_TECHNICAL_DEBT_EVOLUTION ----------------

        [TestMethod]
        public void OmgEvolution_UnknownIndexGivesNoData()
        {
            var table = new OmgTechnicalDebtEvolution().Content(BlkData.Rd(), O());
            Assert.AreEqual(Labels.NoData, table.Data.Single());
            Assert.IsTrue(table.HasColumnHeaders);
        }

        [TestMethod]
        public void OmgEvolution_TqiAndCisqVariants()
        {
            var block = new OmgTechnicalDebtEvolution();
            var table = block.Content(BlkStd.Rd(), O("ID", "AIP"));
            Assert.IsTrue(table.Data.Contains("Programming Practices"));
            var detail = block.Content(BlkStd.Rd(), O("ID", "CISQ", "MORE", "true"));
            Assert.IsTrue(detail.Data.Contains("CISQ-Security"));
            Assert.IsTrue(detail.Data.Contains("    Secure Coding"));
            // index without technical criteria
            var rules = new BlkRules();
            var rd = BlkStd.Rd(true, null, rules);
            rules.ContributorsFunc = (d, k, s) => new List<Contributor>();
            var noRules = block.Content(rd, O("ID", "CISQ"));
            Assert.IsTrue(noRules.Data.Contains(Labels.NoRules));
            var noRulesDetail = block.Content(rd, O("ID", "CISQ", "MORE", "true", "EVOLUTION", "false", "HEADER", "NO"));
            Assert.IsTrue(noRulesDetail.Data.Contains(Labels.NoRules) || noRulesDetail.Data.Count() > 0);
            // no previous snapshot
            var noPrev = block.Content(BlkStd.Rd(false), O("ID", "CISQ"));
            Assert.AreEqual(2, noPrev.NbColumns);
        }

        [TestMethod]
        public void OmgEvolution_OldServerWithDetail()
        {
            var rd = BlkStd.Rd();
            rd.ServerVersion = "1.0.0-1";
            var table = new OmgTechnicalDebtEvolution().Content(rd, O("ID", "CISQ", "MORE", "true"));
            Assert.IsTrue(table.Data.Contains(Labels.NoData));
        }

        // ---------------- QUALITY_RULE_VIOLATIONS ----------------

        private static Violation Viol(string name, string status)
        {
            return new Violation
            {
                Component = new Component { Name = name, ShortName = "s" + name, Href = "AED/components/1/snapshots/6", PropagationRiskIndex = 12 },
                Diagnosis = new Diagnosis { Status = status }
            };
        }

        [TestMethod]
        public void QualityRuleViolations_VariantsOfDomainAndResults()
        {
            var block = new QualityRuleViolations();
            var expl = new BlkExplorer();
            expl.Violations.Add(Viol("A", "added"));
            var rd = BlkData.Rd(true, expl);
            var table = block.Content(rd, O("ID", "7424", "NAME", "SHORT"));
            Assert.AreEqual(3, table.NbColumns);
            Assert.IsTrue(table.Data.Contains("sA"));
            Assert.IsTrue(table.Data.Contains("added"));

            var previous = block.Content(rd, O("ID", "7424", "SNAPSHOT", "PREVIOUS", "BCID", "60017"));
            Assert.AreEqual(1, previous.NbColumns);
            Assert.IsTrue(previous.Data.Contains("A"));

            var noPrev = BlkData.Rd(false, expl);
            var tPrevMissing = block.Content(noPrev, O("ID", "7424", "SNAPSHOT", "PREVIOUS"));
            Assert.IsTrue(tPrevMissing.Data.Contains(CastReporting.Domain.Constants.No_Data));

            // no violation: no item (with the status and PRI columns)
            expl.Violations = new List<Violation>();
            var empty = block.Content(rd, O("ID", "7424"));
            Assert.IsTrue(empty.Data.Contains(Labels.NoItem));
            // null list
            expl.Violations = null;
            var nullList = block.Content(rd, O("ID", "7424"));
            Assert.IsTrue(nullList.Data.Contains(Labels.NoItem));

            rd.Application.DomainType = "AAD";
            var aad = block.Content(rd, O("ID", "7424"));
            Assert.AreEqual(Labels.BadDomain, aad.Data.Last());
        }

        // ---------------- RULE_IMPROVEMENT_OPPORTUNITY ----------------

        [TestMethod]
        public void RuleImprovementOpportunity_OrdersAndDefaults()
        {
            var block = new RuleImprovementOpportunity();
            foreach (var snap in new[] { BlkData.Rd(true), BlkData.Rd(false) })
            {
                foreach (var s in new[] { snap.CurrentSnapshot, snap.PreviousSnapshot })
                {
                    if (s == null) continue;
                    var bc = s.BusinessCriteriaResults.First(_ => _.Reference.Key == 60017);
                    bc.CriticalRulesViolation = new List<ApplicationResult> { BlkData.Ar("quality-rules", 7424, "Rule A", s.Id == 6 ? 10 : 4, true), BlkData.Ar("quality-rules", 7425, "Rule B", 5, true) };
                    bc.NonCriticalRulesViolation = new List<ApplicationResult> { BlkData.Ar("quality-rules", 7430, "Rule C", 2) };
                }
                // without COUNT, C: default number of results and order 0
                var def = block.Content(snap, O("PAR", "60017"));
                Assert.AreEqual(7, def.NbColumns);
                Assert.IsTrue(def.NbRows > 1);
                foreach (var order in new[] { "0", "1", "2", "3" })
                {
                    var t = block.Content(snap, O("PAR", "60017", "COUNT", "5", "C", order, "COMPLIANCE", "true"));
                    Assert.AreEqual(8, t.NbColumns);
                }
            }
            // no result for the current snapshot
            var rd = BlkData.Rd(false);
            rd.CurrentSnapshot.BusinessCriteriaResults = new List<ApplicationResult>();
            var none = block.Content(rd, O("PAR", "60017", "COMPLIANCE", "true"));
            Assert.AreEqual(1, none.NbRows);
            Assert.IsNotNull(none.Data);
            rd.CurrentSnapshot.BusinessCriteriaResults = null;
            var none2 = block.Content(rd, O("PAR", "60017", "COMPLIANCE", "true"));
            Assert.IsNotNull(none2.Data);
            var header = block.Content(BlkData.Rd(), O());
            Assert.AreEqual(1, header.NbRows);
        }

        // ---------------- TECHNO_LOC_EVOLUTION ----------------

        private static void SetTechnos(Snapshot s, params string[] technos)
        {
            s.Technologies = technos;
            var loc = s.SizingMeasuresResults.First(_ => _.Reference.Key == BlkData.Loc);
            loc.TechnologyResult = technos.Select((t, i) => new TechnologyResult { Technology = t, DetailResult = new ResultDetail { Value = 1000 * (i + 1) } }).ToArray();
        }

        [TestMethod]
        public void TechnoLoCEvolution_WithDifferentTechnologiesBetweenSnapshots()
        {
            var block = new TechnoLoCEvolution();
            var rd = BlkData.Rd();
            SetTechnos(rd.CurrentSnapshot, "Java", "SQL", "Perl");
            SetTechnos(rd.PreviousSnapshot, "Java", "Cobol");
            var table = block.Content(rd, O("COUNT", "10"));
            Assert.AreEqual(5, table.NbColumns);
            Assert.IsTrue(table.Data.Contains("SQL"));
            Assert.IsTrue(table.Data.Contains("Perl"));
            Assert.IsTrue(table.Data.Contains("Cobol"));
            Assert.AreEqual(5, table.NbRows);
            // default count, without previous snapshot
            var rd2 = BlkData.Rd(false);
            var t2 = block.Content(rd2, null);
            Assert.AreEqual(3, t2.NbRows);
        }

        [TestMethod]
        public void TechnoLoCEvolution_NoCurrentSnapshot()
        {
            var rd = BlkData.Rd(false);
            rd.CurrentSnapshot = null;
            var table = new TechnoLoCEvolution().Content(rd, O());
            Assert.AreEqual(1, table.NbRows);
        }
    }
}
