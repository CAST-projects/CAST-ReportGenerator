using CastReporting.Domain;
using CastReporting.Domain.Core.DataObject;
using CastReporting.Mediation.Interfaces;
using CastReporting.Repositories;
using CastReporting.Repositories.Interfaces;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;

namespace CastReporting.UnitTest.Infra
{
    [DeploymentItem(@"Data/AADApplications.json", "Data")]
    [DeploymentItem(@"Data/IfpugFunctions.csv", "Data")]
    [DeploymentItem(@"Data/OmgFunctionsEvolutions.csv", "Data")]
    [DeploymentItem(@"Data/OmgFunctionsTechnical.csv", "Data")]
    [DeploymentItem(@"Data/topArtefacts3576.csv", "Data")]
    [DeploymentItem(@"Data/RemovedViolations.json", "Data")]
    [TestClass]
    public class InfraCastRepositoryTests
    {
        private const string Base = "http://cast.local/rest";

        #region test doubles

        private sealed class InfraFakeProxy : ICastProxy
        {
            public Func<string, string> Json = url => "{}";
            public Func<string, string> Csv = url => "A;B\n1;2";
            public Func<string, string> Text = url => null;
            public readonly List<string> Urls = new List<string>();
            public readonly List<RequestComplexity> Complexities = new List<RequestComplexity>();
            public bool Disposed;

            public string LastUrl { get { return Urls.Last(); } }

            private void Record(string url, RequestComplexity c)
            {
                Urls.Add(url);
                Complexities.Add(c);
            }

            public CookieContainer GetCookieContainer() { return null; }
            public void RemoveAuthenticationHeaders() { }

            public string DownloadString(string pUrl, RequestComplexity pComplexity)
            {
                Record(pUrl, pComplexity);
                return Json(pUrl);
            }

            public string DownloadString(Uri pUri, RequestComplexity pComplexity)
            {
                return DownloadString(pUri.ToString(), pComplexity);
            }

            public string DownloadCsvString(string pUrl, RequestComplexity pComplexity)
            {
                Record(pUrl, pComplexity);
                return Csv(pUrl);
            }

            public string DownloadCsvString(Uri pUri, RequestComplexity pComplexity)
            {
                return DownloadCsvString(pUri.ToString(), pComplexity);
            }

            public string DownloadText(string pUrl, RequestComplexity pComplexity)
            {
                Record(pUrl, pComplexity);
                return Text(pUrl);
            }

            public void Dispose() { Disposed = true; }
        }

        private sealed class InfraRepo : CastRepository
        {
            public InfraRepo(string url, bool apiKey, InfraFakeProxy proxy)
                : base(new WSConnection(url, "login", "pwd", "n") { ApiKey = apiKey }, null)
            {
                _Client.Dispose();
                _Client = proxy;
            }

            public void ForceConnection(string value) { _CurrentConnection = value; }
        }

        private InfraFakeProxy _proxy;
        private InfraRepo _repo;

        private ICastRepsitory Api { get { return _repo; } }

        [TestInitialize]
        public void Init()
        {
            _proxy = new InfraFakeProxy();
            _repo = new InfraRepo("http://cast.local", false, _proxy);
        }

        [TestCleanup]
        public void Cleanup()
        {
            _repo.Dispose();
        }

        private void AssertUrl(string expectedRelative, RequestComplexity expected)
        {
            Assert.AreEqual(Base + "/" + expectedRelative, _proxy.LastUrl);
            Assert.AreEqual(expected, _proxy.Complexities.Last());
        }

        #endregion

        #region construction / connection

        [TestMethod]
        public void ConnectionPropertiesComeFromWSConnection()
        {
            Assert.AreEqual(Base, _repo.CurrentConnection);
            Assert.IsFalse(_repo.CurrentApiKey);
            using (var keyRepo = new InfraRepo("http://other", true, new InfraFakeProxy()))
            {
                Assert.IsTrue(keyRepo.CurrentApiKey);
                Assert.AreEqual("http://other/rest", keyRepo.CurrentConnection);
            }
            Assert.AreSame(_proxy, _repo.GetClient());
        }

