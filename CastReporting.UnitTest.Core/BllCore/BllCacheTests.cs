using CastReporting.BLL;
using CastReporting.Domain;
using CastReporting.Mediation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace CastReporting.UnitTest.BllCore
{
    [TestClass]
    public class BllCacheTests
    {
        private WSConnection _cnx;
        private BllFakeRepository _repo;

        [TestInitialize]
        public void Init()
        {
            BllHarness.Reset();
            _cnx = BllHarness.NewConnection();
            _repo = BllHarness.Install(_cnx);
        }

        [TestCleanup]
        public void Clean()
        {
            BaseBLL.ParallelRequests = 0;
            BllHarness.Reset();
        }

        private SnapshotBLL Bll() { return new SnapshotBLL(_cnx, BllData.Snap("DOM/applications/1/snapshots/5", "8.3.10")); }

        private int Count(string method) { return _repo.Calls.Count(c => c.Key == method); }

        private void CheckCached<T>(string method, T value, Func<SnapshotBLL, string, string, T> call) where T : class
        {
            _repo.Returns(method, value);
            using (var bll = Bll())
            {
                Assert.AreSame(value, call(bll, "c1", "m1"));
                Assert.AreSame(value, call(bll, "c1", "m1"));
                Assert.AreEqual(1, Count(method), method);
                call(bll, "c2", "m1");
                Assert.AreEqual(2, Count(method), method);
            }
            // a new instance, i.e. a new report generation, asks the server again
            using (var bll = Bll()) call(bll, "c1", "m1");
            Assert.AreEqual(3, Count(method), method);
        }

        [TestMethod]
        public void GetTypedComponent_IsCachedPerInstance()
        {
            CheckCached("GetTypedComponent", new TypedComponent(), (b, c, m) => b.GetTypedComponent("d", c, "s"));
        }

        [TestMethod]
        public void GetAssociatedValues_AreCachedPerInstance()
        {
            CheckCached("GetAssociatedValue", new AssociatedValue(), (b, c, m) => b.GetAssociatedValue("d", c, "s", m));
            CheckCached("GetAssociatedValuePath", new AssociatedValuePath(), (b, c, m) => b.GetAssociatedValuePath("d", c, "s", m));
            CheckCached("GetAssociatedValueGroup", new AssociatedValueGroup(), (b, c, m) => b.GetAssociatedValueGroup("d", c, "s", m));
            CheckCached("GetAssociatedValueObject", new AssociatedValueObject(), (b, c, m) => b.GetAssociatedValueObject("d", c, "s", m));
        }

        [TestMethod]
        public void GetAssociatedValue_DependsOnTheMetric()
        {
            _repo.Returns("GetAssociatedValue", new AssociatedValue());
            using (var bll = Bll())
            {
                bll.GetAssociatedValue("d", "c", "s", "m1");
                bll.GetAssociatedValue("d", "c", "s", "m2");
            }
            Assert.AreEqual(2, Count("GetAssociatedValue"));
        }

        [TestMethod]
        public void SourceCode_IsSharedBetweenFilePathAndSourceCode()
        {
            var fragments = new List<CodeFragment> { BllData.Fragment("f.cs", "DOM/local-sites/7/file-contents/9", 3, 4) };
            _repo.Returns("GetSourceCode", fragments);
            using (var bll = Bll())
            {
                Assert.AreEqual("f.cs", bll.GetComponentFilePath("d", "c", "s").Single().Item1);
                Assert.AreEqual("f.cs", bll.GetSourceCode("d", "s", "c", 6, false).Single().Item1);
                Assert.AreEqual("f.cs", bll.GetComponentFilePath("d", "c", "s").Single().Item1);
            }
            Assert.AreEqual(1, Count("GetSourceCode"));
        }

        [TestMethod]
        public void FailedCall_IsNotCached()
        {
            _repo.Throws("GetTypedComponent", new FormatException("x"));
            using (var bll = Bll())
            {
                Assert.IsNull(bll.GetTypedComponent("d", "c", "s"));
                Assert.IsNull(bll.GetTypedComponent("d", "c", "s"));
            }
            Assert.AreEqual(2, Count("GetTypedComponent"));
        }

        [TestMethod]
        public void NullAnswer_IsNotCached()
        {
            _repo.Returns("GetTypedComponent", null);
            using (var bll = Bll())
            {
                Assert.IsNull(bll.GetTypedComponent("d", "c", "s"));
                Assert.IsNull(bll.GetTypedComponent("d", "c", "s"));
            }
            Assert.AreEqual(2, Count("GetTypedComponent"));
        }

        private static IEnumerable<Tuple<string, string>> Violations(params string[] components)
        {
            return components.Select(c => Tuple.Create(c, "m"));
        }

        [TestMethod]
        public void Prefetch_LoadsEachComponentOnce_ThenRowsUseTheCache()
        {
            _repo.Returns("GetTypedComponent", new TypedComponent());
            _repo.Returns("GetAssociatedValue", new AssociatedValue { Type = "integer" });
            _repo.Returns("GetSourceCode", new List<CodeFragment>());
            using (var bll = Bll())
            {
                bll.PrefetchViolationsData("d", "s", "s", Violations("c1", "c2", "c1"));
                bll.GetTypedComponent("d", "c1", "s");
                bll.GetAssociatedValue("d", "c2", "s", "m");
                bll.GetComponentFilePath("d", "c1", "s");
            }
            Assert.AreEqual(2, Count("GetTypedComponent"));
            Assert.AreEqual(2, Count("GetAssociatedValue"));
            Assert.AreEqual(2, Count("GetSourceCode"));
        }

        [TestMethod]
        public void Prefetch_RequestsTheValueMatchingItsType()
        {
            _repo.Returns("GetAssociatedValue", new AssociatedValue { Type = "path" });
            _repo.Returns("GetAssociatedValuePath", null);
            _repo.Returns("GetSourceCode", new List<CodeFragment>());
            using (var bll = Bll()) bll.PrefetchViolationsData("d", "s", "s", Violations("c1"));
            Assert.AreEqual(1, Count("GetAssociatedValuePath"));
            Assert.AreEqual(0, Count("GetAssociatedValueGroup"));
            Assert.AreEqual(1, Count("GetSourceCode"));
        }

        [TestMethod]
        public void Prefetch_IgnoresFailures()
        {
            _repo.Throws("GetTypedComponent", new InvalidCastException("x"));
            using (var bll = Bll()) bll.PrefetchViolationsData("d", "s", "s", Violations("c1", "c2"));
            Assert.AreEqual(2, Count("GetTypedComponent"));
        }

        [TestMethod]
        public void ParallelRequests_DefaultsTo5_AndIsLimitedTo10()
        {
            BaseBLL.ParallelRequests = 3;
            Assert.AreEqual(3, BaseBLL.ParallelRequests);
            BaseBLL.ParallelRequests = 25;
            Assert.AreEqual(10, BaseBLL.ParallelRequests);
            BaseBLL.ParallelRequests = 0;
            Assert.AreEqual(5, BaseBLL.ParallelRequests);
        }

        [TestMethod]
        public void RequestThrottle_IsAStrictLimit_WhateverTheNumberOfThreads()
        {
            RequestThrottle.Limit = 2;
            int running = 0, max = 0;
            object sync = new object();
            var threads = Enumerable.Range(0, 8).Select(i => new Thread(() => RequestThrottle.Run(() =>
            {
                lock (sync) max = Math.Max(max, ++running);
                Thread.Sleep(30);
                lock (sync) running--;
                return i;
            }))).ToList();
            threads.ForEach(t => t.Start());
            threads.ForEach(t => t.Join());
            Assert.AreEqual(2, max);
        }

        [TestMethod]
        public void RequestThrottle_ReleasesTheSlotOfAFailedRequest()
        {
            RequestThrottle.Limit = 1;
            Assert.ThrowsException<InvalidOperationException>(() => RequestThrottle.Run<int>(() => throw new InvalidOperationException()));
            Assert.AreEqual(1, RequestThrottle.Run(() => 1));
        }

        private int MaxSimultaneousRequests(int parallelRequests)
        {
            BaseBLL.ParallelRequests = parallelRequests;
            int running = 0, max = 0;
            object sync = new object();
            _repo.On("GetTypedComponent", _ =>
            {
                lock (sync) max = Math.Max(max, ++running);
                Thread.Sleep(30);
                lock (sync) running--;
                return new TypedComponent();
            });
            using (var bll = Bll()) bll.PrefetchViolationsData("d", "s", "s", Violations("c1", "c2", "c3", "c4", "c5", "c6"));
            Assert.AreEqual(6, Count("GetTypedComponent"));
            return max;
        }

        [TestMethod]
        public void Prefetch_OneRequestAtATime()
        {
            Assert.AreEqual(1, MaxSimultaneousRequests(1));
        }

        [TestMethod]
        public void Prefetch_DoesNotExceedTheNumberOfParallelRequests()
        {
            int max = MaxSimultaneousRequests(3);
            Assert.IsTrue(max > 1 && max <= 3, max.ToString());
        }

        [TestMethod]
        public void GetViolationsLists_KeepsTheOrderOfTheRules()
        {
            var violations = new Dictionary<string, Violation> { { "1", new Violation() }, { "2", new Violation() }, { "3", new Violation() } };
            _repo.On("GetViolationsListIDbyBC", args =>
            {
                if ((string)args[1] == "1") Thread.Sleep(50); // the first rule answers last
                return new List<Violation> { violations[(string)args[1]] };
            });
            using (var bll = Bll())
            {
                var lists = bll.GetViolationsListsIDbyBC("h", new[] { "1", "2", "3" }, "60017", -1, "$all");
                CollectionAssert.AreEqual(violations.Values.ToArray(), lists.Select(l => l.Single()).ToArray());
            }
        }

        [TestMethod]
        public void GetViolationsLists_KeepsTheExceptionType()
        {
            _repo.Throws("GetViolationsListIDbyBC", new InvalidCastException("x"));
            using (var bll = Bll())
            {
                Assert.ThrowsException<InvalidCastException>(() => bll.GetViolationsListsIDbyBC("h", new[] { "1", "2" }, "60017", -1, "$all"));
            }
        }

        [TestMethod]
        public void PrefetchRulesAndContributors_FillTheCache()
        {
            _repo.Returns("GetSpecificRule", new RuleDescription());
            _repo.Returns("GetCriteriaContributors", new List<Contributor>());
            using (var bll = new RuleBLL(_cnx))
            {
                bll.PrefetchRules("d", new[] { "1", "2", "1" });
                bll.PrefetchCriteriaContributors("d", new[] { "10", "11" }, 5);
                bll.GetSpecificRule("d", "1");
                bll.GetCriteriaContributors("d", "10", 5);
            }
            Assert.AreEqual(2, Count("GetSpecificRule"));
            Assert.AreEqual(2, Count("GetCriteriaContributors"));
        }

        private void ScriptSourceCode()
        {
            var fragments = new List<CodeFragment> { BllData.Fragment("f.cs", "DOM/local-sites/7/file-contents/9", 3, 4) };
            _repo.Returns("GetSourceCode", fragments);
            _repo.Returns("GetFileContent", new List<string> { "a", "b", "c" });
        }

        [TestMethod]
        public void PrefetchBookmarks_LoadsTheSourceCode_ThenTheDocumentUsesTheCache()
        {
            ScriptSourceCode();
            _repo.Returns("GetAssociatedValue", new AssociatedValue { Type = "text" });
            using (var bll = Bll())
            {
                bll.PrefetchViolationsBookmarks("d", "s", "s", Violations("c1"), true);
                Assert.AreEqual(1, Count("GetFileContent"));
                Assert.AreEqual(3, bll.GetSourceCode("d", "s", "c1", 6, true).Single().Item2.Count);
            }
            Assert.AreEqual(1, Count("GetSourceCode"));
            Assert.AreEqual(1, Count("GetFileContent"));
        }

        [TestMethod]
        public void PrefetchBookmarks_LoadsTheLinesOfEachBookmark()
        {
            var bookmark = new CodeBookmark { CodeFragment = BllData.Fragment("f.cs", "DOM/local-sites/7/file-contents/9", 10, 12) };
            _repo.Returns("GetAssociatedValue", new AssociatedValue { Type = "integer", Bookmarks = new[] { new[] { bookmark } } });
            _repo.Returns("GetFileContent", Enumerable.Range(0, 9).Select(i => "line" + i).ToList());
            using (var bll = Bll())
            {
                bll.PrefetchViolationsBookmarks("d", "s", "s", Violations("c1", "c2"), true);
                Assert.IsNotNull(bll.GetSourceCodeBookmark("d", bookmark, 3));
            }
            Assert.AreEqual(1, Count("GetFileContent")); // the two violations share the same code
            Assert.AreEqual(0, Count("GetSourceCode"));
        }

        [TestMethod]
        public void PrefetchBookmarks_WithoutCodeLines_DoesNotReadTheFiles()
        {
            ScriptSourceCode();
            _repo.Returns("GetAssociatedValue", new AssociatedValue { Type = "percentage" });
            using (var bll = Bll()) bll.PrefetchViolationsBookmarks("d", "s", "s", Violations("c1"), false);
            Assert.AreEqual(1, Count("GetSourceCode"));
            Assert.AreEqual(0, Count("GetFileContent"));
        }

        [TestMethod]
        public void EmptyFileContent_IsNotCached()
        {
            ScriptSourceCode();
            _repo.Returns("GetFileContent", new List<string>());
            using (var bll = Bll())
            {
                bll.GetSourceCode("d", "s", "c", 6, true);
                bll.GetSourceCode("d", "s", "c", 6, true);
            }
            Assert.AreEqual(2, Count("GetFileContent"));
        }

        [TestMethod]
        public void GetSpecificRule_IsCachedPerInstance()
        {
            var rule = new RuleDescription();
            _repo.Returns("GetSpecificRule", rule);
            using (var bll = new RuleBLL(_cnx))
            {
                Assert.AreSame(rule, bll.GetSpecificRule("d", "1"));
                Assert.AreSame(rule, bll.GetSpecificRule("d", "1"));
                bll.GetSpecificRule("d", "2");
            }
            Assert.AreEqual(2, Count("GetSpecificRule"));
            using (var bll = new RuleBLL(_cnx)) bll.GetSpecificRule("d", "1");
            Assert.AreEqual(3, Count("GetSpecificRule"));
        }
    }
}
