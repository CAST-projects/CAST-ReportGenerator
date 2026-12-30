using CastReporting.Domain;
using CastReporting.Reporting.Core.Languages;
using CastReporting.Reporting.Helper;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.UnitTest.Reporting
{
    [TestClass]
    public class ViolationsBookmarksTests
    {
        private const string Domain = "DOM";
        private const string SnapshotId = "5";

        [TestInitialize]
        public void Init()
        {
            TestUtility.SetCulture("en-US");
        }

        #region builders

        private static ReportData Data(FakeSnapshotExplorer explorer, bool withPrevious)
        {
            var data = new ReportData
            {
                Parameter = new ReportingParameter(),
                CurrentSnapshot = new Snapshot { Href = "DOM/applications/1/snapshots/5" },
                SnapshotExplorer = explorer
            };
            if (withPrevious) data.PreviousSnapshot = new Snapshot { Href = "DOM/applications/1/snapshots/4" };
            return data;
        }

        private static Violation Viol(string rule = "Avoid X", string component = "MyClass", string diagnosisStatus = "added", string actionStatus = "pending", string priority = "high", string tag = "extreme")
        {
            return new Violation
            {
                Component = new Component { Name = component, Href = "DOM/components/123" },
                RulePattern = new RulePattern { Name = rule, Href = "DOM/rule-patterns/7424" },
                Diagnosis = new Diagnosis { Status = diagnosisStatus },
                RemedialAction = new RemedialAction { Status = actionStatus, Priority = priority, Tag = tag }
            };
        }

        private static CodeBookmark Book(string file, int start, int end, string component = "Comp")
        {
            return new CodeBookmark
            {
                Component = new Component { Name = component },
                CodeFragment = new CodeFragment { CodeFile = new CodeFile { Name = file }, StartLine = start, EndLine = end }
            };
        }

        private static HeaderDefinition Headers()
        {
            return new HeaderDefinition(Labels.RuleName, Labels.ObjectName, Labels.IFPUG_ObjectType, Labels.Status, Labels.Priority,
                                        Labels.AssociatedValue, Labels.FilePath, Labels.StartLine, Labels.EndLine);
        }

        private const int Cols = 9;

        private static List<string> Row(List<string> flat, int row)
        {
            return flat.Skip(row * Cols).Take(Cols).ToList();
        }

        // column indexes: 0 rule, 1 object, 2 type, 3 status, 4 priority, 5 associated value, 6 file, 7 start, 8 end

        #endregion

        #region PopulateViolationsBookmarksRow

        [TestMethod]
        public void TestRowWithoutResults()
        {
            var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(new FakeSnapshotExplorer(), false), new List<Violation>(), Headers(), "7424");
            Assert.AreEqual(0, rows.Count);
        }

        [TestMethod]
        public void TestRowWithoutAssociatedValue()
        {
            var explorer = new FakeSnapshotExplorer();
            var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(explorer, false), new List<Violation> { Viol() }, Headers(), "7424");
            Assert.AreEqual(Cols, rows.Count);
            var r = Row(rows, 0);
            Assert.AreEqual("Avoid X", r[0]);
            Assert.AreEqual("MyClass", r[1]);
            Assert.AreEqual("Java Class", r[2]);
            Assert.AreEqual("", r[3], "no status without previous snapshot");
            Assert.AreEqual("", r[5]);
            Assert.AreEqual("", r[6]);
            Assert.AreEqual("7424", explorer.LastMetricId);
        }

        [TestMethod]
        public void TestRowStatusComesFromDiagnosisWithAPreviousSnapshot()
        {
            var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(new FakeSnapshotExplorer(), true), new List<Violation> { Viol() }, Headers(), "7424");
            Assert.AreEqual("added", Row(rows, 0)[3]);
        }

        [TestMethod]
        public void TestRowOfAnActionPlan()
        {
            var explorer = new FakeSnapshotExplorer();
            var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(explorer, true), new List<Violation> { Viol(rule: "Plan rule") }, Headers(), "actionPlan");
            var r = Row(rows, 0);
            Assert.AreEqual("Plan rule", r[0]);
            Assert.AreEqual("pending", r[3], "status of the remedial action");
            Assert.AreEqual("extreme", r[4], "priority is the tag");
            Assert.AreEqual("7424", explorer.LastMetricId, "metric is the last fragment of the rule pattern href");

            var byPriority = MetricsUtility.PopulateViolationsBookmarksRow(Data(new FakeSnapshotExplorer(), false), new List<Violation> { Viol() }, Headers(), "actionPlanPriority");
            Assert.AreEqual("high", Row(byPriority, 0)[4]);
        }

        [TestMethod]
        public void TestRowIntegerWithBookmarks()
        {
            var explorer = new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue
                {
                    Type = "integer",
                    Values = new object[] { 5 },
                    Bookmarks = new[] { new[] { Book("A.java", 10, 12), Book("B.java", 20, 25) } }
                }
            };
            var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(explorer, false), new List<Violation> { Viol() }, Headers(), "7424");
            Assert.AreEqual(2 * Cols, rows.Count);
            Assert.AreEqual("5", Row(rows, 0)[5]);
            Assert.AreEqual("A.java", Row(rows, 0)[6]);
            Assert.AreEqual("10", Row(rows, 0)[7]);
            Assert.AreEqual("12", Row(rows, 0)[8]);
            Assert.AreEqual("B.java", Row(rows, 1)[6]);
            Assert.AreEqual("25", Row(rows, 1)[8]);
        }

        [TestMethod]
        public void TestRowIntegerWithoutBookmarksUsesTheComponentPaths()
        {
            var explorer = new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue { Type = null, Values = new object[] { 3 } },
                FilePaths = new List<Tuple<string, int, int>> { Tuple.Create("C.java", 1, 2), Tuple.Create("D.java", 3, 4) }
            };
            var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(explorer, false), new List<Violation> { Viol() }, Headers(), "7424");
            Assert.AreEqual(2 * Cols, rows.Count);
            Assert.AreEqual("C.java", Row(rows, 0)[6]);
            Assert.AreEqual("3", Row(rows, 0)[5]);
            Assert.AreEqual("D.java", Row(rows, 1)[6]);
            Assert.AreEqual("4", Row(rows, 1)[8]);
        }

        [TestMethod]
        public void TestRowIntegerWithoutBookmarksNorPaths()
        {
            var explorer = new FakeSnapshotExplorer { AssociatedValue = new AssociatedValue { Type = "integer", Values = new object[] { 3 } } };
            var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(explorer, false), new List<Violation> { Viol() }, Headers(), "7424");
            Assert.AreEqual(Cols, rows.Count, "one row anyway");
            Assert.AreEqual("3", Row(rows, 0)[5]);
            Assert.AreEqual("", Row(rows, 0)[6]);
        }

        [TestMethod]
        public void TestRowPathType()
        {
            var explorer = new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue { Type = "path" },
                AssociatedValuePath = new AssociatedValuePath { Values = new[] { new[] { Book("A.java", 1, 2), Book("B.java", 3, 4) } } }
            };
            var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(explorer, false), new List<Violation> { Viol() }, Headers(), "7424");
            Assert.AreEqual(2 * Cols, rows.Count);
            Assert.AreEqual("path #0", Row(rows, 0)[5]);
            Assert.AreEqual("A.java", Row(rows, 0)[6]);
            Assert.AreEqual("path #1", Row(rows, 1)[5]);
            Assert.AreEqual("3", Row(rows, 1)[7]);
        }

        [TestMethod]
        public void TestRowPathTypeWithoutValuesUsesTheComponentPaths()
        {
            var explorer = new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue { Type = "path" },
                FilePaths = new List<Tuple<string, int, int>> { Tuple.Create("C.java", 7, 8) }
            };
            var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(explorer, false), new List<Violation> { Viol() }, Headers(), "7424");
            Assert.AreEqual(Cols, rows.Count);
            Assert.AreEqual("C.java", Row(rows, 0)[6]);
            Assert.AreEqual("7", Row(rows, 0)[7]);
        }

        [TestMethod]
        public void TestRowObjectType()
        {
            var explorer = new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue { Type = "object" },
                AssociatedValueObject = new AssociatedValueObject
                {
                    Values = new[] { new ComponentWrapper { Component = new Component { Name = "O1" } }, new ComponentWrapper { Component = new Component { Name = "O2" } } }
                },
                FilePaths = new List<Tuple<string, int, int>> { Tuple.Create("C.java", 7, 8) }
            };
            var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(explorer, false), new List<Violation> { Viol() }, Headers(), "7424");
            Assert.AreEqual(Cols, rows.Count);
            Assert.AreEqual("O1,O2", Row(rows, 0)[5]);
            Assert.AreEqual("C.java", Row(rows, 0)[6]);

            explorer.FilePaths = new List<Tuple<string, int, int>>();
            var noPath = MetricsUtility.PopulateViolationsBookmarksRow(Data(explorer, false), new List<Violation> { Viol() }, Headers(), "7424");
            Assert.AreEqual("No associated path", Row(noPath, 0)[6]);
        }

        [TestMethod]
        public void TestRowTextAndPercentageTypes()
        {
            var text = new FakeSnapshotExplorer { AssociatedValue = new AssociatedValue { Type = "text", Values = new object[] { "a", "b" } } };
            var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(text, false), new List<Violation> { Viol() }, Headers(), "7424");
            Assert.AreEqual("a,b", Row(rows, 0)[5]);
            Assert.AreEqual("No associated path", Row(rows, 0)[6]);

            var percentage = new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue { Type = "percentage", Values = new object[] { 12.5m } },
                FilePaths = new List<Tuple<string, int, int>> { Tuple.Create("C.java", 1, 2) }
            };
            var prows = MetricsUtility.PopulateViolationsBookmarksRow(Data(percentage, false), new List<Violation> { Viol() }, Headers(), "7424");
            Assert.AreEqual("12.50", Row(prows, 0)[5]);
            Assert.AreEqual("C.java", Row(prows, 0)[6]);
        }

        [TestMethod]
        public void TestRowOneEntryPerViolation()
        {
            var explorer = new FakeSnapshotExplorer();
            var rows = MetricsUtility.PopulateViolationsBookmarksRow(Data(explorer, false),
                new List<Violation> { Viol(component: "One"), Viol(component: "Two") }, Headers(), "7424");
            Assert.AreEqual(2 * Cols, rows.Count);
            Assert.AreEqual("One", Row(rows, 0)[1]);
            Assert.AreEqual("Two", Row(rows, 1)[1]);
        }

        #endregion

        #region PopulateViolationsBookmarks

        private static MetricsUtility.ViolationsBookmarksProperties Props(Violation[] violations, string ruleName, bool hasPrevious, int counter = 0, List<string> rowData = null)
        {
            return new MetricsUtility.ViolationsBookmarksProperties(violations, counter, rowData ?? new List<string>(), ruleName, hasPrevious, Domain, SnapshotId, "7424");
        }

        [TestMethod]
        public void TestBookmarksWithoutAssociatedValue()
        {
            var explorer = new FakeSnapshotExplorer();
            var rowData = new List<string>();
            var props = new List<CellAttributes>();
            var idx = MetricsUtility.PopulateViolationsBookmarks(Data(explorer, false), Props(new[] { Viol() }, "Avoid X", false, 0, rowData), 0, props, true);

            Assert.AreEqual(4, rowData.Count);
            Assert.AreEqual("", rowData[0]);
            Assert.AreEqual($"{Labels.Violation} #1    Avoid X", rowData[1]);
            Assert.AreEqual($"{Labels.ObjectName}: MyClass", rowData[2]);
            Assert.AreEqual($"{Labels.IFPUG_ObjectType}: Java Class", rowData[3]);
            Assert.AreEqual(4, idx);
            Assert.AreEqual("Gainsboro", props[0].BackgroundColor);
            Assert.AreEqual("White", props[1].BackgroundColor);
        }

        [TestMethod]
        public void TestBookmarksCounterAndStatus()
        {
            var explorer = new FakeSnapshotExplorer();
            var rowData = new List<string>();
            var props = new List<CellAttributes>();
            MetricsUtility.PopulateViolationsBookmarks(Data(explorer, true), Props(new[] { Viol(), Viol() }, "Avoid X", true, 4, rowData), 0, props, false);
            CollectionAssert.Contains(rowData, $"{Labels.Violation} #5    Avoid X");
            CollectionAssert.Contains(rowData, $"{Labels.Violation} #6    Avoid X");
            CollectionAssert.Contains(rowData, $"{Labels.Status}: added");
        }

        [TestMethod]
        public void TestBookmarksOfAnActionPlan()
        {
            var explorer = new FakeSnapshotExplorer();
            var rowData = new List<string>();
            MetricsUtility.PopulateViolationsBookmarks(Data(explorer, false), Props(new[] { Viol(rule: "Plan rule") }, "actionPlan", false, 0, rowData), 0, new List<CellAttributes>(), false);
            CollectionAssert.Contains(rowData, $"{Labels.Violation} #1    Plan rule", "rule name comes from the violation");
            CollectionAssert.Contains(rowData, $"{Labels.Priority}: extreme");
            Assert.AreEqual("7424", explorer.LastMetricId);

            var byPriority = new List<string>();
            MetricsUtility.PopulateViolationsBookmarks(Data(new FakeSnapshotExplorer(), false), Props(new[] { Viol() }, "actionPlanPriority", false, 0, byPriority), 0, new List<CellAttributes>(), false);
            CollectionAssert.Contains(byPriority, $"{Labels.Priority}: high");
        }

        [TestMethod]
        public void TestBookmarksIntegerWithBookmarksAndCodeLines()
        {
            var explorer = new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue { Type = "integer", Values = new object[] { 7 }, Bookmarks = new[] { new[] { Book("A.java", 11, 12) } } },
                BookmarkCode = new Dictionary<int, string> { { 10, "before" }, { 11, "bad" }, { 12, "bad too" }, { 13, "after" } }
            };
            var rowData = new List<string>();
            var props = new List<CellAttributes>();
            var idx = MetricsUtility.PopulateViolationsBookmarks(Data(explorer, false), Props(new[] { Viol() }, "Avoid X", false, 0, rowData), 0, props, true);

            CollectionAssert.Contains(rowData, $"{Labels.AssociatedValue}: 7");
            CollectionAssert.Contains(rowData, $"{Labels.FilePath}: A.java");
            CollectionAssert.Contains(rowData, "11 : bad");
            var line10 = props.Single(p => rowData[p.Index] == "10 : before");
            var line11 = props.Single(p => rowData[p.Index] == "11 : bad");
            Assert.AreEqual("White", line10.BackgroundColor);
            Assert.AreEqual("LightYellow", line11.BackgroundColor, "lines of the bookmark are highlighted");
            Assert.IsTrue(idx > 0);
        }

        [TestMethod]
        public void TestBookmarksIntegerWithBookmarksWithoutCodeLines()
        {
            var explorer = new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue { Type = "integer", Values = new object[] { 7 }, Bookmarks = new[] { new[] { Book("A.java", 11, 12) } } }
            };
            var rowData = new List<string>();
            MetricsUtility.PopulateViolationsBookmarks(Data(explorer, false), Props(new[] { Viol() }, "Avoid X", false, 0, rowData), 0, new List<CellAttributes>(), false);
            CollectionAssert.Contains(rowData, $"{Labels.StartLine} : 11");
            CollectionAssert.Contains(rowData, $"{Labels.EndLine} : 12");
        }

        [TestMethod]
        public void TestBookmarksFallbackToTheSourceCode()
        {
            var explorer = new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue { Type = "text", Values = new object[] { "x" } },
                SourceCode = new List<Tuple<string, Dictionary<int, string>>>
                {
                    Tuple.Create("S.java", new Dictionary<int, string> { { 1, "line one" }, { 2, "line two" } })
                }
            };
            var rowData = new List<string>();
            MetricsUtility.PopulateViolationsBookmarks(Data(explorer, false), Props(new[] { Viol() }, "Avoid X", false, 0, rowData), 0, new List<CellAttributes>(), true);
            CollectionAssert.Contains(rowData, $"{Labels.FilePath}: S.java");
            CollectionAssert.Contains(rowData, "1 : line one");
            CollectionAssert.Contains(rowData, "2 : line two");
        }

        [TestMethod]
        public void TestBookmarksPathType()
        {
            var explorer = new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue { Type = "path" },
                AssociatedValuePath = new AssociatedValuePath { Values = new[] { new[] { Book("A.java", 1, 2), Book("A.java", 5, 6), Book("B.java", 9, 9) } } }
            };
            var rowData = new List<string>();
            MetricsUtility.PopulateViolationsBookmarks(Data(explorer, false), Props(new[] { Viol() }, "Avoid X", false, 0, rowData), 0, new List<CellAttributes>(), false);
            CollectionAssert.Contains(rowData, $"{Labels.ViolationPath} #1");
            Assert.AreEqual(1, rowData.Count(r => r == $"{Labels.FilePath}: A.java"), "the file is repeated only when it changes");
            CollectionAssert.Contains(rowData, $"{Labels.FilePath}: B.java");
            CollectionAssert.Contains(rowData, $"{Labels.StartLine} : 9");
        }

        [TestMethod]
        public void TestBookmarksGroupAndObjectTypes()
        {
            var group = new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue { Type = "group" },
                AssociatedValueGroup = new AssociatedValueGroup { Values = new[] { new[] { Book("A", 1, 1, "G1"), Book("B", 1, 1, "G2") } } }
            };
            var groupRows = new List<string>();
            MetricsUtility.PopulateViolationsBookmarks(Data(group, false), Props(new[] { Viol() }, "Avoid X", false, 0, groupRows), 0, new List<CellAttributes>(), false);
            CollectionAssert.Contains(groupRows, "G1");
            CollectionAssert.Contains(groupRows, "G2");

            var obj = new FakeSnapshotExplorer
            {
                AssociatedValue = new AssociatedValue { Type = "object" },
                AssociatedValueObject = new AssociatedValueObject { Values = new[] { new ComponentWrapper { Component = new Component { Name = "O1" } } } }
            };
            var objRows = new List<string>();
            MetricsUtility.PopulateViolationsBookmarks(Data(obj, false), Props(new[] { Viol() }, "Avoid X", false, 0, objRows), 0, new List<CellAttributes>(), false);
            CollectionAssert.Contains(objRows, "O1");
        }

        #endregion
    }
}
