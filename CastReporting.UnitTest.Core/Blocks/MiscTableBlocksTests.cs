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
    public class MiscTableBlocksTests
    {
        [TestInitialize]
        public void Init()
        {
            Reporting.TestUtility.SetCulture("en-US");
        }

        private static Dictionary<string, string> O(params string[] kv) { return BlkData.Opts(kv); }

        // ---------------- BC_BY_TECHNO ----------------

        [TestMethod]
        public void TqiByTechno_EveryBusinessCriterion()
        {
            var rd = BlkData.Rd();
            BlkStd.AllBcs(rd.CurrentSnapshot, 10);
            var block = new TQIbyTechno();
            var expected = new Dictionary<int, string>
            {
                { 60017, Labels.TQI }, { 66032, Labels.ArchitecturalDesign }, { 60012, Labels.Changeability }, { 66033, Labels.Documentation },
                { 60014, Labels.Efficiency }, { 66031, Labels.ProgrammingPractices }, { 60013, Labels.Robustness }, { 60016, Labels.Security },
                { 60015, Labels.SEIMaintainability }, { 60011, Labels.Transferability }
            };
            foreach (var kv in expected)
            {
                var t = block.Content(rd, O("ID", kv.Key.ToString()));
                Assert.AreEqual(2, t.NbColumns);
                Assert.AreEqual(kv.Value, t.Data.ElementAt(1), kv.Key.ToString());
                Assert.IsTrue(t.Data.Contains("Java"));
            }
            // a business criterion without any technology grade
            rd.CurrentSnapshot.BusinessCriteriaResults.First(_ => _.Reference.Key == 60017).TechnologyResult[0].DetailResult.Grade = null;
            Assert.IsTrue(block.Content(rd, null).Data.Contains(CastReporting.Domain.Constants.No_Value));
            // unknown criterion: only the header row
            Assert.AreEqual(1, block.Content(rd, O("ID", "99999")).NbRows);
            // the default text of an unknown criterion is only reachable through a technology result of an unlisted criterion
            rd.CurrentSnapshot.BusinessCriteriaResults = rd.CurrentSnapshot.BusinessCriteriaResults.Concat(new[] { BlkData.Ar("business-criteria", 99999, "Other", 3) }).ToList();
            Assert.IsTrue(block.Content(rd, O("ID", "99999")).Data.Any(_ => _.Contains("(99999)")));
        }

        // ---------------- ListOfAllVersions ----------------

        [TestMethod]
        public void ListOfAllVersions_WithoutSnapshots()
        {
            var rd = BlkData.Rd();
            var block = new ListOfAllVersions();
            Assert.AreEqual(3, block.Content(rd, O()).NbRows);
            Assert.AreEqual(2, block.Content(rd, O("COUNT", "1")).NbRows);
            rd.Application.Snapshots = null;
            var empty = block.Content(rd, O());
            Assert.AreEqual(1, empty.NbRows);
            Assert.AreEqual(2, empty.Data.Count());
        }

        // ---------------- VIOLATIONS_LIST / REMOVED_VIOLATIONS_LIST ----------------

        [TestMethod]
        public void ViolationsListByBC_NoItem()
        {
            var block = new ViolationsListByBC();
            var rd = BlkData.Rd();
            var none = block.Content(rd, O("BCID", "60016"));
            Assert.IsTrue(none.Data.Contains(Labels.NoItem));
            Assert.AreEqual(8, none.NbColumns);
            var noPri = block.Content(rd, O("BCID", "60017"));
            Assert.AreEqual(7, noPri.NbColumns);
            Assert.IsTrue(noPri.Data.Contains(Labels.NoItem));
        }

        [TestMethod]
        public void RemovedViolationsListByBC_NoItemAndOldVersions()
        {
            var block = new RemovedViolationsListByBC();
            var rd = BlkData.Rd();
            var none = block.Content(rd, O());
            Assert.IsTrue(none.Data.Contains(Labels.NoItem));
            Assert.AreEqual(2, none.NbRows);
            rd.ServerVersion = "1.7.0-1";
            Assert.IsNotNull(block.Content(rd, O()));
            rd.ServerVersion = "1.9.0-1";
            Assert.IsNotNull(block.Content(rd, O("CRITICITY", "c")));
        }

        // ---------------- DELTA_COMPONENTS_LIST_BY_STATUS ----------------

        [TestMethod]
        public void DeltaComponentsListByStatus_NoDataAndConflictingOptions()
        {
            var block = new DeltaComponentsListByStatus();
            var rd = BlkData.Rd();
            // module and technology together are ignored, no components
            var t = block.Content(rd, O("MODULE", "M1", "TECHNOLOGY", "Java"));
            Assert.IsTrue(t.Data.Contains(Labels.NoData));
            var rules = new BlkRules();
            rules.DeltaFunc = (h, st, c, p, tech) => new List<DeltaComponent>
            {
                new DeltaComponent { Href = "AED/components/1", Name = "B", ShortName = "b", Complexity = "Low Risk" },
                new DeltaComponent { Href = "AED/components/2", Name = "A", ShortName = "a", Complexity = "High Risk" }
            };
            var rd2 = BlkData.Rd(true, null, rules);
            var all = block.Content(rd2, O("COUNT", "-1"));
            Assert.AreEqual(3, all.NbRows);
            var low = block.Content(rd2, O("COMPLEXITY", "low"));
            Assert.AreEqual(2, low.NbRows);
            var module = block.Content(rd2, O("MODULE", "M1", "STATUS", "updated", "CURRENT", "Snap6", "PREVIOUS", "Snap3"));
            Assert.AreEqual(3, module.NbRows);
            Assert.IsTrue(block.Content(rd2, O("MODULE", "unknown")).Data.Contains(Labels.ModuleNotFound));
            Assert.IsTrue(block.Content(rd2, O("TECHNOLOGY", "unknown")).Data.Contains(Labels.TechnoNotFound));
            Assert.AreEqual(3, block.Content(rd2, O("TECHNOLOGY", "Java")).NbRows);
            Assert.IsTrue(block.Content(rd2, O("STATUS", "bogus")).Data.Contains(Labels.StatusNotAllowed));
            Assert.IsTrue(block.Content(BlkData.Rd(false), O()).Data.Contains(Labels.NoPreviousSnapshot));
            rd2.ServerVersion = "1.0.0-1";
            Assert.IsTrue(block.Content(rd2, O()).Data.Contains(Labels.NoData));
        }

        // ---------------- LIST_TAGS_DOC_BYCAT ----------------

        [TestMethod]
        public void ListTagsDocByCategory_NoRules()
        {
            var block = new ListTagsDocByCategory();
            var rd = BlkData.Rd();
            var none = block.Content(rd, O("CAT", "CWE"));
            Assert.IsTrue(none.Data.Contains(Labels.NoRules));
            var rules = new BlkRules
            {
                TagsByCategoryFunc = (d, c) => new List<StandardTag>
                {
                    new StandardTag { Key = "K1", Name = "N1", Applicable = "true" },
                    new StandardTag { Key = "K2", Name = "N2", Applicable = "false" }
                }
            };
            var rd2 = BlkData.Rd(true, null, rules);
            var two = block.Content(rd2, O("CAT", "A|B"));
            Assert.IsTrue(two.Data.Contains("A"));
            Assert.IsTrue(two.Data.Contains(Labels.NotApplicable));
            rd2.ServerVersion = "1.0.0-1";
            Assert.IsTrue(block.Content(rd2, O("CAT", "A")).Data.Contains(Labels.NoData));
        }

        // ---------------- TOP_COMPONENTS_BY_PROPERTIES ----------------

        [TestMethod]
        public void TopComponentsByProperties_NoResultAndNotLatestSnapshot()
        {
            var block = new TopComponentsByProperties();
            var expl = new BlkExplorer();
            var rd = BlkData.Rd(true, expl);
            // the current snapshot is the latest one (date of the current is after the previous)
            var none = block.Content(rd, O());
            Assert.IsTrue(none.Data.Contains(Labels.NoData));
            // thresholds, orders and results
            expl.ComponentsByProperties.Add(new ComponentWithProperties { Name = "C1", CyclomaticComplexity = 5, Coupling = 2 });
            var filtered = block.Content(rd, O("PROP1", "cyclomaticComplexity", "PROP2", "coupling", "LOWER1", "10", "GREATER2", "1", "ORDER1", "bogus", "ORDER2", "bogus", "COUNT", "-1"));
            Assert.IsTrue(filtered.Data.Contains("C1"));
            var filtered2 = block.Content(rd, O("PROP1", "cyclomaticComplexity", "PROP2", "coupling", "GREATER1", "1", "LOWER2", "10"));
            Assert.IsTrue(filtered2.Data.Contains("C1"));
            // current snapshot older than the previous one: not the latest one
            rd.CurrentSnapshot.Annotation.Date = new CastDate { Time = 1000 };
            var old = block.Content(rd, O());
            Assert.IsTrue(old.Data.Contains(Labels.SnapshotNotTheLatestOne));
            // unknown properties
            Assert.IsTrue(block.Content(rd, O("PROP1", "bogus")).Data.Contains(Labels.PropertiesNotAvailable));
            rd.ServerVersion = "1.0.0-1";
            Assert.IsTrue(block.Content(rd, O()).Data.Contains(Labels.NoData));
        }

        // ---------------- VIOLATION_SUMMARY ----------------

        [TestMethod]
        public void ViolationSummary_NoRule()
        {
            var block = new ViolationSummary();
            var rd = BlkData.Rd();
            var none = block.Content(rd, O());
            Assert.IsTrue(none.Data.Contains(Labels.NoItem));
            var rules = new BlkRules { RulesDetailsFunc = (d, bc, s) => new List<RuleDetails> { new RuleDetails { Key = 7424, Name = "R", Critical = true } } };
            var rd2 = BlkData.Rd(true, null, rules);
            var table = block.Content(rd2, O("MODULES", "true", "FAILED", "true", "SUCCESSFUL", "true", "COMPLIANCE", "true", "NONCRITICAL", "true"));
            Assert.IsTrue(table.Data.Contains("X"));
            var noModuleResult = block.Content(BlkData.Rd(true, null, rules), O("COUNT", "-1"));
            Assert.IsTrue(noModuleResult.Data.Contains("X"));
        }

        // ---------------- RULES_LIST_STATISTICS_RATIO ----------------

        [TestMethod]
        public void RulesListStatisticsRatio_DescriptionsAndSorting()
        {
            var block = new RulesListStatisticsRatio();
            var rules = new BlkRules { SpecificRuleFunc = (d, id) => new RuleDescription { Key = id, Name = id, Rationale = " ", Description = null, Remediation = "Fix it" } };
            var rd = BlkData.Rd(true, null, rules);
            var t = block.Content(rd, O("METRICS", "7424", "DESC", "true", "COMPLIANCE", "true", "SORTED", "COMPLIANCE"));
            Assert.IsTrue(t.Data.Contains("Fix it"));
            var rules2 = new BlkRules { SpecificRuleFunc = (d, id) => new RuleDescription { Key = id, Name = id, Rationale = "Why", Description = "What", Remediation = null } };
            var rd2 = BlkData.Rd(true, null, rules2);
            var t2 = block.Content(rd2, O("METRICS", "7424", "DESC", "true", "NOVIOLATIONS", "false", "EVOLUTION", "false", "LBL", "violations"));
            Assert.IsTrue(t2.Data.Contains("Why"));
            // no result
            var none = block.Content(BlkData.Rd(), O("METRICS", "99999"));
            Assert.IsTrue(none.Data.Contains(Labels.NoRules));
        }
    }
}