        [TestMethod]
        public void RealProxyIsCreatedByTheStockConstructor()
        {
            using (var repo = new CastRepository(new WSConnection("http://x", "l", "p", "n"), null))
            {
                Assert.IsNotNull(repo.GetClient());
                Assert.IsInstanceOfType(repo.GetClient(), typeof(CastReporting.Mediation.CastProxy));
            }
        }

        [TestMethod]
        public void CookieContainerOfPreviousClientIsReused()
        {
            var cookies = new CookieContainer();
            var previous = new CastReporting.Mediation.CastProxy("l", "p", false, true, cookies);
            using (var repo = new CastRepository(new WSConnection("http://x", "l", "p", "n"), previous))
            {
                Assert.AreSame(cookies, repo.GetClient().GetCookieContainer());
            }
            previous.Dispose();
        }

        [TestMethod]
        public void CurrentConnectionFailsWhenNotSet()
        {
            _repo.ForceConnection(null);
            Assert.ThrowsException<TypeLoadException>(() => { var c = _repo.CurrentConnection; });
        }

        [TestMethod]
        public void DisposeDisposesProxy()
        {
            _repo.Dispose();
            Assert.IsTrue(_proxy.Disposed);
        }

        [TestMethod]
        public void TrailingSlashOnConnectionAndLeadingSlashOnQueryAreNormalised()
        {
            _repo.ForceConnection("http://cast.local/rest/");
            Api.GetCommonCategories(); // query starts with "/"
            Assert.AreEqual("http://cast.local/rest/AAD/common-categories", _proxy.LastUrl);
        }

        #endregion

        #region service validity and version

        [TestMethod]
        public void IsServiceValidAcceptsPingAnswer()
        {
            _proxy.Json = u => "\"pong\"";
            Assert.IsTrue(Api.IsServiceValid());
            Assert.AreEqual(Base + "/ping", _proxy.LastUrl);

            _repo.ForceConnection(Base + "/");
            Assert.IsTrue(Api.IsServiceValid());
            Assert.AreEqual(Base + "/ping", _proxy.LastUrl);
        }

        [TestMethod]
        public void IsServiceValidIsFalseOnErrors()
        {
            _proxy.Json = u => { throw new HttpRequestException("503"); };
            Assert.IsFalse(Api.IsServiceValid());
            _proxy.Json = u => "{ not a string }";
            Assert.IsFalse(Api.IsServiceValid());
            _proxy.Json = u => null;
            Assert.IsFalse(Api.IsServiceValid());
        }

        [TestMethod]
        public void GetServerVersion()
        {
            _proxy.Json = u => "{\"href\":\"server\",\"name\":\"AIP\",\"version\":\"8.3.55\"}";
            Assert.AreEqual("8.3.55", Api.GetServerVersion());
            AssertUrl("server", RequestComplexity.Standard);

            _proxy.Json = u => { throw new HttpRequestException("nope"); };
            Assert.IsNull(Api.GetServerVersion());
        }

        #endregion

        #region generic WS error handling

        [TestMethod]
        public void RecoverableProxyErrorsGiveNull()
        {
            var failures = new Func<Exception>[]
            {
                () => new HttpRequestException("http"),
                () => new InvalidOperationException("op"),
                () => new NotSupportedException("ns"),
                () => new ArgumentNullException("arg"),
                () => new ArgumentOutOfRangeException("range"),
            };
            foreach (var failure in failures)
            {
                var ex = failure();
                _proxy.Json = u => { throw ex; };
                Assert.IsNull(Api.GetApplication("a/1"), ex.GetType().Name);
                Assert.IsNull(Api.GetApplicationsByDomain("d"), ex.GetType().Name);
            }
        }

        [TestMethod]
        public void NullBodyIsTreatedAsRecoverableError()
        {
            _proxy.Json = u => null;
            Assert.IsNull(Api.GetSnapshot("s"));
        }

        [TestMethod]
        public void UnexpectedErrorsAreNotSwallowed()
        {
            _proxy.Json = u => { throw new TimeoutException("slow"); };
            Assert.ThrowsException<TimeoutException>(() => Api.GetApplication("a/1"));
            _proxy.Json = u => "definitely not json";
            Assert.ThrowsException<SerializationException>(() => Api.GetApplication("a/1"));
        }

