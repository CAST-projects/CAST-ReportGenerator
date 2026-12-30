using CastReporting.BLL;
using CastReporting.Domain;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace CastReporting.UnitTest.BllCore
{
    [TestClass]
    public class BllSnapshotTests
    {
        private const string SnapHref = "DOM/applications/1/snapshots/5";
        private WSConnection _cnx;
        private BllFakeRepository _repo;
        private Snapshot _snap;

        [TestInitialize]
        public void Init()
        {
            BllHarness.Reset();
            _cnx = BllHarness.NewConnection();
            _repo = BllHarness.Install(_cnx);
            _snap = BllData.Snap(SnapHref, "8.3.10");
        }

        [TestCleanup]
        public void Clean() { BllHarness.Reset(); }

        private SnapshotBLL Bll() { return new SnapshotBLL(_cnx, _snap); }

        // ---------------------------------------------------------------- Set* steps

        private void ScriptQualityIndicators(params ApplicationResult[] extra)
        {
            var all = new List<ApplicationResult>
            {
                BllData.AppRes("business-criteria", 60011), BllData.AppRes("technical-criteria", 61000),
                BllData.AppRes("quality-rules", 7000), BllData.AppRes("quality-distributions", 65501),
                BllData.AppRes("quality-measures", 8000)
            };
            all.AddRange(extra);
            _repo.Returns("GetResultsQualityIndicators", new[] { BllData.Res(null, all.ToArray()), new Result { ApplicationResults = null } });
            _repo.Returns("GetRulesViolations", new[] { BllData.Res(null, BllData.AppRes("quality-rules", 1), BllData.AppRes("quality-rules", 2)) });
        }

        [TestMethod]
        public void SetQualityIndicators_SplitsByType_AndLoadsViolations()
        {
            ScriptQualityIndicators();
            using (var bll = Bll()) bll.SetQualityIndicators();
            Assert.AreEqual(1, _snap.BusinessCriteriaResults.Count());
            Assert.AreEqual(1, _snap.TechnicalCriteriaResults.Count());
            Assert.AreEqual(1, _snap.QualityRulesResults.Count());
            Assert.AreEqual(1, _snap.QualityDistributionsResults.Count());
            Assert.AreEqual(1, _snap.QualityMeasuresResults.Count());
            Assert.AreEqual(2, _snap.BusinessCriteriaResults.First().CriticalRulesViolation.Count());
            Assert.AreEqual(2, _snap.BusinessCriteriaResults.First().NonCriticalRulesViolation.Count());
            Assert.AreEqual(2, _snap.TechnicalCriteriaResults.First().RulesViolation.Count());
            // violations requested with cc / nc / c criticities
            var crit = _repo.Calls.Where(c => c.Key == "GetRulesViolations").Select(c => (string)c.Value[1]).ToArray();
            CollectionAssert.AreEqual(new[] { "cc", "nc", "c" }, crit);
        }

        [TestMethod]
        public void SetQualityIndicators_NullViolations_YieldNullLists()
        {
            ScriptQualityIndicators();
            _repo.Returns("GetRulesViolations", null);
            using (var bll = Bll()) bll.SetQualityIndicators();
            Assert.IsNull(_snap.BusinessCriteriaResults.First().CriticalRulesViolation);
            Assert.IsNull(_snap.BusinessCriteriaResults.First().NonCriticalRulesViolation);
            Assert.IsNull(_snap.TechnicalCriteriaResults.First().RulesViolation);
        }

        [TestMethod]
        public void SetQualityIndicators_UnknownType_Throws()
        {
            ScriptQualityIndicators(BllData.AppRes("something-else", 1));
            using (var bll = Bll())
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => bll.SetQualityIndicators());
        }

        [TestMethod]
        public void SetModules_Delegates()
        {
            var modules = new List<CastReporting.Domain.Module>();
            _repo.Returns("GetModules", modules);
            using (var bll = Bll()) bll.SetModules();
            Assert.AreSame(modules, _snap.Modules);
        }

        [TestMethod]
        public void SetSizingMeasure_RecentVersion_FullList()
        {
            _repo.Returns("GetResultsSizingMeasures", new[] { BllData.Res(null, BllData.AppRes("technical-size-measures", 1)) });
            using (var bll = Bll()) bll.SetSizingMeasure();
            Assert.IsTrue(((string)_repo.Calls[0].Value[1]).EndsWith(",violation-statistics"));
            Assert.AreEqual(1, _snap.SizingMeasuresResults.Count());
        }

        [TestMethod]
        public void SetSizingMeasure_OldVersion_LegacyList()
        {
            _snap.AdgVersion = "7.3.0";
            _repo.Returns("GetResultsSizingMeasures", new[] { BllData.Res(null, BllData.AppRes("technical-size-measures", 1)) });
            using (var bll = Bll()) bll.SetSizingMeasure();
            Assert.IsFalse(((string)_repo.Calls[0].Value[1]).EndsWith(",violation-statistics"));
            Assert.AreEqual(1, _snap.SizingMeasuresResults.Count());
        }

        [TestMethod]
        public void SetSizingMeasure_WebException_FallsBackToLegacyList()
        {
            int n = 0;
            _repo.On("GetResultsSizingMeasures", a =>
            {
                if (n++ == 0) throw new WebException("no");
                return new[] { BllData.Res(null, BllData.AppRes("technical-size-measures", 1)) };
            });
            using (var bll = Bll()) bll.SetSizingMeasure();
            Assert.AreEqual(2, _repo.CountOf("GetResultsSizingMeasures"));
            Assert.AreEqual(1, _snap.SizingMeasuresResults.Count());
        }

        [TestMethod]
        public void SetConfigurationBusinessCriterias_ReplacesByFullCriteria()
        {
            _repo.Returns("GetConfBusinessCriteriaBySnapshot", new[] { new QIBusinessCriteria { HRef = "a" }, new QIBusinessCriteria { HRef = "b" } });
            _repo.On("GetConfBusinessCriteria", a => new QIBusinessCriteria { HRef = (string)a[0], Name = "full-" + a[0] });
            using (var bll = Bll()) bll.SetConfigurationBusinessCriterias();
            CollectionAssert.AreEqual(new[] { "full-a", "full-b" }, _snap.QIBusinessCriterias.Select(q => q.Name).ToArray());
            Assert.AreEqual(5L, _repo.Calls.First(c => c.Key == "GetConfBusinessCriteriaBySnapshot").Value[1]);
            Assert.AreEqual("DOM", _repo.Calls.First(c => c.Key == "GetConfBusinessCriteriaBySnapshot").Value[0]);
        }

        [TestMethod]
        public void SetComplexity_AggregatesEveryDistribution()
        {
            int distributions = Enum.GetValues(typeof(Constants.QualityDistribution)).Length;
            _repo.Returns("GetComplexityIndicators", new[] { BllData.Res(null, BllData.AppRes("quality-distributions", 1), BllData.AppRes("quality-distributions", 2)) });
            using (var bll = Bll()) bll.SetComplexity();
            Assert.AreEqual(distributions, _repo.CountOf("GetComplexityIndicators"));
            Assert.AreEqual(2 * distributions, _snap.CostComplexityResults.Count());
        }

        [TestMethod]
        public void SetActionsPlan_Success()
        {
            var plan = new List<ActionPlan>();
            _repo.Returns("GetActionPlanBySnapshot", plan);
            using (var bll = Bll()) bll.SetActionsPlan();
            Assert.AreSame(plan, _snap.ActionsPlan);
        }

        [TestMethod]
        public void SetActionsPlan_ExpectedException_NullPlan()
        {
            _snap.ActionsPlan = new List<ActionPlan>();
            _repo.Throws("GetActionPlanBySnapshot", new FormatException("bad"));
            using (var bll = Bll()) bll.SetActionsPlan();
            Assert.IsNull(_snap.ActionsPlan);
        }

        [TestMethod]
        public void BuildSnapshotResult_WithAndWithoutActionPlan()
        {
            ScriptQualityIndicators();
            _repo.Returns("GetModules", new List<CastReporting.Domain.Module>())
                 .Returns("GetResultsSizingMeasures", new[] { BllData.Res(null, BllData.AppRes("technical-size-measures", 1)) })
                 .Returns("GetConfBusinessCriteriaBySnapshot", new[] { new QIBusinessCriteria { HRef = "bc/1" } })
                 .Returns("GetConfBusinessCriteria", new QIBusinessCriteria { HRef = "bc/1" })
                 .Returns("GetComplexityIndicators", new Result[0])
                 .Returns("GetActionPlanBySnapshot", new List<ActionPlan>());
            SnapshotBLL.BuildSnapshotResult(_cnx, _snap, false);
            Assert.IsNull(_snap.ActionsPlan);
            Assert.IsNotNull(_snap.Modules);
            Assert.IsNotNull(_snap.CostComplexityResults);
            SnapshotBLL.BuildSnapshotResult(_cnx, _snap, true);
            Assert.IsNotNull(_snap.ActionsPlan);
        }

        // ---------------------------------------------------------------- simple pass-through methods

        private sealed class Case
        {
            public string Name;
            public string RepoMethod;
            public Func<SnapshotBLL, object> Invoke;
            public object Value;
        }

        private IEnumerable<Case> Cases()
        {
            yield return new Case { Name = "GetTransactions", RepoMethod = "GetTransactions", Value = new List<Transaction>(), Invoke = b => b.GetTransactions("h", "bc", 5) };
            yield return new Case { Name = "GetBackgroundFacts", RepoMethod = "GetResultsBackgroundFacts", Value = new List<Result>(), Invoke = b => b.GetBackgroundFacts("h", "bf") };
            yield return new Case { Name = "GetBackgroundFacts4", RepoMethod = "GetResultsBackgroundFacts", Value = new List<Result>(), Invoke = b => b.GetBackgroundFacts("h", "bf", true, true) };
            yield return new Case { Name = "GetSizingMeasureResults", RepoMethod = "GetResultsSizingMeasures", Value = new List<Result>(), Invoke = b => b.GetSizingMeasureResults("h", "sm") };
            yield return new Case { Name = "GetQualityIndicatorResults", RepoMethod = "GetResultsQualityIndicators", Value = new List<Result>(), Invoke = b => b.GetQualityIndicatorResults("h", "qi") };
            yield return new Case { Name = "GetCommonCategories", RepoMethod = "GetCommonCategories", Value = new List<CommonCategories>(), Invoke = b => b.GetCommonCategories(_cnx) };
            yield return new Case { Name = "GetIfpugFunctions", RepoMethod = "GetIfpugFunctions", Value = new List<IfpugFunction>(), Invoke = b => b.GetIfpugFunctions("h", 3) };
            yield return new Case { Name = "GetIfpugFunctionsEvolutions", RepoMethod = "GetIfpugFunctionsEvolutions", Value = new List<IfpugFunction>(), Invoke = b => b.GetIfpugFunctionsEvolutions("h", 3) };
            yield return new Case { Name = "GetOmgFunctionsEvolutions", RepoMethod = "GetOmgFunctionsEvolutions", Value = new List<OmgFunction>(), Invoke = b => b.GetOmgFunctionsEvolutions("h", 3) };
            yield return new Case { Name = "GetOmgFunctionsTechnical", RepoMethod = "GetOmgFunctionsTechnical", Value = new List<OmgFunctionTechnical>(), Invoke = b => b.GetOmgFunctionsTechnical("h", 3) };
            yield return new Case { Name = "GetOmgTechnicalDebtDetailsForSnapshots", RepoMethod = "GetOmgTechnicalDebtDetails", Value = new List<Result>(), Invoke = b => b.GetOmgTechnicalDebtDetailsForSnapshots("app", 7, "1,2") };
            yield return new Case { Name = "GetMetricTopArtefact", RepoMethod = "GetMetricTopArtefact", Value = new List<MetricTopArtifact>(), Invoke = b => b.GetMetricTopArtefact("h", "rule", 3) };
            yield return new Case { Name = "GetViolationsListIDbyBC", RepoMethod = "GetViolationsListIDbyBC", Value = new List<Violation>(), Invoke = b => b.GetViolationsListIDbyBC("h", "rule", "bc", 3, "java") };
            yield return new Case { Name = "GetRemovedViolationsbyBC", RepoMethod = "GetRemovedViolations", Value = new List<Violation>(), Invoke = b => b.GetRemovedViolationsbyBC("h", "bc", 3, "crit") };
            yield return new Case { Name = "GetViolationsInActionPlan", RepoMethod = "GetViolationsInActionPlan", Value = new List<Violation>(), Invoke = b => b.GetViolationsInActionPlan("h", 3) };
            yield return new Case { Name = "GetTypedComponent", RepoMethod = "GetTypedComponent", Value = new TypedComponent(), Invoke = b => b.GetTypedComponent("d", "c", "s") };
            yield return new Case { Name = "GetComponents", RepoMethod = "GetComponents", Value = new List<Component>(), Invoke = b => b.GetComponents("h", "bc", 3) };
            yield return new Case { Name = "GetComponentsByProperties", RepoMethod = "GetComponentsWithProperties", Value = new List<ComponentWithProperties>(), Invoke = b => b.GetComponentsByProperties("h", 1, "p1", "p2", "o1", "o2", 3) };
            yield return new Case { Name = "GetComponentsByModule", RepoMethod = "GetComponentsByModule", Value = new List<Component>(), Invoke = b => b.GetComponentsByModule("d", 1, 2, "bc", 3) };
            yield return new Case { Name = "GetAssociatedValue", RepoMethod = "GetAssociatedValue", Value = new AssociatedValue(), Invoke = b => b.GetAssociatedValue("d", "c", "s", "m") };
            yield return new Case { Name = "GetAssociatedValuePath", RepoMethod = "GetAssociatedValuePath", Value = new AssociatedValuePath(), Invoke = b => b.GetAssociatedValuePath("d", "c", "s", "m") };
            yield return new Case { Name = "GetAssociatedValueGroup", RepoMethod = "GetAssociatedValueGroup", Value = new AssociatedValueGroup(), Invoke = b => b.GetAssociatedValueGroup("d", "c", "s", "m") };
            yield return new Case { Name = "GetAssociatedValueObject", RepoMethod = "GetAssociatedValueObject", Value = new AssociatedValueObject(), Invoke = b => b.GetAssociatedValueObject("d", "c", "s", "m") };
        }

        [TestMethod]
        public void PassThroughMethods_ReturnRepositoryValue()
        {
            var failures = new List<string>();
            foreach (var c in Cases())
            {
                _repo.Calls.Clear();
                _repo.Returns(c.RepoMethod, c.Value);
                using (var bll = Bll())
                {
                    if (!ReferenceEquals(c.Invoke(bll), c.Value)) failures.Add(c.Name + " value");
                }
                if (_repo.CountOf(c.RepoMethod) != 1) failures.Add(c.Name + " calls");
            }
            Assert.AreEqual(0, failures.Count, string.Join(", ", failures));
        }

        [TestMethod]
        public void PassThroughMethods_ExpectedExceptionsGiveNull_UnexpectedPropagate()
        {
            var failures = new List<string>();
            foreach (var c in Cases())
            {
                using (var bll = Bll())
                {
                    foreach (Exception ex in new Exception[] { new FormatException("f"), new ArgumentNullException("n"), new ArgumentOutOfRangeException("r") })
                    {
                        _repo.Throws(c.RepoMethod, ex);
                        if (c.Invoke(bll) != null) failures.Add(c.Name + " " + ex.GetType().Name);
                    }
                    _repo.Throws(c.RepoMethod, new InvalidOperationException("unexpected"));
                    try { c.Invoke(bll); failures.Add(c.Name + " did not propagate"); }
                    catch (InvalidOperationException) { }
                }
            }
            Assert.AreEqual(0, failures.Count, string.Join(", ", failures));
        }

        [TestMethod]
        public void PassThroughMethods_UseSnapshotHrefWhereDocumented()
        {
            _repo.Returns("GetTransactions", new List<Transaction>());
            _repo.Returns("GetIfpugFunctionsEvolutions", new List<IfpugFunction>());
            _repo.Returns("GetOmgFunctionsTechnical", new List<OmgFunctionTechnical>());
            _repo.Returns("GetMetricTopArtefact", new List<MetricTopArtifact>());
            _repo.Returns("GetComponents", new List<Component>());
            using (var bll = Bll())
            {
                bll.GetTransactions("ignored", "bc", 1);
                bll.GetIfpugFunctionsEvolutions("ignored", 1);
                bll.GetOmgFunctionsTechnical("ignored", 1);
                bll.GetMetricTopArtefact("ignored", "r", 1);
                bll.GetComponents("ignored", "bc", 1);
            }
            Assert.IsTrue(_repo.Calls.All(c => (string)c.Value[0] == SnapHref));
        }

        [TestMethod]
        public void GetBackgroundFacts_ModulesAndTechnologiesFlags()
        {
            _repo.Returns("GetResultsBackgroundFacts", new List<Result>());
            using (var bll = Bll())
            {
                bll.GetBackgroundFacts("h", "bf", true, false);
                bll.GetBackgroundFacts("h", "bf", false, true);
            }
            // args: href, facts, snapshots, technologies, modules
            Assert.AreEqual("$all", _repo.Calls[0].Value[4]);
            Assert.AreEqual(string.Empty, _repo.Calls[0].Value[3]);
            Assert.AreEqual(string.Empty, _repo.Calls[1].Value[4]);
            Assert.AreEqual("$all", _repo.Calls[1].Value[3]);
        }

        // ---------------------------------------------------------------- standards

        private static Result StdResult(params int[] keys)
        {
            return BllData.Res(null, keys.Select(k => BllData.AppRes("quality-rules", k)).ToArray());
        }

        [TestMethod]
        public void QualityStandardsRulesResults_CompliantVersion()
        {
            var res = new[] { StdResult(1) };
            _repo.Returns("GetResultsQualityStandardsRules", res);
            using (var bll = Bll())
            {
                Assert.AreSame(res, bll.GetQualityStandardsRulesResults("h", "tag", true));
                Assert.AreSame(res, bll.GetQualityStandardsRulesResults("h", "tag"));
            }
            Assert.AreEqual(true, _repo.Calls[0].Value[4]);
            Assert.AreEqual(false, _repo.Calls[1].Value[4]);
        }

        [TestMethod]
        public void QualityStandardsRulesResults_OldVersion_ReturnsNullWithoutCall()
        {
            _snap.AdgVersion = "8.3.0";
            using (var bll = Bll()) Assert.IsNull(bll.GetQualityStandardsRulesResults("h", "tag"));
            Assert.AreEqual(0, _repo.Calls.Count);
        }

        [TestMethod]
        public void QualityStandardsRulesResults_WebException_Null()
        {
            _repo.Throws("GetResultsQualityStandardsRules", new WebException("x"));
            using (var bll = Bll()) Assert.IsNull(bll.GetQualityStandardsRulesResults("h", "tag"));
        }

        [TestMethod]
        public void QualityStandardsTagsResults_AllBranches()
        {
            var res = new[] { StdResult(1) };
            _repo.Returns("GetResultsQualityStandardsTags", res);
            using (var bll = Bll()) Assert.AreSame(res, bll.GetQualityStandardsTagsResults("h", "tag"));
            _repo.Throws("GetResultsQualityStandardsTags", new WebException("x"));
            using (var bll = Bll()) Assert.IsNull(bll.GetQualityStandardsTagsResults("h", "tag"));
            _snap.AdgVersion = "8.2.0";
            using (var bll = Bll()) Assert.IsNull(bll.GetQualityStandardsTagsResults("h", "tag"));
        }

        [TestMethod]
        public void QualityStandardsRulesList_CollectsRuleKeys()
        {
            _repo.Returns("GetResultsQualityStandardsRules", new[] { StdResult(10, 11), StdResult(12) });
            using (var bll = Bll())
                CollectionAssert.AreEqual(new[] { "10", "11", "12" }, bll.GetQualityStandardsRulesList("h", "tag").ToArray());
        }

        [TestMethod]
        public void QualityStandardsRulesList_NullOldVersionAndWebException()
        {
            using (var bll = Bll()) Assert.IsNull(bll.GetQualityStandardsRulesList("h", "tag")); // repository returns null
            _repo.Throws("GetResultsQualityStandardsRules", new WebException("x"));
            using (var bll = Bll()) Assert.IsNull(bll.GetQualityStandardsRulesList("h", "tag"));
            _snap.AdgVersion = "8.1.0";
            using (var bll = Bll()) Assert.IsNull(bll.GetQualityStandardsRulesList("h", "tag"));
        }

        // ---------------------------------------------------------------- source code

        private const string FileHref = "DOM/local-sites/7/file-contents/9";

        private static CodeBookmark Bookmark(int start, int end)
        {
            return new CodeBookmark { CodeFragment = BllData.Fragment("f.java", FileHref, start, end) };
        }

        private static List<string> Lines(int n, string text = "line")
        {
            return Enumerable.Range(0, n).Select(i => text + i).ToList();
        }

        [TestMethod]
        public void GetSourceCodeBookmark_ReturnsLinesAroundBookmark()
        {
            _repo.Returns("GetFileContent", Lines(5));
            using (var bll = Bll())
            {
                var code = bll.GetSourceCodeBookmark("DOM", Bookmark(10, 10), 2);
                CollectionAssert.AreEqual(new[] { 8, 9, 10, 11, 12 }, code.Keys.ToArray());
                Assert.AreEqual("line0", code[8]);
            }
            CollectionAssert.AreEqual(new object[] { "DOM", "7", "9", 8, 12 }, _repo.Calls[0].Value);
        }

        [TestMethod]
        public void GetSourceCodeBookmark_NegativeStart_UsesStartLine_StripsControlChars_TruncatesLongLines()
        {
            var lines = Lines(7);
            lines[0] = "ab\u001acd";
            lines[1] = new string('x', 300);
            _repo.Returns("GetFileContent", lines);
            using (var bll = Bll())
            {
                var code = bll.GetSourceCodeBookmark("DOM", Bookmark(1, 2), 3);
                Assert.AreEqual(1, code.Keys.First());
                Assert.AreEqual("abcd", code[1]);
                Assert.AreEqual(new string('x', 120) + "(...)", code[2]);
            }
        }

        // COBOL declaration of a control character, and characters which must be kept
        private const string ControlCharLine = "       02 DFHBMPEM PICTURE X VALUE IS '\u0019'.";
        private const string CleanedControlCharLine = "       02 DFHBMPEM PICTURE X VALUE IS ''.";
        private const string KeptLine = "\tif (x)\r\n \uD83D\uDE00";

        [TestMethod]
        public void GetSourceCodeBookmark_RemovesCharactersForbiddenInXml()
        {
            _repo.Returns("GetFileContent", new List<string> { ControlCharLine, KeptLine, "a\u0000b\uD83Dc\uFFFF" });
            using (var bll = Bll())
            {
                var code = bll.GetSourceCodeBookmark("DOM", Bookmark(2, 2), 1);
                CollectionAssert.AreEqual(new[] { CleanedControlCharLine, KeptLine, "abc" }, code.Values.ToArray());
            }
        }

        [TestMethod]
        public void GetSourceCode_RemovesCharactersForbiddenInXml()
        {
            _repo.Returns("GetSourceCode", new[] { BllData.Fragment("a", FileHref, 1, 3) });
            _repo.Returns("GetFileContent", new List<string> { ControlCharLine, KeptLine, new string('z', 119) + "\uD83D\uDE00" + new string('z', 200) });
            using (var bll = Bll())
            {
                var code = bll.GetSourceCode("DOM", "5", "c", 3, true)[0].Item2;
                Assert.AreEqual(CleanedControlCharLine, code[1]);
                Assert.AreEqual(KeptLine, code[2]);
                Assert.AreEqual(new string('z', 119) + "(...)", code[3], "a surrogate pair is not cut in two");
            }
        }

        [TestMethod]
        public void GetSourceCode_LinesCanBeSavedInAWordDocument()
        {
            _repo.Returns("GetSourceCode", new[] { BllData.Fragment("a", FileHref, 1, 1) });
            _repo.Returns("GetFileContent", new List<string> { ControlCharLine });
            using (var bll = Bll())
            using (var stream = new MemoryStream())
            {
                string line = bll.GetSourceCode("DOM", "5", "c", 1, true)[0].Item2[1];
                using (var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
                {
                    doc.AddMainDocumentPart().Document = new W.Document(new W.Body(new W.Paragraph(new W.Run(new W.Text(line)))));
                }
                Assert.IsTrue(stream.Length > 0);
            }
        }

        [TestMethod]
        public void GetSourceCodeBookmark_NotEnoughLines_ReturnsNull()
        {
            _repo.Returns("GetFileContent", Lines(2));
            using (var bll = Bll()) Assert.IsNull(bll.GetSourceCodeBookmark("DOM", Bookmark(10, 10), 2));
        }

        [TestMethod]
        public void GetSourceCodeBookmark_BadHref_ReturnsNull()
        {
            var bm = new CodeBookmark { CodeFragment = BllData.Fragment("f", "DOM/x/1/y/z", 1, 1) };
            _repo.Returns("GetFileContent", Lines(3));
            using (var bll = Bll()) Assert.IsNotNull(bll.GetSourceCodeBookmark("DOM", bm, 1));
            _repo.Throws("GetFileContent", new ArgumentException("x"));
            using (var bll = Bll()) Assert.IsNull(bll.GetSourceCodeBookmark("DOM", bm, 1));
        }

        [TestMethod]
        public void GetSourceCode_WithoutCodeLines_OnlyPaths()
        {
            _repo.Returns("GetSourceCode", new[] { BllData.Fragment("a.java", FileHref, 1, 5), BllData.Fragment("b.java", FileHref, 2, 3) });
            using (var bll = Bll())
            {
                var res = bll.GetSourceCode("DOM", "5", "c", 2, false);
                CollectionAssert.AreEqual(new[] { "a.java", "b.java" }, res.Select(t => t.Item1).ToArray());
                Assert.IsTrue(res.All(t => t.Item2.Count == 0));
            }
            Assert.AreEqual(0, _repo.CountOf("GetFileContent"));
        }

        [TestMethod]
        public void GetSourceCode_WithCodeLines_ComputesRanges()
        {
            // fragments: normal range wider than offset / short range / unknown start & end
            _repo.Returns("GetSourceCode", new[]
            {
                BllData.Fragment("wide.java", FileHref, 10, 50),
                BllData.Fragment("short.java", FileHref, 10, 11),
                BllData.Fragment("noend.java", FileHref, 0, 0)
            });
            _repo.On("GetFileContent", a => Enumerable.Range((int)a[3], (int)a[4] - (int)a[3] + 1).Select(i => i == 10 ? "t\u001aab" : "l" + i).ToList());
            using (var bll = Bll())
            {
                var res = bll.GetSourceCode("DOM", "5", "c", 3, true);
                Assert.AreEqual(3, res.Count);
                CollectionAssert.AreEqual(new[] { 10, 11, 12, 13 }, res[0].Item2.Keys.ToArray());
                Assert.AreEqual("tab", res[0].Item2[10]);
                CollectionAssert.AreEqual(new[] { 10, 11 }, res[1].Item2.Keys.ToArray());
                CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, res[2].Item2.Keys.ToArray());
            }
        }

        [TestMethod]
        public void GetSourceCode_LongLineIsTruncated()
        {
            _repo.Returns("GetSourceCode", new[] { BllData.Fragment("a", FileHref, 1, 1) });
            _repo.Returns("GetFileContent", new List<string> { new string('y', 400) });
            using (var bll = Bll())
                Assert.AreEqual(new string('y', 120) + "(...)", bll.GetSourceCode("DOM", "5", "c", 1, true)[0].Item2[1]);
        }

        [TestMethod]
        public void GetSourceCode_NoFragments_ReturnsNull()
        {
            _repo.Returns("GetSourceCode", new CodeFragment[0]);
            using (var bll = Bll()) Assert.IsNull(bll.GetSourceCode("DOM", "5", "c", 1, true));
        }

        [TestMethod]
        public void GetSourceCode_Exceptions()
        {
            _repo.Returns("GetSourceCode", new[] { BllData.Fragment("a", FileHref, 1, 1) });
            _repo.Throws("GetFileContent", new ArgumentException("x"));
            using (var bll = Bll()) Assert.IsNull(bll.GetSourceCode("DOM", "5", "c", 1, true));
            _repo.Throws("GetSourceCode", new InvalidOperationException("unexpected"));
            using (var bll = Bll())
                Assert.ThrowsException<InvalidOperationException>(() => bll.GetSourceCode("DOM", "5", "c", 1, true));
        }

        [TestMethod]
        public void GetComponentFilePath_ReturnsNameAndLines()
        {
            _repo.Returns("GetSourceCode", new[] { BllData.Fragment("a.java", FileHref, 3, 9), BllData.Fragment("b.java", FileHref, 1, 2) });
            using (var bll = Bll())
            {
                var res = bll.GetComponentFilePath("DOM", "c", "5");
                Assert.AreEqual(2, res.Count);
                Assert.AreEqual(Tuple.Create("a.java", 3, 9), res[0]);
            }
        }

        [TestMethod]
        public void GetComponentFilePath_EmptyAndErrors_ReturnEmptyList()
        {
            _repo.Returns("GetSourceCode", new CodeFragment[0]);
            using (var bll = Bll()) Assert.AreEqual(0, bll.GetComponentFilePath("DOM", "c", "5").Count);
            _repo.Throws("GetSourceCode", new ArgumentNullException("x"));
            using (var bll = Bll()) Assert.AreEqual(0, bll.GetComponentFilePath("DOM", "c", "5").Count);
        }
    }
}
