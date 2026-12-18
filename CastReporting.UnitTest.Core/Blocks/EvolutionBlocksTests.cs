using CastReporting.Domain;
using CastReporting.Reporting.Block.Table;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.UnitTest.Blocks
{
    [TestClass]
    public class EvolutionBlocksTests
    {
        [TestInitialize]
        public void Init()
        {
            Reporting.TestUtility.SetCulture("en-US");
        }

        private static Dictionary<string, string> O(params string[] kv) { return BlkData.Opts(kv); }

        // ---------------- OMG_TECHNICAL_DEBT_RULES_EVOLUTION ----------------

        [TestMethod]
        public void OmgRules_UnknownDefaultStandardGivesNoRules()
        {
            var table = new OmgTechnicalDebtRulesEvolution().Content(BlkStd.Rd(), O());
            Assert.AreEqual(4, table.NbColumns);
            Assert.IsTrue(table.Data.Contains(CastReporting.Reporting.Core.Languages.Labels.NoRules));
        }

        [TestMethod]
        public void OmgRules_UnknownNumericIdGivesNoData()
        {
            var table = new OmgTechnicalDebtRulesEvolution().Content(BlkStd.Rd(), O("ID", "99999", "HEADER", "NO"));
            Assert.AreEqual(1, table.NbColumns);
            Assert.IsFalse(table.HasColumnHeaders);
            Assert.AreEqual(CastReporting.Reporting.Core.Languages.Labels.NoData, table.Data.Single());
        }

        [TestMethod]
        public void OmgRules_BusinessCriteriaWithRulesAndDescriptions()
        {
            var rd = BlkStd.Rd();
            var table = new OmgTechnicalDebtRulesEvolution().Content(rd, O("ID", "60017", "DESC", "true"));
            Assert.AreEqual(7, table.NbColumns);
            Assert.IsTrue(table.Data.Contains("Secure Coding"));
            Assert.IsTrue(table.Data.Contains("    Rule 7425"));
            Assert.IsTrue(table.Data.Contains("Rationale"));
            Assert.IsTrue(table.Data.Contains("Description 7424"));

            // rules without rationale: empty description cells
            var rules = new BlkRules { SpecificRuleFunc = (d, id) => new RuleDescription { Key = id, Name = id, Rationale = "  " } };
            var table2 = new OmgTechnicalDebtRulesEvolution().Content(BlkStd.Rd(true, null, rules), O("ID", "60017", "DESC", "true"));
            Assert.AreEqual(7, table2.NbColumns);
            Assert.IsFalse(table2.Data.Contains("Description 7424"));
        }

        [TestMethod]
        public void OmgRules_NameWithIndexSuffixAndShortNameLookup()
        {
            var table = new OmgTechnicalDebtRulesEvolution().Content(BlkStd.Rd(), O("ID", "1062200"));
            // the "-Index" suffix is removed from the first header
            Assert.AreEqual("Quality", table.Data.First());
            Assert.IsTrue(table.Data.Contains("Programming Practices"));
        }

        [TestMethod]
        public void OmgRules_TechnicalCriterionWithoutRules()
        {
            foreach (var desc in new[] { "false", "true" })
            {
                var rd = BlkStd.Rd(true);
                ((BlkRules)rd.RuleExplorer).ContributorsFunc = (d, key, sid) => key == "60017" ? BlkStd.Contribs(61001) : new List<Contributor>();
                var table = new OmgTechnicalDebtRulesEvolution().Content(rd, O("ID", "60017", "DESC", desc));
                Assert.IsTrue(table.Data.Contains("Programming Practices"));
                Assert.IsTrue(table.Data.Contains(CastReporting.Reporting.Core.Languages.Labels.NoRules));
            }
        }

        // ---------------- QUALITY_TAGS_RULES_EVOLUTION ----------------

        [TestMethod]
        public void TagsRules_BusinessCriteriaWithSortingLimitAndDescription()
        {
            var block = new QualityTagsRulesEvolution();
            foreach (var sort in new[] { "asc", "desc", "false" })
            {
                var table = block.Content(BlkStd.Rd(), O("STD", "60017", "COMPLIANCE", "true", "SORTBYCOMPLIANCE", sort, "DESC", "true", "NOVIOLATIONS", "false"));
                Assert.IsTrue(table.Data.Contains("Programming Practices"), sort);
                Assert.IsFalse(table.Data.Contains("No violation TC"), sort);
            }
            // limit reached on TC and rules rows
            var limited = block.Content(BlkStd.Rd(), O("STD", "60017", "COUNT", "2"));
            Assert.IsTrue(limited.NbRows <= 3);
            var limited1 = block.Content(BlkStd.Rd(), O("STD", "60017", "COUNT", "1", "EVOLUTION", "false"));
            Assert.IsTrue(limited1.NbRows <= 2);
            // description without rationale
            var rules = new BlkRules { SpecificRuleFunc = (d, id) => new RuleDescription { Key = id, Name = id } };
            var table2 = block.Content(BlkStd.Rd(true, null, rules), O("STD", "60017", "DESC", "true"));
            Assert.AreEqual(7, table2.NbColumns);
        }

        [TestMethod]
        public void TagsRules_StandardCategory()
        {
            var block = new QualityTagsRulesEvolution();
            foreach (var sort in new[] { "asc", "desc", "false" })
            {
                var table = block.Content(BlkStd.Rd(), O("STD", "CWE", "COMPLIANCE", "true", "SORTBYCOMPLIANCE", sort, "NOVIOLATIONS", "false"));
                Assert.IsTrue(table.Data.Contains("CWE-1 Tag one"), sort);
            }
            var limited = block.Content(BlkStd.Rd(), O("STD", "CWE", "COUNT", "2"));
            Assert.IsTrue(limited.NbRows <= 3);
            // unknown category: no rules (with and without header)
            var none = block.Content(BlkStd.Rd(), O("STD", "UNKNOWN", "COMPLIANCE", "true", "DESC", "true"));
            Assert.IsTrue(none.Data.Contains(CastReporting.Reporting.Core.Languages.Labels.NoRules));
            // category whose rules are empty
            var expl = new BlkExplorer();
            var rd = BlkStd.Rd(true, expl);
            expl.StandardsRulesResultsFunc = (h, t, e) => new List<Result>();
            var noRules = block.Content(rd, O("STD", "CWE", "COMPLIANCE", "true", "DESC", "true", "NOVIOLATIONS", "false"));
            Assert.IsTrue(noRules.Data.Contains(CastReporting.Reporting.Core.Languages.Labels.NoRules));
            var noRulesBasic = block.Content(rd, O("STD", "CWE", "EVOLUTION", "false"));
            Assert.IsTrue(noRulesBasic.Data.Contains(CastReporting.Reporting.Core.Languages.Labels.NoRules));
            // old server version
            rd.ServerVersion = "1.0.0-1";
            var old = block.Content(rd, O("STD", "CWE", "HEADER", "NO"));
            Assert.IsTrue(old.Data.Contains(CastReporting.Reporting.Core.Languages.Labels.NoData));
        }

        // ---------------- QUALITY_STANDARDS_EVOLUTION ----------------

        [TestMethod]
        public void Standards_BusinessCriteriaDetail()
        {
            var block = new QualityStandardsEvolution();
            foreach (var sort in new[] { "asc", "desc", "false" })
            {
                var table = block.Content(BlkStd.Rd(), O("STD", "CISQ", "MORE", "true", "COMPLIANCE", "true", "SORTBYCOMPLIANCE", sort));
                Assert.IsTrue(table.Data.Contains("CISQ-Security"), sort);
                Assert.IsTrue(table.Data.Contains("    Programming Practices"), sort);
            }
            // numeric id and limit
            var limited = block.Content(BlkStd.Rd(), O("STD", "1062100", "MORE", "true", "COUNT", "1"));
            Assert.IsTrue(limited.NbRows <= 2);
            var limited2 = block.Content(BlkStd.Rd(), O("STD", "CISQ", "MORE", "true", "COUNT", "2"));
            Assert.IsTrue(limited2.NbRows <= 3);
            var limited3 = block.Content(BlkStd.Rd(), O("STD", "CISQ", "MORE", "true", "COUNT", "4", "NOVIOLATIONS", "false"));
            Assert.IsTrue(limited3.NbRows > 1);
        }

        [TestMethod]
        public void Standards_BusinessCriteriaWithoutDetail()
        {
            var block = new QualityStandardsEvolution();
            foreach (var sort in new[] { "asc", "desc", "false" })
            {
                var table = block.Content(BlkStd.Rd(), O("STD", "CISQ", "COMPLIANCE", "true", "SORTBYCOMPLIANCE", sort));
                Assert.IsTrue(table.Data.Contains("Programming Practices"), sort);
            }
            var limited = block.Content(BlkStd.Rd(), O("STD", "CISQ", "COUNT", "1"));
            Assert.AreEqual(2, limited.NbRows);
        }

        [TestMethod]
        public void Standards_TagsCategoryAndNoRules()
        {
            var block = new QualityStandardsEvolution();
            var table = block.Content(BlkStd.Rd(), O("STD", "CWE", "MORE", "true", "COUNT", "3"));
            Assert.IsTrue(table.Data.Contains("CWE-1 Tag one"));
            var all = block.Content(BlkStd.Rd(), O("STD", "CWE", "MORE", "true"));
            Assert.IsTrue(all.Data.Contains("    CWE-1a "));
            var limitedTags = block.Content(BlkStd.Rd(), O("STD", "CWE", "MORE", "false", "COUNT", "1"));
            Assert.AreEqual(2, limitedTags.NbRows);
            // no violation rows are hidden
            var hidden = block.Content(BlkStd.Rd(), O("STD", "CWE", "MORE", "true", "NOVIOLATIONS", "false", "COMPLIANCE", "true"));
            Assert.IsFalse(hidden.Data.Contains("CWE-2 "));
            // category without result: no rules
            var rd = BlkStd.Rd();
            var none = block.Content(rd, O("STD", "UNKNOWN", "COMPLIANCE", "true"));
            Assert.IsTrue(none.Data.Contains(CastReporting.Reporting.Core.Languages.Labels.NoRules));
            var none2 = block.Content(rd, O("STD", "UNKNOWN", "EVOLUTION", "true"));
            Assert.IsTrue(none2.Data.Contains(CastReporting.Reporting.Core.Languages.Labels.NoRules));
            // old server with the detail option, with and without previous snapshot
            rd.ServerVersion = "1.0.0-1";
            var old = block.Content(rd, O("STD", "CWE", "MORE", "true"));
            Assert.IsTrue(old.Data.Contains(CastReporting.Reporting.Core.Languages.Labels.NoData));
            var rdNoPrev = BlkStd.Rd(false);
            rdNoPrev.ServerVersion = "1.0.0-1";
            var old2 = block.Content(rdNoPrev, O("STD", "CWE", "MORE", "true"));
            Assert.IsTrue(old2.Data.Contains(CastReporting.Reporting.Core.Languages.Labels.NoData));
        }
    }
}