        [TestMethod]
        public void CsvAndTextProxyErrorsGiveNull()
        {
            _proxy.Csv = u => { throw new HttpRequestException("csv"); };
            Assert.IsNull(Api.GetIfpugFunctions("s", 5));
            _proxy.Csv = u => null;
            Assert.IsNull(Api.GetIfpugFunctions("s", 5));
            _proxy.Text = u => { throw new InvalidOperationException("text"); };
            Assert.AreEqual(0, Api.GetFileContent("d", "site", "file", 1, 2).Count);
        }

        #endregion

        #region applications, snapshots, modules

        [TestMethod]
        public void DomainsApplicationsSnapshotsModulesSystems()
        {
            _proxy.Json = u => "[{\"name\":\"x\",\"href\":\"h\"}]";

            Assert.AreEqual("x", Api.GetDomains().Single().Name);
            Assert.AreEqual(Base + "/", _proxy.LastUrl);

            Assert.AreEqual(1, Api.GetApplicationsByDomain("AED").Count());
            AssertUrl("AED/applications", RequestComplexity.Standard);

            Assert.AreEqual(1, Api.GetSnapshotsByApplication("AED/applications/3").Count());
            AssertUrl("AED/applications/3/snapshots", RequestComplexity.Standard);

            Assert.AreEqual(1, Api.GetSystemsByApplication("AED/applications/3").Count());
            AssertUrl("AED/applications/3/systems", RequestComplexity.Standard);

            Assert.AreEqual(1, Api.GetModules("AED/applications/3/snapshots/1").Count());
            AssertUrl("AED/applications/3/snapshots/1/modules", RequestComplexity.Standard);
        }

        [TestMethod]
        public void SingleObjectLookups()
        {
            _proxy.Json = u => "{\"name\":\"n\",\"href\":\"AED/x\"}";
            Assert.AreEqual("n", Api.GetApplication("AED/applications/3").Name);
            AssertUrl("AED/applications/3", RequestComplexity.Standard);
            Assert.AreEqual("n", Api.GetSnapshot("AED/applications/3/snapshots/4").Name);
            AssertUrl("AED/applications/3/snapshots/4", RequestComplexity.Standard);
            Assert.AreEqual("n", Api.GetModule("AED/modules/1").Name);
            AssertUrl("AED/modules/1", RequestComplexity.Standard);
        }

        [TestMethod]
        public void ApplicationsListFromFixture()
        {
            string json = File.ReadAllText(@"Data/AADApplications.json");
            _proxy.Json = u => json;
            var apps = Api.GetApplicationsByDomain("AAD2").ToList();
            Assert.IsTrue(apps.Count > 0);
            Assert.AreEqual("AppliAEPtran", apps[0].Name);
        }

        #endregion

        #region file content / findings

        [TestMethod]
        public void FileContentSplitsLinesAndClampsLineNumbers()
        {
            _proxy.Text = u => "line1\nline2\nline3";
            var lines = Api.GetFileContent("AED", "site", "file", 0, -5);
            CollectionAssert.AreEqual(new[] { "line1", "line2", "line3" }, lines);
            AssertUrl("AED/local-sites/site/file-contents/file?start-line=1&end-line=1", RequestComplexity.Standard);

            Api.GetFileContent("AED", "site", "file", 10, 20);
            AssertUrl("AED/local-sites/site/file-contents/file?start-line=10&end-line=20", RequestComplexity.Standard);
        }

        [TestMethod]
        public void FileContentEmptyOrMissingGivesEmptyList()
        {
            _proxy.Text = u => null;
            Assert.AreEqual(0, Api.GetFileContent("d", "s", "f", 1, 1).Count);
            _proxy.Text = u => string.Empty;
            Assert.AreEqual(0, Api.GetFileContent("d", "s", "f", 1, 1).Count);
        }

