using CastReporting.BLL;
using CastReporting.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;

namespace CastReporting.UnitTest.BllCore
{
    [TestClass]
    public class BllApplicationTests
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
        public void Clean() { BllHarness.Reset(); }

        [TestMethod]
        public void SetSnapshots_FillsSnapshotsAndInheritsAdgVersion()
        {
            var app = BllData.App("DOM/applications/1", "app", "8.3.10");
            var s1 = new Snapshot { Href = "DOM/applications/1/snapshots/1" };
            var s2 = BllData.Snap("DOM/applications/1/snapshots/2", "9.0.0");
            var systems = new List<CastReporting.Domain.System>();
            _repo.Returns("GetSnapshotsByApplication", new[] { s1, s2 }).Returns("GetSystemsByApplication", systems);
            using (var bll = new ApplicationBLL(_cnx, app)) bll.SetSnapshots();
            Assert.AreEqual("8.3.10", s1.AdgVersion);
            Assert.AreEqual("9.0.0", s2.AdgVersion);
            Assert.AreSame(systems, app.Systems);
        }

        [TestMethod]
        public void SetSnapshots_NoApplicationVersion_KeepsNull()
        {
            var app = BllData.App("DOM/applications/1", "app");
            var s1 = new Snapshot { Href = "DOM/applications/1/snapshots/1" };
            _repo.Returns("GetSnapshotsByApplication", new[] { s1 });
            using (var bll = new ApplicationBLL(_cnx, app)) bll.SetSnapshots();
            Assert.IsNull(s1.AdgVersion);
        }

        [TestMethod]
        public void SetQualityIndicators_DispatchesPerSnapshot()
        {
            var s1 = BllData.Snap("S/1");
            var s2 = BllData.Snap("S/2");
            var app = BllData.App("DOM/applications/1", "app", "8.3.10");
            app.Snapshots = new[] { s1, s2 };
            var ar = new[] { BllData.AppRes("business-criteria", 1) };
            _repo.Returns("GetResultsQualityIndicators", new[] { BllData.Res(s1, ar) });
            using (var bll = new ApplicationBLL(_cnx, app)) bll.SetQualityIndicators();
            CollectionAssert.AreEqual(ar, s1.BusinessCriteriaResults.ToArray());
            Assert.IsNull(s2.BusinessCriteriaResults);
            Assert.AreEqual(1, app.BusinessCriteriaResults.Count());
        }

        [TestMethod]
        public void SetQualityIndicators_NullResults_LeavesSnapshotsAlone()
        {
            var s1 = BllData.Snap("S/1");
            var app = BllData.App("DOM/applications/1", "app");
            app.Snapshots = new[] { s1 };
            using (var bll = new ApplicationBLL(_cnx, app)) bll.SetQualityIndicators();
            Assert.IsNull(app.BusinessCriteriaResults);
            Assert.IsNull(s1.BusinessCriteriaResults);
        }

        [TestMethod]
        public void SetSizingMeasure_NewVersion_UsesFullMeasureList()
        {
            var s1 = BllData.Snap("S/1");
            var app = BllData.App("DOM/applications/1", "app", "8.3.10");
            app.Snapshots = new[] { s1 };
            var ar = new[] { BllData.AppRes("technical-size-measures", 1) };
            _repo.Returns("GetResultsSizingMeasures", new[] { BllData.Res(s1, ar) });
            using (var bll = new ApplicationBLL(_cnx, app)) bll.SetSizingMeasure();
            Assert.IsTrue(((string)_repo.Calls.First().Value[1]).EndsWith(",violation-statistics"));
            Assert.AreEqual(1, s1.SizingMeasuresResults.Count());
        }

        [TestMethod]
        public void SetSizingMeasure_OldVersion_UsesLegacyMeasureList()
        {
            var s1 = BllData.Snap("S/1");
            var app = BllData.App("DOM/applications/1", "app", "7.3.0");
            app.Snapshots = new[] { s1 };
            _repo.Returns("GetResultsSizingMeasures", new[] { BllData.Res(s1, BllData.AppRes("x", 1)) });
            using (var bll = new ApplicationBLL(_cnx, app)) bll.SetSizingMeasure();
            Assert.IsFalse(((string)_repo.Calls.First().Value[1]).EndsWith(",violation-statistics"));
            Assert.IsNotNull(s1.SizingMeasuresResults);
        }

