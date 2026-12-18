using CastReporting.Domain;
using CastReporting.Reporting.Builder.BlockProcessing;
using CastReporting.Reporting.Block.Table;
using CastReporting.Reporting.Core.Languages;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.UnitTest.Blocks
{
    [TestClass]
    public class RulesListBlocksTests
    {
        [TestInitialize]
        public void Init()
        {
            Reporting.TestUtility.SetCulture("en-US");
        }

        private static Dictionary<string, string> O(params string[] kv) { return BlkData.Opts(kv); }

        private static ApplicationResult Qr(int key, double seed, int? totalChecks = -1)
        {
            var r = BlkData.Ar("quality-rules", key, "Rule " + key, seed);
            if (totalChecks != -1) r.DetailResult.ViolationRatio.TotalChecks = totalChecks;
            return r;
        }

        private static void SetRules(Snapshot s, params ApplicationResult[] rules)
        {
            s.TechnicalCriteriaResults.First().RulesViolation = rules.ToList();
        }

        private static BlkRules RulesDetails(params int[] keys)
        {
            return new BlkRules
            {
                RulesDetailsFunc = (d, bc, s) => keys.Select(k => new RuleDetails { Key = k, Href = "AED/rules/" + k, Name = "Rule " + k, CompoundedWeight = k % 10, Critical = k % 2 == 0 }).ToList()
            };
        }

        // ---------------- RULES_LIST_LARGEST_VARIATION ----------------

        private static ReportData RdVariation()
        {
            var rd = BlkData.Rd(true, null, RulesDetails(7424, 7425, 7430, 7431, 7432, 7433, 7435, 7434, 7436));
            // 7424: increases, 7425: decreases, 7430: only in current, 7431: only in previous,
            // 7432: current without total checks, 7433: both without total checks, 7435: no change
            SetRules(rd.CurrentSnapshot, Qr(7424, 10), Qr(7425, 2), Qr(7430, 5), Qr(7432, 4, null), Qr(7433, 3, null), Qr(7435, 4), Qr(7434, 3, null));
            SetRules(rd.PreviousSnapshot, Qr(7424, 4), Qr(7425, 6), Qr(7431, 6), Qr(7432, 4), Qr(7433, 3, null), Qr(7435, 4), Qr(7436, 3, null));
            return rd;
        }

        [TestMethod]
        public void RulesListLargestVariation_IncreaseAndDecrease()
        {
            var block = new RulesListLargestVariation();
            var rd = RdVariation();
            foreach (var variation in new[] { "increase", "decrease" })
            {
                foreach (var data in new[] { "number", "percent" })
                {
                    var t = block.Content(rd, O("VARIATION", variation, "DATA", data, "COUNT", "10"));
                    Assert.AreEqual(3, t.NbColumns, variation + data);
                    Assert.IsTrue(t.Data.Count() > 3, variation + data);
                }
            }
            var limited = block.Content(rd, O("VARIATION", "increase", "COUNT", "1"));
            Assert.AreEqual(2, limited.NbRows);
            var multi = block.Content(rd, O("BCID", "60017|60014", "COUNT", "-1"));
            Assert.IsTrue(multi.Data.Count() > 3);
            // nothing varies
            var rd2 = BlkData.Rd(true, null, RulesDetails(7424));
            SetRules(rd2.CurrentSnapshot, Qr(7424, 4));
            SetRules(rd2.PreviousSnapshot, Qr(7424, 4));
            Assert.IsTrue(block.Content(rd2, O()).Data.Contains(Labels.NoItem));
            // no previous snapshot
            var rd3 = BlkData.Rd(false, null, RulesDetails(7424));
            Assert.IsNotNull(block.Content(rd3, O()));
        }

        // ---------------- RULES_LIST_VIOLATIONS_BOOKMARKS (+ TABLE) ----------------

        [TestMethod]
        public void RulesListViolationsBookmarks_Variants()
        {
            var explorer = new BlkExplorer { Violations = new List<Violation>() };
            var rd = BlkData.Rd(true, explorer);
            foreach (TableBlock block in new TableBlock[] { new RulesListViolationsBookmarks(), new RulesListViolationsBookmarksTable() })
            {
                string name = block.GetType().Name;
                // rules without any violation to display
                var rule = rd.CurrentSnapshot.QualityRulesResults.First();
                var zero = BlkData.Rd(true, explorer);
                zero.CurrentSnapshot.QualityRulesResults = new List<ApplicationResult> { Qr(7424, 0) };
                var noViolation = block.Content(zero, O("METRICS", "7424"));
                Assert.IsTrue(noViolation.Data.Contains(Labels.NoViolation), name);
                var noViolationNoHeader = block.Content(zero, O("METRICS", "7424", "HEADER", "NO"));
                Assert.IsTrue(noViolationNoHeader.Data.Contains(Labels.NoViolation), name);
                // no rule selected
                var none = block.Content(rd, O("METRICS", "99999"));
                Assert.IsNotNull(none, name);
                var noneNoHeader = block.Content(rd, O("METRICS", "99999", "HEADER", "NO", "CRITICAL", "true", "OMG", "true"));
                Assert.IsNotNull(noneNoHeader, name);
                // unknown server version
                var old = BlkData.Rd(true, explorer);
                old.ServerVersion = "1.0.0-1";
                Assert.IsTrue(block.Content(old, O("METRICS", "7424")).Data.Contains(Labels.NoData), name);
                Assert.IsTrue(block.Content(old, O("METRICS", "7424", "HEADER", "NO")).Data.Contains(Labels.NoData), name);
                // bad domain
                var aad = BlkData.Rd(true, explorer);
                aad.Application.DomainType = "AAD";
                Assert.IsTrue(block.Content(aad, O("METRICS", "7424")).Data.Contains(Labels.BadDomain), name);
                Assert.IsTrue(block.Content(aad, O("METRICS", "7424", "HEADER", "NO")).Data.Contains(Labels.BadDomain), name);
                // a rule without name is ignored, rule descriptions
                var noName = new BlkRules { SpecificRuleFunc = (d, id) => new RuleDescription { Key = id, Name = null } };
                var rd2 = BlkData.Rd(true, explorer, noName);
                Assert.IsNotNull(block.Content(rd2, O("METRICS", "7424")), name);
                foreach (var desc in new[] { "simple", "full", "none" })
                    Assert.IsNotNull(block.Content(rd, O("METRICS", "7424", "DESC", desc, "COUNT", "2", "WITHCODELINES", "N")), name + desc);
            }
        }

        [TestMethod]
        public void QualityRuleViolationsBookmarks_NoItemAndBadDomain()
        {
            var block = new QualityRuleViolationsBookmarks();
            var explorer = new BlkExplorer { Violations = null };
            var rd = BlkData.Rd(true, explorer);
            Assert.IsTrue(block.Content(rd, O("ID", "7424")).Data.Contains(Labels.NoItem));
            explorer.Violations = new List<Violation>();
            Assert.IsTrue(block.Content(rd, O("ID", "7424", "DESC", "simple")).Data.Contains(Labels.NoItem));
            Assert.IsTrue(block.Content(rd, O("ID", "7424", "DESC", "full")).Data.Contains(Labels.NoItem));
            rd.Application.DomainType = "AAD";
            Assert.IsTrue(block.Content(rd, O("ID", "7424")).Data.Contains(Labels.BadDomain));
        }
    }
}