        [TestMethod]
        public void AssociatedValuesAndSourceCode()
        {
            _proxy.Json = u => "{}";
            Assert.IsNotNull(Api.GetAssociatedValue("AED", "5", "77", "60017"));
            AssertUrl("AED/components/77/snapshots/5/findings/60017", RequestComplexity.Standard);
            Assert.IsNotNull(Api.GetAssociatedValuePath("AED", "5", "77", "1"));
            AssertUrl("AED/components/77/snapshots/5/findings/1", RequestComplexity.Standard);
            Assert.IsNotNull(Api.GetAssociatedValueGroup("AED", "5", "77", "2"));
            AssertUrl("AED/components/77/snapshots/5/findings/2", RequestComplexity.Standard);
            Assert.IsNotNull(Api.GetAssociatedValueObject("AED", "5", "77", "3"));
            AssertUrl("AED/components/77/snapshots/5/findings/3", RequestComplexity.Standard);

            _proxy.Json = u => "[{\"file\":{\"href\":\"h\",\"name\":\"n\"},\"startLine\":1,\"endLine\":2,\"code\":\"x\"}]";
            Assert.AreEqual(1, Api.GetSourceCode("AED", "5", "77").Count());
            AssertUrl("AED/components/77/snapshots/5/source-codes", RequestComplexity.Standard);

            _proxy.Json = u => "{\"name\":\"c\",\"href\":\"h\",\"shortName\":\"s\"}";
            Assert.AreEqual("c", Api.GetTypedComponent("AED", "77", "5").Name);
            AssertUrl("AED/components/77/snapshots/5", RequestComplexity.Standard);
        }

        #endregion

        #region components / transactions

        [TestMethod]
        public void ComponentQueries()
        {
            _proxy.Json = u => "[]";
            Assert.AreEqual(0, Api.GetComponents("AED/snap/1", "60017", 25).Count());
            AssertUrl("AED/snap/1/components/60017?nbRows=25", RequestComplexity.Long);

            Assert.AreEqual(0, Api.GetComponentsByModule("AED", 2, 3, "60014", 10).Count());
            AssertUrl("AED/modules/2/snapshots/3/components/60014?nbRows=10", RequestComplexity.Long);

            Assert.AreEqual(0, Api.GetComponentsWithProperties("AED/snap/1", 60017, "cyclomaticComplexity", "fanOut", "DESC", "Asc", 50).Count());
            AssertUrl("AED/snap/1/components/60017?properties=(cyclomaticComplexity,fanOut)&order=(desc(cyclomaticComplexity),asc(fanOut))&startRow=1&nbRows=50", RequestComplexity.Long);
        }

        [TestMethod]
        public void TransactionQueriesAcceptAllRows()
        {
            _proxy.Json = u => "[]";
            Api.GetTransactions("AED/snap/1", "60013", 7);
            AssertUrl("AED/snap/1/transactions/60013?nbRows=7", RequestComplexity.Long);
            Api.GetTransactions("AED/snap/1", "60013", -1);
            AssertUrl("AED/snap/1/transactions/60013?nbRows=$all", RequestComplexity.Long);
        }

        [TestMethod]
        public void CommonCategoriesAndTags()
        {
            _proxy.Json = u => "[{\"key\":\"k\",\"label\":\"l\",\"tags\":[]}]";
            Assert.AreEqual("k", Api.GetCommonCategories().Single().key);
            AssertUrl("AAD/common-categories", RequestComplexity.Standard);

            _proxy.Json = u => "[{\"technologies\":[\"JEE\"],\"commonTags\":[],\"application\":{\"href\":\"h\",\"name\":\"n\"}}]";
            Assert.AreEqual("JEE", Api.GetCommonTaggedApplications().Single().Technologies.Single());
            AssertUrl("AAD/tags", RequestComplexity.Standard);
        }

        #endregion

        #region csv based queries

        [TestMethod]
        public void IfpugFunctionsFromFixture()
        {
            string csv = File.ReadAllText(@"Data/IfpugFunctions.csv");
            _proxy.Csv = u => csv;
            var all = Api.GetIfpugFunctions("AED/snap/1", -1).ToList();
            Assert.IsTrue(all.Count > 2);
            Assert.AreEqual("Data Function", all[0].ElementType);
            AssertUrl("AED/snap/1/ifpug-functions", RequestComplexity.Long);

            Assert.AreEqual(2, Api.GetIfpugFunctions("AED/snap/1", 2).Count());
            Assert.AreEqual(2, Api.GetIfpugFunctionsEvolutions("AED/snap/1", 2).Count());
            AssertUrl("AED/snap/1/ifpug-functions-evolution", RequestComplexity.Long);
        }