        [TestMethod]
        public void SetSizingMeasure_WebException_RetriesWithLegacyList()
        {
            var s1 = BllData.Snap("S/1");
            var app = BllData.App("DOM/applications/1", "app", "8.3.10");
            app.Snapshots = new[] { s1 };
            int n = 0;
            _repo.On("GetResultsSizingMeasures", a =>
            {
                if (n++ == 0) throw new WebException("not supported");
                return new[] { BllData.Res(s1, BllData.AppRes("x", 1)) };
            });
            using (var bll = new ApplicationBLL(_cnx, app)) bll.SetSizingMeasure();
            Assert.AreEqual(2, _repo.CountOf("GetResultsSizingMeasures"));
            Assert.IsNotNull(s1.SizingMeasuresResults);
        }

        [TestMethod]
        public void SetSizingMeasure_NullResult_NoMapping()
        {
            var s1 = BllData.Snap("S/1");
            var app = BllData.App("DOM/applications/1", "app", "7.0.0");
            app.Snapshots = new[] { s1 };
            using (var bll = new ApplicationBLL(_cnx, app)) bll.SetSizingMeasure();
            Assert.IsNull(app.SizingMeasuresResults);
            Assert.IsNull(s1.SizingMeasuresResults);
        }

        [TestMethod]
        public void SetStandardTags_Compliant_FetchesTags()
        {
            var tags = new List<StandardTag> { new StandardTag() };
            _repo.Returns("GetQualityStandardsTagsDoc", tags);
            var app = BllData.App("DOM/applications/1", "app", "8.3.10");
            using (var bll = new ApplicationBLL(_cnx, app)) bll.SetStandardTags();
            Assert.AreSame(tags, app.StandardTags);
        }

        [TestMethod]
        public void SetStandardTags_OldVersion_Skips()
        {
            var app = BllData.App("DOM/applications/1", "app", "8.3.0");
            using (var bll = new ApplicationBLL(_cnx, app)) bll.SetStandardTags();
            Assert.IsNull(app.StandardTags);
            Assert.AreEqual(0, _repo.CountOf("GetQualityStandardsTagsDoc"));
        }

        [TestMethod]
        public void SetStandardTags_WebException_IsSwallowed()
        {
            _repo.Throws("GetQualityStandardsTagsDoc", new WebException("down"));
            var app = BllData.App("DOM/applications/1", "app", "8.3.10");
            using (var bll = new ApplicationBLL(_cnx, app)) bll.SetStandardTags();
            Assert.IsNull(app.StandardTags);
        }

        [TestMethod]
        public void BuildApplicationResult_RunsAllStepsAndSetsDomainType()
        {
            var s1 = BllData.Snap("DOM/applications/1/snapshots/1");
            var app = BllData.App("DOM/applications/1", "app", "8.3.10");
            app.Snapshots = new[] { s1 };
            _repo.Returns("GetResultsQualityIndicators", new[] { BllData.Res(s1, BllData.AppRes("business-criteria", 1)) })
                 .Returns("GetResultsSizingMeasures", new[] { BllData.Res(s1, BllData.AppRes("technical-size-measures", 2)) })
                 .Returns("GetQualityStandardsTagsDoc", new List<StandardTag>())
                 .Returns("GetDomains", new[] { BllData.Domain("OTHER", "ADG"), BllData.Domain("DOM", "AAD") });
            ApplicationBLL.BuildApplicationResult(_cnx, app);
            Assert.AreEqual("AAD", app.DomainType);
            Assert.IsNotNull(s1.BusinessCriteriaResults);
            Assert.IsNotNull(s1.SizingMeasuresResults);
            Assert.IsNotNull(app.StandardTags);
        }

        [TestMethod]
        public void BuildApplicationResult_UnknownDomain_DomainTypeNull()
        {
            var app = BllData.App("DOM/applications/1", "app", "8.3.10");
            app.Snapshots = new Snapshot[0];
            _repo.Returns("GetDomains", new[] { BllData.Domain("OTHER", "ADG") });
            ApplicationBLL.BuildApplicationResult(_cnx, app);
            Assert.IsNull(app.DomainType);
        }
    }
}
