using CastReporting.BLL;
using CastReporting.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.UnitTest.BllCore
{
    [TestClass]
    public class BllCastDomainTests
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

        private void ScriptDomains()
        {
            var adg1 = BllData.Domain("ADG1", "ADG", "8.3.1");
            var adg2 = BllData.Domain("ADG2", "ADG", "8.2.0");
            var aad = BllData.Domain("AAD", "AAD", "2.0.0");
            _repo.Returns("GetDomains", new[] { adg1, adg2, aad });
            _repo.On("GetApplicationsByDomain", a =>
            {
                switch ((string)a[0])
                {
                    case "ADG1": return new[] { BllData.App("ADG1/applications/1", "zeta", ""), BllData.App("ADG1/applications/2", "alpha", "7.0") };
                    case "ADG2": return null;
                    default: return new[] { BllData.App("AAD/applications/3", "mid") };
                }
            });
        }

        [TestMethod]
        public void GetDomains_Delegates()
        {
            var domains = new[] { BllData.Domain("D", "ADG") };
            _repo.Returns("GetDomains", domains);
            using (var bll = new CastDomainBLL(_cnx)) Assert.AreSame(domains, bll.GetDomains());
        }

        [TestMethod]
        public void GetApplications_SortedByName_InheritsDomainVersion_SkipsNullDomains()
        {
            ScriptDomains();
            using (var bll = new CastDomainBLL(_cnx))
            {
                var apps = bll.GetApplications();
                CollectionAssert.AreEqual(new[] { "alpha", "mid", "zeta" }, apps.Select(a => a.Name).ToArray());
                Assert.AreEqual("8.3.1", apps.First(a => a.Name == "zeta").Version);
                Assert.AreEqual("7.0", apps.First(a => a.Name == "alpha").Version);
                Assert.AreEqual("2.0.0", apps.First(a => a.Name == "mid").Version);
            }
        }

        [TestMethod]
        public void GetAadApplications_OnlyAadDomain()
        {
            ScriptDomains();
            using (var bll = new CastDomainBLL(_cnx))
            {
                var apps = bll.GetAadApplications();
                Assert.AreEqual(1, apps.Count);
                Assert.AreEqual("2.0.0", apps[0].Version);
            }
        }

        [TestMethod]
        public void GetAadApplications_NullApplications_ReturnsEmpty()
        {
            _repo.Returns("GetDomains", new[] { BllData.Domain("AAD", "AAD") });
            using (var bll = new CastDomainBLL(_cnx)) Assert.AreEqual(0, bll.GetAadApplications().Count);
        }

        [TestMethod]
        public void GetAadApplications_NoAadDomain_Throws()
        {
            _repo.Returns("GetDomains", new[] { BllData.Domain("ADG", "ADG") });
            using (var bll = new CastDomainBLL(_cnx))
                Assert.ThrowsException<InvalidOperationException>(() => bll.GetAadApplications());
        }

        [TestMethod]
        public void GetAdgApplications_OnlyAdgDomains()
        {
            ScriptDomains();
            using (var bll = new CastDomainBLL(_cnx))
            {
                var apps = bll.GetAdgApplications();
                CollectionAssert.AreEqual(new[] { "alpha", "zeta" }, apps.Select(a => a.Name).ToArray());
                Assert.AreEqual("8.3.1", apps[1].Version);
            }
        }

        [TestMethod]
        public void GetAllSnapshots_OrdersByDateAndCopiesAdgVersion()
        {
            Func<string, double, Snapshot> mk = (href, t) => new Snapshot { Href = href, Annotation = new Annotation { Date = new CastDate { Time = t } } };
            var a1 = BllData.App("D/applications/1", "a1");
            a1.AdgVersion = "8.3.9";
            a1.Snapshots = new[] { mk("late", 2000000000000d), mk("early", 1000000000000d) };
            var a2 = BllData.App("D/applications/2", "a2");
            a2.Snapshots = new Snapshot[0];
            var all = CastDomainBLL.GetAllSnapshots(new[] { a1, a2 });
            CollectionAssert.AreEqual(new[] { "early", "late" }, all.Select(s => s.Href).ToArray());
            Assert.IsTrue(all.All(s => s.AdgVersion == "8.3.9"));
        }

        private void ScriptTags()
        {
            ScriptDomains();
            _repo.Returns("GetCommonCategories", new[]
            {
                new CommonCategories { Name = "Cat1", Tags = new[] { new Tag { Key = "k1", Label = "L1" }, new Tag { Key = "k2", Label = "L2" } } },
                new CommonCategories { Name = "Cat2", Tags = new[] { new Tag { Key = "k3", Label = "L3" } } }
            });
            _repo.Returns("GetCommonTaggedApplications", new[]
            {
                new CommonTaggedApplications { Tags = new[] { new Tag { Key = "k1" } }, TaggedApplication = new TaggedApplication { Href = "AAD/applications/3" } },
                new CommonTaggedApplications { Tags = new[] { new Tag { Key = "k9" } }, TaggedApplication = new TaggedApplication { Href = "AAD/applications/3" } }
            });
        }

        [TestMethod]
        public void GetTags_FiltersByCategory()
        {
            ScriptTags();
            using (var bll = new CastDomainBLL(_cnx))
            {
                Assert.AreEqual(2, bll.GetTags("Cat1").Count);
                Assert.AreEqual(0, bll.GetTags("nope").Count);
            }
        }

        [TestMethod]
        public void GetTags_NoCategories_ReturnsEmpty()
        {
            _repo.Returns("GetCommonCategories", new CommonCategories[0]);
            using (var bll = new CastDomainBLL(_cnx)) Assert.AreEqual(0, bll.GetTags("x").Count);
        }

        [TestMethod]
        public void GetCommonTaggedApplications_NoFilter_ReturnsAllAad()
        {
            ScriptTags();
            using (var bll = new CastDomainBLL(_cnx))
                Assert.AreEqual(1, bll.GetCommonTaggedApplications(null, null).Count);
        }

        [TestMethod]
        public void GetCommonTaggedApplications_MatchingTag()
        {
            ScriptTags();
            using (var bll = new CastDomainBLL(_cnx))
            {
                var res = bll.GetCommonTaggedApplications("L1", "Cat1");
                Assert.AreEqual(1, res.Count);
                Assert.AreEqual("mid", res[0].Name);
                Assert.AreEqual(0, bll.GetCommonTaggedApplications("L2", "Cat1").Count);
                Assert.AreEqual(0, bll.GetCommonTaggedApplications("L1", "Cat2").Count);
            }
        }

        [TestMethod]
        public void GetCommonTaggedApplications_NoTagsOrNoTaggedApps_ReturnsEmpty()
        {
            ScriptTags();
            using (var bll = new CastDomainBLL(_cnx))
                Assert.AreEqual(0, bll.GetCommonTaggedApplications("L1", "unknown-category").Count);
            _repo.Returns("GetCommonTaggedApplications", new CommonTaggedApplications[0]);
            using (var bll = new CastDomainBLL(_cnx))
                Assert.AreEqual(0, bll.GetCommonTaggedApplications("L1", "Cat1").Count);
        }

        [TestMethod]
        public void GetCategories_ReplacesEmptyNameByBlank()
        {
            _repo.Returns("GetCommonCategories", new[] { new CommonCategories { Name = "A" }, new CommonCategories { Name = "" }, new CommonCategories { Name = null } });
            using (var bll = new CastDomainBLL(_cnx))
                CollectionAssert.AreEqual(new[] { "A", " ", " " }, bll.GetCategories().ToArray());
        }

        [TestMethod]
        public void GetCategories_ExpectedExceptions_ReturnEmptyList()
        {
            using (var bll = new CastDomainBLL(_cnx))
            {
                _repo.Throws("GetCommonCategories", new FormatException("bad"));
                Assert.AreEqual(0, bll.GetCategories().Count);
                _repo.Throws("GetCommonCategories", new ArgumentNullException("x"));
                Assert.AreEqual(0, bll.GetCategories().Count);
            }
        }

        [TestMethod]
        public void GetCategories_UnexpectedException_Propagates()
        {
            _repo.Throws("GetCommonCategories", new InvalidOperationException("boom"));
            using (var bll = new CastDomainBLL(_cnx))
                Assert.ThrowsException<InvalidOperationException>(() => bll.GetCategories());
        }
    }
}