        [TestMethod]
        public void OmgFunctionsFromFixtures()
        {
            string evo = File.ReadAllText(@"Data/OmgFunctionsEvolutions.csv");
            string tech = File.ReadAllText(@"Data/OmgFunctionsTechnical.csv");
            _proxy.Csv = u => u.EndsWith("sheet=technical") ? tech : evo;

            Assert.IsTrue(Api.GetOmgFunctionsEvolutions("AED/snap/1", -1).Any());
            AssertUrl("AED/snap/1/omg-functions-functional-evolution", RequestComplexity.Long);
            Assert.IsTrue(Api.GetOmgFunctionsTechnical("AED/snap/1", -1).Any());
            AssertUrl("AED/snap/1/omg-functions-functional-evolution?sheet=technical", RequestComplexity.Long);
        }

        [TestMethod]
        public void MetricTopArtefactFromFixture()
        {
            string csv = File.ReadAllText(@"Data/topArtefacts3576.csv");
            _proxy.Csv = u => csv;
            var items = Api.GetMetricTopArtefact("AED/snap/1", "3576", 3).ToList();
            Assert.AreEqual(3, items.Count);
            Assert.AreEqual("Avoid declaring public Fields", items[0].QualityRuleName);
            AssertUrl("AED/snap/1/violations?rule-pattern=3576", RequestComplexity.Long);
        }

        #endregion

        #region violations

        [TestMethod]
        public void ViolationsListByBusinessCriteria()
        {
            _proxy.Json = u => "[]";
            Api.GetViolationsListIDbyBC("AED/snap/1", "7424", "60017", 20, "JEE");
            AssertUrl("AED/snap/1/violations?rule-pattern=7424&business-criterion=60017&startRow=1&nbRows=20&technologies=JEE", RequestComplexity.Long);
            Api.GetViolationsListIDbyBC("AED/snap/1", "7424", "60017", -1, "JEE");
            AssertUrl("AED/snap/1/violations?rule-pattern=7424&business-criterion=60017&startRow=1&nbRows=$all&technologies=JEE", RequestComplexity.Long);
        }

        [TestMethod]
        public void ViolationsInActionPlan()
        {
            _proxy.Json = u => "[]";
            Api.GetViolationsInActionPlan("AED/snap/1", 15);
            AssertUrl("AED/snap/1/action-plan/issues?nbRows=15", RequestComplexity.Long);
            Api.GetViolationsInActionPlan("AED/snap/1", -1);
            AssertUrl("AED/snap/1/action-plan/issues?nbRows=$all", RequestComplexity.Long);
        }

        [TestMethod]
        public void RemovedViolationsCriticityVariants()
        {
            _proxy.Json = u => "[]";
            Api.GetRemovedViolations("AED/snap/1", "60017", 5, "c");
            AssertUrl("AED/snap/1/removed-violations?rule-pattern=(cc:60017)&nbRows=5", RequestComplexity.Long);
            Api.GetRemovedViolations("AED/snap/1", "60017", 5, "nc");
            AssertUrl("AED/snap/1/removed-violations?rule-pattern=(nc:60017)&nbRows=5", RequestComplexity.Long);
            Api.GetRemovedViolations("AED/snap/1", "60017", -1, "all");
            AssertUrl("AED/snap/1/removed-violations?rule-pattern=(cc:60017,nc:60017)&nbRows=$all", RequestComplexity.Long);
            Api.GetRemovedViolations("AED/snap/1", "60017", 2, null);
            AssertUrl("AED/snap/1/removed-violations?rule-pattern=(cc:60017,nc:60017)&nbRows=2", RequestComplexity.Long);
            Api.GetRemovedViolations("AED/snap/1", "60017", 2, string.Empty);
            AssertUrl("AED/snap/1/removed-violations?rule-pattern=(cc:60017,nc:60017)&nbRows=2", RequestComplexity.Long);
            Api.GetRemovedViolations("AED/snap/1", "60017", 2, "weird");
            AssertUrl("AED/snap/1/removed-violations?rule-pattern=(cc:60017,nc:60017)&nbRows=2", RequestComplexity.Long);
        }

