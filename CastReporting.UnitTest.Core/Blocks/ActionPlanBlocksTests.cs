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
    public class ActionPlanBlocksTests
    {
        [TestInitialize]
        public void Init()
        {
            Reporting.TestUtility.SetCulture("en-US");
        }

        private static Dictionary<string, string> O(params string[] kv) { return BlkData.Opts(kv); }

        private static Violation Viol(string name, string status, string priority, string tag)
        {
            return new Violation
            {
                Component = new Component { Name = name, ShortName = "s" + name, Href = "AED/components/12/snapshots/6", PropagationRiskIndex = 3 },
                RulePattern = new RulePattern { Name = "Rule of " + name, Href = "AED/quality-rules/7424" },
                Diagnosis = new Diagnosis { Status = "added" },
                RemedialAction = new RemedialAction { Status = status, Priority = priority, Tag = tag, Comment = "c" + name, Dates = new RemedialDates { Updated = new CastDate { Time = 1484953200000 } } }
            };
        }

        private static ReportData WithViolations(params Violation[] v)
        {
            var expl = new BlkExplorer();
            expl.ViolationsInActionPlan.AddRange(v);
            return BlkData.Rd(true, expl);
        }

        private static readonly Violation[] Three =
        {
            Viol("A", "added", "high", "tagA"),
            Viol("B", "pending", null, null),
            Viol("C", "solved", "low", "tagC")
        };

        [TestMethod]
        public void ActionPlanViolations_FiltersTagPriorityAndCount()
        {
            var block = new ActionPlanViolations();
            var rd = WithViolations(Three);
            foreach (var filter in new[] { "ADDED", "PENDING", "SOLVED", "ALL" })
            {
                var t = block.Content(rd, O("FILTER", filter));
                Assert.AreEqual(6, t.NbColumns);
                Assert.AreEqual(filter == "ALL" ? 4 : 2, t.NbRows, filter);
            }
            var byPriority = block.Content(rd, O("TAG", "false", "NAME", "SHORT", "COUNT", "ALL"));
            Assert.IsTrue(byPriority.Data.Contains("high"));
            Assert.IsTrue(byPriority.Data.Contains("sA"));
            var byTag = block.Content(rd, O("COUNT", "2"));
            Assert.AreEqual(3, byTag.NbRows);
            Assert.IsTrue(byTag.Data.Contains("tagA"));
            Assert.IsTrue(byTag.Data.Contains(CastReporting.Domain.Constants.No_Value));
        }

        [TestMethod]
        public void ActionPlanViolations_NoViolation()
        {
            var block = new ActionPlanViolations();
            var rd = WithViolations(Three);
            var none = block.Content(rd, O("FILTER", "ADDED", "COUNT", "0"));
            Assert.IsTrue(none.Data.Contains(Labels.NoItem));
            var rd2 = BlkData.Rd();
            ((BlkExplorer)rd2.SnapshotExplorer).ViolationsInActionPlan = null;
            var nullList = block.Content(rd2, O());
            Assert.IsTrue(nullList.Data.Contains(Labels.NoItem));
            Assert.AreEqual(2, nullList.NbRows);
        }

        [TestMethod]
        public void ActionPlanViolationsBookmarks_FiltersAndNoItem()
        {
            var block = new ActionPlanViolationsBookmarks();
            var rd = WithViolations(Three);
            foreach (var filter in new[] { "added", "pending", "solved", "all" })
            {
                var t = block.Content(rd, O("FILTER", filter, "TAG", filter == "all" ? "false" : "true"));
                Assert.AreEqual(1, t.NbColumns, filter);
                Assert.IsTrue(t.Data.Count() > 1, filter);
            }
            var limited = block.Content(rd, O("COUNT", "1"));
            Assert.IsNotNull(limited);
            var all = block.Content(rd, O("COUNT", "ALL"));
            Assert.IsNotNull(all);
            var none = block.Content(rd, O("FILTER", "ADDED", "COUNT", "0"));
            Assert.IsTrue(none.Data.Contains(Labels.NoItem));
            var rd2 = BlkData.Rd();
            ((BlkExplorer)rd2.SnapshotExplorer).ViolationsInActionPlan = null;
            var nullList = block.Content(rd2, O());
            Assert.IsTrue(nullList.Data.Contains(Labels.NoItem));
        }

        [TestMethod]
        public void ActionPlanViolationsBookmarksTable_FiltersAndNoItem()
        {
            var block = new ActionPlanViolationsBookmarksTable();
            var rd = WithViolations(Three);
            foreach (var filter in new[] { "added", "pending", "solved", "all" })
            {
                var t = block.Content(rd, O("FILTER", filter, "TAG", filter == "all" ? "false" : "true"));
                Assert.AreEqual(9, t.NbColumns, filter);
                Assert.IsTrue(t.NbRows >= 2, filter);
            }
            var noHeader = block.Content(rd, O("HEADER", "false", "COUNT", "ALL"));
            Assert.IsFalse(noHeader.HasColumnHeaders);
            var none = block.Content(rd, O("FILTER", "ADDED", "COUNT", "0"));
            Assert.IsTrue(none.Data.Contains(Labels.NoItem));
            var rd2 = BlkData.Rd();
            ((BlkExplorer)rd2.SnapshotExplorer).ViolationsInActionPlan = null;
            var nullList = block.Content(rd2, O());
            Assert.IsTrue(nullList.Data.Contains(Labels.NoItem));
        }

        [TestMethod]
        public void ActionPlans_WithAndWithoutPlans()
        {
            var block = new ActionPlans();
            var rd = BlkData.Rd();
            var none = block.Content(rd, O());
            Assert.AreEqual(2, none.NbRows);
            Assert.IsTrue(none.Data.Contains(Labels.NoItem));
            rd.CurrentSnapshot.ActionsPlan = new List<ActionPlan>
            {
                new ActionPlan { RulePattern = new RulePattern { Name = "R1" }, AddedIssues = 1500, PendingIssues = 2 }
            };
            var one = block.Content(rd, O());
            Assert.AreEqual(2, one.NbRows);
            Assert.IsTrue(one.Data.Contains("1,500"));
            var rdNull = BlkData.Rd();
            rdNull.CurrentSnapshot = null;
            Assert.IsTrue(block.Content(rdNull, O()).Data.Contains(Labels.NoItem));
        }
    }
}
