using CastReporting.BLL.Computing;
using CastReporting.BLL.Computing.DTO;
using CastReporting.Domain;
using CastReporting.Domain.Interfaces;
using CastReporting.Reporting.Core.Languages;
using CastReporting.Reporting.Helper;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.UnitTest.Reporting
{
    /// <summary>
    /// Remaining branches of MetricsUtility: action plan variants of the violation rows, source code fallbacks, OMG rule lists...
    /// </summary>
    [TestClass]
    public class MetricsUtilityCoverageTests
    {
        [TestInitialize]
        public void Init()
        {
            TestUtility.SetCulture("en-US");
        }

        #region violation rows, action plan variants

        private static ReportData Data(FakeSnapshotExplorer explorer)
        {
            return new ReportData
            {
                Parameter = new ReportingParameter(),
                CurrentSnapshot = new Snapshot { Href = "DOM/applications/1/snapshots/5" },
                SnapshotExplorer = explorer
            };
        }

        private static Violation Viol()
        {
            return new Violation
            {
                Component = new Component { Name = "MyClass", Href = "DOM/components/123" },
                RulePattern = new RulePattern { Name = "Plan rule", Href = "DOM/rule-patterns/7424" },
                Diagnosis = new Diagnosis { Status = "added" },
                RemedialAction = new RemedialAction { Status = "pending", Priority = "high", Tag = "extreme" }
            };
        }

        private static CodeBookmark Book(string file, int start, int end)
        {
            return new CodeBookmark { Component = new Component { Name = "Comp" }, CodeFragment = new CodeFragment { CodeFile = new CodeFile { Name = file }, StartLine = start, EndLine = end } };
        }

        private static List<Tuple<string, int, int>> Paths(params string[] files)
        {
            return files.Select((f, i) => Tuple.Create(f, i, i + 1)).ToList();
        }

        private static IEnumerable<Func<FakeSnapshotExplorer>> Scenarios()
        {
            // associated value is missing
            yield return () => new FakeSnapshotExplorer();
            // integer
            yield return () => new FakeSnapshotExplorer { AssociatedValue = new AssociatedValue { Type = "integer", Values = new object[] { 1 } } };
            yield return () => new FakeSnapshotExplorer { AssociatedValue = new AssociatedValue { Type = "integer", Values = new object[] { 1 } }, FilePaths = Paths("A") };
            yield return () => new FakeSnapshotExplorer { AssociatedValue = new AssociatedValue { Type = "integer", Values = new object[] { 1 }, Bookmarks = new[] { new[] { Book("A", 1, 2) } } } };
            // path
            yield return () => new FakeSnapshotExplorer { AssociatedValue = new AssociatedValue { Type = "path" }, FilePaths = Paths("A") };
            yield return () => new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue { Type = "path" },
                AssociatedValuePath = new AssociatedValuePath { Values = new[] { new[] { Book("A", 1, 2) } } }
            };
            // group
            yield return () => new FakeSnapshotExplorer { AssociatedValue = new AssociatedValue { Type = "group" }, FilePaths = Paths("A") };
            yield return () => new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue { Type = "group" },
                AssociatedValueGroup = new AssociatedValueGroup { Values = new[] { new[] { Book("A", 1, 2) } } }
            };
            // object
            yield return () => new FakeSnapshotExplorer { AssociatedValue = new AssociatedValue { Type = "object" } };
            yield return () => new FakeSnapshotExplorer { AssociatedValue = new AssociatedValue { Type = "object" }, FilePaths = Paths("A") };
            // text
            yield return () => new FakeSnapshotExplorer { AssociatedValue = new AssociatedValue { Type = "text", Values = new object[] { "t" } } };
            yield return () => new FakeSnapshotExplorer { AssociatedValue = new AssociatedValue { Type = "text", Values = new object[] { "t" } }, FilePaths = Paths("A") };
            // percentage
            yield return () => new FakeSnapshotExplorer { AssociatedValue = new AssociatedValue { Type = "percentage", Values = new object[] { 1.5m } } };
            yield return () => new FakeSnapshotExplorer { AssociatedValue = new AssociatedValue { Type = "percentage", Values = new object[] { 1.5m } }, FilePaths = Paths("A") };
        }

        [TestMethod]
        public void TestPriorityOfAnActionPlanIsSetWhateverTheAssociatedValueType()
        {
            var headers = new[] { Labels.RuleName, Labels.ObjectName, Labels.IFPUG_ObjectType, Labels.Status, Labels.Priority, Labels.AssociatedValue, Labels.FilePath, Labels.StartLine, Labels.EndLine };
            foreach (var kind in new[] { "actionPlan", "actionPlanPriority" })
            {
                var expected = kind == "actionPlan" ? "extreme" : "high";
                var scenario = 0;
                foreach (var build in Scenarios())
                {
                    scenario++;
                    var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(build()), new List<Violation> { Viol() }, new HeaderDefinition(headers), kind);
                    Assert.AreEqual(0, rows.Count % headers.Length);
                    for (var r = 0; r < rows.Count / headers.Length; r++)
                    {
                        Assert.AreEqual("Plan rule", rows[r * headers.Length], $"{kind} scenario {scenario}");
                        Assert.AreEqual(expected, rows[r * headers.Length + 4], $"{kind} scenario {scenario} row {r}");
                    }
                }
            }
        }

        [TestMethod]
        public void TestRowsAreProducedForEachScenario()
        {
            // the same scenarios for a regular rule: no priority column filled
            var headers = new[] { Labels.RuleName, Labels.ObjectName, Labels.IFPUG_ObjectType, Labels.Status, Labels.Priority, Labels.AssociatedValue, Labels.FilePath, Labels.StartLine, Labels.EndLine };
            foreach (var build in Scenarios())
            {
                var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(build()), new List<Violation> { Viol() }, new HeaderDefinition(headers), "7424");
                for (var r = 0; r < rows.Count / headers.Length; r++)
                    Assert.IsTrue(string.IsNullOrEmpty(rows[r * headers.Length + 4]));
            }
        }

        [TestMethod]
        public void TestGroupValuesProduceOneRowPerComponent()
        {
            var headers = new[] { Labels.RuleName, Labels.ObjectName, Labels.IFPUG_ObjectType, Labels.Status, Labels.Priority, Labels.AssociatedValue, Labels.FilePath, Labels.StartLine, Labels.EndLine };
            var explorer = new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue { Type = "group" },
                AssociatedValueGroup = new AssociatedValueGroup { Values = new[] { new[] { Book("A", 1, 2), Book("B", 3, 4) } } }
            };
            var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(explorer), new List<Violation> { Viol() }, new HeaderDefinition(headers), "7424");
            Assert.AreEqual(2 * headers.Length, rows.Count, "one row per component of the group");
            Assert.AreEqual("A", rows[6]);
            Assert.AreEqual("B", rows[headers.Length + 6]);
        }

        [TestMethod]
        public void TestBookmarksWithoutTypedComponent()
        {
            var explorer = new FakeSnapshotExplorer { TypedComponent = null };
            var rowData = new List<string>();
            MetricsUtility.PopulateViolationsBookmarks(Data(explorer),
                new MetricsUtility.ViolationsBookmarksProperties(new[] { Viol() }, 0, rowData, "Rule", false, "DOM", "5", "7424"), 0, new List<CellAttributes>(), false);
            CollectionAssert.Contains(rowData, "", "empty cell instead of the object type");
            Assert.IsFalse(rowData.Any(r => r.StartsWith(Labels.IFPUG_ObjectType)));
        }

        [TestMethod]
        public void TestBookmarksFallBackToTheSourceCodeWhenValuesAreMissing()
        {
            foreach (var type in new[] { "path", "group", "object", "percentage" })
            {
                var explorer = new FakeSnapshotExplorer
                {
                    AssociatedValue = new AssociatedValue { Type = type },
                    SourceCode = new List<Tuple<string, Dictionary<int, string>>> { Tuple.Create("S.java", new Dictionary<int, string> { { 4, "code" } }) }
                };
                var rowData = new List<string>();
                MetricsUtility.PopulateViolationsBookmarks(Data(explorer),
                    new MetricsUtility.ViolationsBookmarksProperties(new[] { Viol() }, 0, rowData, "Rule", false, "DOM", "5", "7424"), 0, new List<CellAttributes>(), true);
                CollectionAssert.Contains(rowData, $"{Labels.FilePath}: S.java", type);
                CollectionAssert.Contains(rowData, "4 : code", type);
            }
        }

        #endregion

        #region rules list with OMG

        private class RuleExplorer : IRuleExplorer
        {
            public List<RuleDetails> Rules = new List<RuleDetails>();
            public List<Contributor> Contributors = new List<Contributor>();
            public IEnumerable<RuleDetails> GetRulesDetails(string domain, int businessCriteria, long snapshotId) { return Rules; }
            public IEnumerable<Contributor> GetCriteriaContributors(string domain, string technicalCriteria, long snapshotHRef) { return Contributors; }
            public void PrefetchRules(string domain, IEnumerable<string> ruleIds) { }
            public void PrefetchCriteriaContributors(string domain, IEnumerable<string> criteriaIds, long snapshotId) { }

            public RuleDescription GetSpecificRule(string domain, string ruleId) { throw new NotImplementedException(); }
            public IEnumerable<StandardTag> GetQualityStandardTagsApplicabilityByCategory(string domain, string category) { throw new NotImplementedException(); }
            public IEnumerable<Result> GetRulesViolations(string snapshotHRef, string ruleId) { throw new NotImplementedException(); }
            public IEnumerable<DeltaComponent> GetDeltaComponents(string href, string status, string currentSnapshotId, string previousSnapshotId, string technology) { throw new NotImplementedException(); }
            public void Dispose() { }
        }

        private static ApplicationResult R(int key, string name, string shortName = null, bool omg = false)
        {
            return new ApplicationResult
            {
                Reference = new ResultReference { Key = key, Name = name, ShortName = shortName },
                DetailResult = new ResultDetail { OmgTechnicalDebt = omg ? new OmgTechnicalDebt { Total = 1 } : null }
            };
        }

        private static ReportData RulesData(RuleExplorer rules, FakeSnapshotExplorer explorer = null)
        {
            return new ReportData
            {
                RuleExplorer = rules,
                SnapshotExplorer = explorer ?? new FakeSnapshotExplorer(),
                CurrentSnapshot = new Snapshot
                {
                    Href = "DOM/applications/1/snapshots/5",
                    BusinessCriteriaResults = new[] { R(1062100, "CISQ-Index") },
                    TechnicalCriteriaResults = new[] { R(61001, "Technical", "TechShort") },
                    QualityRulesResults = new[] { R(1, "Rule 1", omg: true), R(2, "Rule 2") }
                }
            };
        }

        [TestMethod]
        public void TestBuildRulesListWithOmgFromABusinessCriteriaName()
        {
            var rules = new RuleExplorer { Rules = new List<RuleDetails> { new RuleDetails { Key = 1 }, new RuleDetails { Key = 2 } } };
            CollectionAssert.AreEqual(new[] { "1", "2" }, MetricsUtility.BuildRulesList(RulesData(rules), new List<string> { "CISQ-Index" }, false, true));
        }

        [TestMethod]
        public void TestBuildRulesListFromATechnicalCriteriaShortName()
        {
            var rules = new RuleExplorer { Contributors = new List<Contributor> { new Contributor { Key = 1, Critical = true }, new Contributor { Key = 2 } } };
            CollectionAssert.AreEqual(new[] { "1", "2" }, MetricsUtility.BuildRulesList(RulesData(rules), new List<string> { "TechShort" }, false));
            CollectionAssert.AreEqual(new[] { "1" }, MetricsUtility.BuildRulesList(RulesData(rules), new List<string> { "TechShort" }, true));
            CollectionAssert.AreEqual(new[] { "1", "2" }, MetricsUtility.BuildRulesList(RulesData(rules), new List<string> { "TechShort" }, false, true));
        }

        [TestMethod]
        public void TestBuildRulesListFromAStandardTag()
        {
            var explorer = new FakeSnapshotExplorer { StandardRules = new List<string> { "10", "11" } };
            CollectionAssert.AreEqual(new[] { "10", "11" }, MetricsUtility.BuildRulesList(RulesData(new RuleExplorer(), explorer), new List<string> { "CWE-79" }, false));
            var none = new FakeSnapshotExplorer { StandardRules = null };
            Assert.AreEqual(0, MetricsUtility.BuildRulesList(RulesData(new RuleExplorer(), none), new List<string> { "CWE-79" }, false).Count);
        }

        #endregion

        #region evolution without evolution columns, property names, custom expression parameter

        private static Snapshot SizingSnap(double lines)
        {
            return new Snapshot
            {
                Href = "AAD/applications/1/snapshots/1",
                SizingMeasuresResults = new[]
                {
                    new ApplicationResult { Reference = new ResultReference { Key = 10151, Name = "Lines" }, DetailResult = new ResultDetail { Value = lines } }
                }
            };
        }

        [TestMethod]
        public void TestSizingEvolutionWithoutEvolutionColumns()
        {
            var d = new ReportData { Parameter = new ReportingParameter(), SnapshotExplorer = new FakeSnapshotExplorer() };
            var table = MetricsUtility.GetMetricEvolution(d, SizingSnap(1200), SizingSnap(1000), "10151", false, null, null, true);
            Assert.AreEqual("1,200", table.curResult);
            Assert.AreEqual("1,000", table.prevResult);
            Assert.AreEqual(Constants.No_Value, table.evolution);

            var graph = MetricsUtility.GetMetricEvolution(d, SizingSnap(1200), SizingSnap(1000), "10151", false, null, null, false);
            Assert.AreEqual("1200", graph.curResult);
            Assert.AreEqual("1000", graph.prevResult);
            Assert.AreEqual("0", graph.evolution);

            var noPrevious = MetricsUtility.GetMetricEvolution(d, SizingSnap(1200), null, "10151", false, null, null, true);
            Assert.AreEqual(Constants.No_Value, noPrevious.prevResult);
        }

        [TestMethod]
        public void TestEveryPropertyName()
        {
            Assert.AreEqual(Labels.codeLines, MetricsUtility.GetPropertyName("codeLines"));
            Assert.AreEqual(Labels.commentedCodeLines, MetricsUtility.GetPropertyName("commentedCodeLines"));
            Assert.AreEqual(Labels.commentLines, MetricsUtility.GetPropertyName("commentLines"));
            Assert.AreEqual(Labels.coupling, MetricsUtility.GetPropertyName("coupling"));
            Assert.AreEqual(Labels.fanIn, MetricsUtility.GetPropertyName("fanIn"));
            Assert.AreEqual(Labels.fanOut, MetricsUtility.GetPropertyName("fanOut"));
            Assert.AreEqual(Labels.cyclomaticComplexity, MetricsUtility.GetPropertyName("cyclomaticComplexity"));
            Assert.AreEqual(Labels.ratioCommentLinesCodeLines, MetricsUtility.GetPropertyName("ratioCommentLinesCodeLines"));
            Assert.AreEqual(Labels.halsteadProgramLength, MetricsUtility.GetPropertyName("halsteadProgramLength"));
            Assert.AreEqual(Labels.halsteadProgramVocabulary, MetricsUtility.GetPropertyName("halsteadProgramVocabulary"));
            Assert.AreEqual(Labels.halsteadVolume, MetricsUtility.GetPropertyName("halsteadVolume"));
            Assert.AreEqual(Labels.distinctOperators, MetricsUtility.GetPropertyName("distinctOperators"));
            Assert.AreEqual(Labels.distinctOperands, MetricsUtility.GetPropertyName("distinctOperands"));
            Assert.AreEqual(Labels.integrationComplexity, MetricsUtility.GetPropertyName("integrationComplexity"));
            Assert.AreEqual(Labels.essentialComplexity, MetricsUtility.GetPropertyName("essentialComplexity"));
        }

        [TestMethod]
        public void TestCustomExpressionParameterWithAnEmptyMetricId()
        {
            var d = new ReportData { Parameter = new ReportingParameter(), SnapshotExplorer = new FakeSnapshotExplorer() };
            var options = new Dictionary<string, string> { { "A", "" } };
            Assert.AreEqual(Labels.NoData, MetricsUtility.CustomExpressionEvaluation(d, options, new[] { "0", "A" }, SizingSnap(1), "A", "N2", null, null),
                "the parameter is not defined: the expression cannot be evaluated");
        }

        #endregion
    }
}