        [TestMethod]
        public void RemovedViolationsFromFixture()
        {
            string json = File.ReadAllText(@"Data/RemovedViolations.json");
            _proxy.Json = u => json;
            var list = Api.GetRemovedViolations("AED/snap/1", "60017", -1, "c").ToList();
            Assert.IsTrue(list.Count > 0);
        }

        [TestMethod]
        public void RulesViolationsAppendsColonToCriticity()
        {
            _proxy.Json = u => "[]";
            Api.GetRulesViolations("AED/snap/1", "cc", "60017");
            AssertUrl("AED/snap/1/results?quality-indicators=cc:60017&select=violationRatio&modules=($all)", RequestComplexity.Long);
            Api.GetRulesViolations("AED/snap/1", "", "60017");
            AssertUrl("AED/snap/1/results?quality-indicators=60017&select=violationRatio&modules=($all)", RequestComplexity.Long);
            Api.GetRulesViolations("AED/snap/1", "  ", "60017");
            AssertUrl("AED/snap/1/results?quality-indicators=  60017&select=violationRatio&modules=($all)", RequestComplexity.Long);
        }

        #endregion

        #region rules

        [TestMethod]
        public void RuleQueries()
        {
            _proxy.Json = u => "{\"name\":\"Rule\",\"description\":\"d\"}";
            Assert.AreEqual("Rule", Api.GetSpecificRule("AED", "7424").Name);
            AssertUrl("AED/rule-patterns/7424", RequestComplexity.Standard);

            _proxy.Json = u => "[{\"href\":\"h\",\"key\":1,\"name\":\"n\",\"critical\":true}]";
            Assert.IsTrue(Api.GetRulesDetails("AED", 60017, 12L).Single().Critical);
            AssertUrl("AED/quality-indicators/60017/snapshots/12/base-quality-indicators", RequestComplexity.Standard);

            _proxy.Json = u => "{\"gradeContributors\":[{\"href\":\"h\",\"key\":3,\"name\":\"c\",\"weight\":4,\"critical\":false}]}";
            Assert.AreEqual(4, Api.GetCriteriaContributors("AED", "61001", 12L).Single().Weight);
            AssertUrl("AED/quality-indicators/61001/snapshots/12", RequestComplexity.Standard);
        }

        #endregion

        #region action plan

        [TestMethod]
        public void ActionPlanFirstUrlSucceeds()
        {
            _proxy.Json = u => "[]";
            Assert.AreEqual(0, Api.GetActionPlanBySnapshot("AED/snap/1").Count());
            Assert.AreEqual(1, _proxy.Urls.Count);
            AssertUrl("AED/snap/1/action-plan/summary", RequestComplexity.Long);
        }

        [TestMethod]
        public void ActionPlanFallsBackToSecondUrlFormat()
        {
            _proxy.Json = u => u.EndsWith("/action-plan/summary") ? "garbage" : "[]";
            Assert.AreEqual(0, Api.GetActionPlanBySnapshot("AED/snap/1").Count());
            Assert.AreEqual(2, _proxy.Urls.Count);
            AssertUrl("AED/snap/1/actionPlan/summary", RequestComplexity.Long);
        }

        [TestMethod]
        public void ActionPlanFallbackErrorIsPropagated()
        {
            _proxy.Json = u => "garbage";
            Assert.ThrowsException<SerializationException>(() => Api.GetActionPlanBySnapshot("AED/snap/1"));
        }

        #endregion

        #region results

        [TestMethod]
        public void DeltaComponentsWithAndWithoutTechnology()
        {
            _proxy.Json = u => "[]";
            Api.GetDeltaComponents("AED/applications/3", "5", "4", "added", null);
            AssertUrl("AED/applications/3/components/65005?snapshot-ids=(5,4)&status=added", RequestComplexity.Long);
            Api.GetDeltaComponents("AED/applications/3", "5", "4", "added", "JEE");
            AssertUrl("AED/applications/3/components/65005?snapshot-ids=(5,4)&status=added&technologies=(JEE)", RequestComplexity.Long);
        }

