using CastReporting.BLL;
using CastReporting.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.UnitTest.BllCore
{
    [TestClass]
    public class BllBaseCommonRuleTests
    {
        private sealed class ProbeBLL : BaseBLL
        {
            public ProbeBLL(WSConnection c) : base(c) { }
            public ProbeBLL() { }
            public CastReporting.Repositories.Interfaces.ICastRepsitory Repo() { return GetRepository(); }
            public static CastReporting.Repositories.Interfaces.ICastRepsitory Repo(WSConnection c, bool drop) { return GetRepository(c, drop); }
            public static CastReporting.Repositories.Interfaces.IExtendRepository Extend(string url) { return GetExtendRepository(url, "key"); }
        }

        [TestInitialize]
        public void Init() { BllHarness.Reset(); }

        [TestCleanup]
        public void Clean() { BllHarness.Reset(); }

        [TestMethod]
        public void GetRepository_UsesCacheAndCreatesWhenMissing()
        {
            var cnx = BllHarness.NewConnection();
            using (var bll = new ProbeBLL(cnx))
            {
                var first = bll.Repo();
                var second = bll.Repo();
                Assert.AreSame(first, second);
                Assert.IsNotNull(first);
            }
        }

        [TestMethod]
        public void GetRepository_NullConnection_UsesDefaultKey()
        {
            // a null connection yields the "default" key, then the repository ctor dereferences it
            using (var bll = new ProbeBLL())
            {
                try { bll.Repo(); Assert.Fail("expected NullReferenceException"); }
                catch (System.NullReferenceException) { }
            }
        }

        [TestMethod]
        public void GetRepository_Static_DropCookieOrNot()
        {
            var c1 = BllHarness.NewConnection("http://bll-a.local/rest");
            var c2 = BllHarness.NewConnection("http://bll-b.local/rest");
            var r1 = ProbeBLL.Repo(c1, true);
            var r2 = ProbeBLL.Repo(c2, false);
            Assert.AreNotSame(r1, r2);
            Assert.AreSame(r1, ProbeBLL.Repo(c1, false));
        }

        [TestMethod]
        public void GetExtendRepository_DefaultUrlWhenEmpty()
        {
            using (var r = ProbeBLL.Extend(null)) Assert.IsNotNull(r);
            using (var r = ProbeBLL.Extend("http://x.local")) Assert.IsNotNull(r);
        }

        [TestMethod]
        public void Common_CheckService_Instance()
        {
            var cnx = BllHarness.NewConnection();
            BllHarness.Install(cnx).Returns("IsServiceValid", true);
            using (var bll = new CommonBLL(cnx)) Assert.IsTrue(bll.CheckService());
        }

        [TestMethod]
        public void Common_Static_UsesRepository()
        {
            var cnx = BllHarness.NewConnection();
            BllHarness.Install(cnx).Returns("IsServiceValid", false).Returns("GetServerVersion", "1.2.3");
            Assert.IsFalse(CommonBLL.CheckService(cnx));
            Assert.AreEqual("1.2.3", CommonBLL.GetServiceVersion(cnx));
        }

        [TestMethod]
        public void Common_RealRepository_ThroughLoopbackServer()
        {
            using (var server = new BllLoopbackServer())
            {
                server.Routes["/rest/ping"] = "\"pong\"";
                server.Routes["/rest/server"] = "{\"version\":\"1.30.0\"}";
                var cnx = BllHarness.NewConnection(server.BaseUrl, "u", "p");
                Assert.IsTrue(CommonBLL.CheckService(cnx));
                Assert.AreEqual("1.30.0", CommonBLL.GetServiceVersion(cnx));
                using (var bll = new CommonBLL(BllHarness.NewConnection(server.BaseUrl + "/", "u2", "p2")))
                    Assert.IsTrue(bll.CheckService());
            }
        }

        [TestMethod]
        public void Common_ServiceDown_ReturnsFalse()
        {
            var cnx = BllHarness.NewConnection("http://127.0.0.1:1", "u", "p");
            Assert.IsFalse(CommonBLL.CheckService(cnx));
        }

        [TestMethod]
        public void Rule_DelegatesToRepository()
        {
            var cnx = BllHarness.NewConnection();
            var repo = BllHarness.Install(cnx);
            var rule = new RuleDescription();
            var tags = new List<StandardTag> { new StandardTag() };
            var viol = new List<Result> { new Result() };
            var details = new List<RuleDetails> { new RuleDetails() };
            var contrib = new List<Contributor> { new Contributor() };
            var delta = new List<DeltaComponent> { new DeltaComponent() };
            repo.Returns("GetSpecificRule", rule)
                .Returns("GetQualityStandardsTagsApplicabilityByCategory", tags)
                .Returns("GetRulesViolations", viol)
                .Returns("GetRulesDetails", details)
                .Returns("GetCriteriaContributors", contrib)
                .Returns("GetDeltaComponents", delta);
            using (var bll = new RuleBLL(cnx))
            {
                Assert.AreSame(rule, bll.GetSpecificRule("d", "r"));
                Assert.AreSame(tags, bll.GetQualityStandardTagsApplicabilityByCategory("d", "c"));
                Assert.AreSame(viol, bll.GetRulesViolations("snap", "rid"));
                Assert.AreSame(details, bll.GetRulesDetails("d", 1, 2L));
                Assert.AreSame(contrib, bll.GetCriteriaContributors("d", "t", 2L));
                Assert.AreSame(delta, bll.GetDeltaComponents("h", "added", "cur", "prev", "java"));
            }
            // argument order of the delta call: (href, current, previous, status, technology)
            var call = repo.Calls.First(c => c.Key == "GetDeltaComponents").Value;
            CollectionAssert.AreEqual(new object[] { "h", "cur", "prev", "added", "java" }, call);
            var vcall = repo.Calls.First(c => c.Key == "GetRulesViolations").Value;
            Assert.AreEqual(string.Empty, vcall[1]);
        }
    }
}