        [TestMethod]
        public void ComplexityIndicators()
        {
            _proxy.Json = u => "[]";
            Api.GetComplexityIndicators("AED/snap/1", "65501");
            AssertUrl("AED/snap/1/results?quality-indicators=(65501)&select=(categories)&modules=$all&technologies=$all", RequestComplexity.Long);
        }

        [TestMethod]
        public void QualityIndicatorsOptionalFilters()
        {
            _proxy.Json = u => "[]";
            const string head = "AED/snap/1/results?quality-indicators=(60017)&select=(evolutionSummary,violationRatio,omgTechnicalDebt)";
            Api.GetResultsQualityIndicators("AED/snap/1", "60017", null, null, null);
            AssertUrl(head, RequestComplexity.Long);
            Api.GetResultsQualityIndicators("AED/snap/1", "60017", "3,4", "", "");
            AssertUrl(head + "&snapshots=(3,4)", RequestComplexity.Long);
            Api.GetResultsQualityIndicators("AED/snap/1", "60017", "", "m1", "");
            AssertUrl(head + "&modules=(m1)", RequestComplexity.Long);
            Api.GetResultsQualityIndicators("AED/snap/1", "60017", "", "", "JEE");
            AssertUrl(head + "&technologies=(JEE)", RequestComplexity.Long);
            Api.GetResultsQualityIndicators("AED/snap/1", "60017", "3", "m1", "JEE");
            AssertUrl(head + "&snapshots=(3)&modules=(m1)&technologies=(JEE)", RequestComplexity.Long);
        }

        [TestMethod]
        public void QualityStandardsRulesOptionalFilters()
        {
            _proxy.Json = u => "[]";
            const string head = "AED/snap/1/results?quality-indicators=(c:CWE)";
            Api.GetResultsQualityStandardsRules("AED/snap/1", "CWE", null, null, false);
            AssertUrl(head, RequestComplexity.Long);
            Api.GetResultsQualityStandardsRules("AED/snap/1", "CWE", "m", null, false);
            AssertUrl(head + "&modules=(m)", RequestComplexity.Long);
            Api.GetResultsQualityStandardsRules("AED/snap/1", "CWE", null, "JEE", false);
            AssertUrl(head + "&technologies=(JEE)", RequestComplexity.Long);
            Api.GetResultsQualityStandardsRules("AED/snap/1", "CWE", "m", "JEE", true);
            AssertUrl(head + "&modules=(m)&technologies=(JEE)&select=(violationRatio,evolutionSummary,omgTechnicalDebt)", RequestComplexity.Long);

            Api.GetResultsQualityStandardsRules("AED/snap/1", "CWE", null, null, true);
            AssertUrl(head + "&select=(violationRatio,evolutionSummary,omgTechnicalDebt)", RequestComplexity.Long);
        }

        [TestMethod]
        public void QualityStandardsTagsAndDocumentation()
        {
            _proxy.Json = u => "[]";
            Api.GetResultsQualityStandardsTags("AED/snap/1", "CWE-78");
            AssertUrl("AED/snap/1/results?quality-standards=(c:CWE-78)&select=(evolutionSummary)", RequestComplexity.Long);
            Api.GetQualityStandardsTagsDoc("AED/snap/1");
            AssertUrl("AED/snap/1/quality-standards", RequestComplexity.Long);
            Api.GetQualityStandardsTagsApplicabilityByCategory("AED", "OWASP");
            AssertUrl("AED/quality-standards-categories/OWASP", RequestComplexity.Long);
        }

        [TestMethod]
        public void SizingMeasuresAndBackgroundFactsOptionalFilters()
        {
            _proxy.Json = u => "[]";
            Api.GetResultsSizingMeasures("AED/snap/1", "10151", null, null, null);
            AssertUrl("AED/snap/1/results?sizing-measures=(10151)", RequestComplexity.Long);
            Api.GetResultsSizingMeasures("AED/snap/1", "10151", "3", "JEE", "m");
            AssertUrl("AED/snap/1/results?sizing-measures=(10151)&snapshots=(3)&technologies=(JEE)&modules=(m)", RequestComplexity.Long);
            Api.GetResultsSizingMeasures("AED/snap/1", "10151", "", "", "m");
            AssertUrl("AED/snap/1/results?sizing-measures=(10151)&modules=(m)", RequestComplexity.Long);

            Api.GetResultsBackgroundFacts("AED/snap/1", "20", null, null, null);
            AssertUrl("AED/snap/1/results?background-facts=(20)", RequestComplexity.Long);
            Api.GetResultsBackgroundFacts("AED/snap/1", "20", "3", "JEE", "m");
            AssertUrl("AED/snap/1/results?background-facts=(20)&snapshots=(3)&technologies=(JEE)&modules=(m)", RequestComplexity.Long);
            Api.GetResultsBackgroundFacts("AED/snap/1", "20", "3", "", "");
            AssertUrl("AED/snap/1/results?background-facts=(20)&snapshots=(3)", RequestComplexity.Long);
        }

        [TestMethod]
        public void OmgTechnicalDebtDetails()
        {
            _proxy.Json = u => "[]";
            Api.GetOmgTechnicalDebtDetails("AED/applications/3", "60017", null);
            AssertUrl("AED/applications/3/results/?quality-indicators=(c:60017)&select=(omgTechnicalDebt)", RequestComplexity.Long);
            Api.GetOmgTechnicalDebtDetails("AED/applications/3", "60017", "12");
            AssertUrl("AED/applications/3/results/?quality-indicators=(c:60017)&select=(omgTechnicalDebt)&snapshot-ids=(12)", RequestComplexity.Long);
        }

        #endregion

        #region configuration

        [TestMethod]
        public void ConfigurationQueries()
        {
            _proxy.Json = u => "[]";
            Api.GetConfQualityRulesBySnapshot("AED", 12L);
            AssertUrl("AED/configuration/snapshots/12/quality-rules", RequestComplexity.Standard);
            Api.GetConfBusinessCriteriaBySnapshot("AED", 12L);
            AssertUrl("AED/configuration/snapshots/12/business-criteria", RequestComplexity.Standard);

            _proxy.Json = u => "{\"name\":\"q\",\"thresholds\":[1.5,2.5]}";
            var rule = Api.GetConfQualityRules("AED/configuration/snapshots/12/quality-rules/7424");
            Assert.AreEqual(2, rule.Thresholds.Length);
            AssertUrl("AED/configuration/snapshots/12/quality-rules/7424", RequestComplexity.Standard);

            _proxy.Json = u => "{\"name\":\"b\"}";
            Assert.IsNotNull(Api.GetConfBusinessCriteria("AED/configuration/snapshots/12/business-criteria/60017"));
            AssertUrl("AED/configuration/snapshots/12/business-criteria/60017", RequestComplexity.Standard);
        }

        #endregion

        #region unused private helper

        [TestMethod]
        public void RawJsonHelperReturnsBodyOrEmptyString()
        {
            // CallWSJsonOnly is private and not referenced by the public API (dead code today): exercised by reflection.
            var method = typeof(CastRepository).GetMethod("CallWSJsonOnly", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(method);

            _proxy.Json = u => "{\"raw\":1}";
            Assert.AreEqual("{\"raw\":1}", method.Invoke(_repo, new object[] { "/some/path", RequestComplexity.Soft }));
            Assert.AreEqual(Base + "/some/path", _proxy.LastUrl);
            Assert.AreEqual(RequestComplexity.Soft, _proxy.Complexities.Last());

            _repo.ForceConnection(Base + "/");
            method.Invoke(_repo, new object[] { "other", RequestComplexity.Standard });
            Assert.AreEqual(Base + "/other", _proxy.LastUrl);

            _proxy.Json = u => { throw new HttpRequestException("down"); };
            Assert.AreEqual(string.Empty, method.Invoke(_repo, new object[] { "x", RequestComplexity.Standard }));
        }

        #endregion
    }
}
