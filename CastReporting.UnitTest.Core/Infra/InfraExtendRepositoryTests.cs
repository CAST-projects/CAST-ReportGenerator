using CastReporting.Mediation.Interfaces.Core;
using CastReporting.Repositories.Core.Repository;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;

namespace CastReporting.UnitTest.Infra
{
    [TestClass]
    public class InfraExtendRepositoryTests
    {
        private sealed class InfraExtendProxy : IExtendProxy
        {
            public Func<string, string> Info = q => "{\"id\":\"pkg\",\"version\":\"2.0.1\"}";
            public Action<string, string> Download = (q, f) => { };
            public readonly System.Collections.Generic.List<string> InfoQueries = new System.Collections.Generic.List<string>();
            public readonly System.Collections.Generic.List<string> DownloadQueries = new System.Collections.Generic.List<string>();
            public bool Disposed;

            public string DownloadPackageInformation(string query)
            {
                InfoQueries.Add(query);
                return Info(query);
            }

            public void DownloadExtension(string query, string filename)
            {
                DownloadQueries.Add(query);
                Download(query, filename);
            }

            public void Dispose() { Disposed = true; }
        }

        private sealed class InfraExtendRepo : ExtendRepository
        {
            public InfraExtendRepo(string url, InfraExtendProxy proxy) : base(url, "key")
            {
                Proxy.Dispose();
                Proxy = proxy;
            }
        }

        private string _root;

        [TestInitialize]
        public void Init()
        {
            _root = Path.Combine(Path.GetTempPath(), "InfraExtend_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            string shared = Path.Combine(Path.GetTempPath(), "RG-templates_" + DateTime.Today.ToString("yyyyMMdd"));
            if (Directory.Exists(shared)) Directory.Delete(shared, true);
        }

        private static void WriteZip(string path)
        {
            using (var fs = new FileStream(path, FileMode.Create))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                var e = zip.CreateEntry("Application/template.docx");
                using (var w = new StreamWriter(e.Open())) w.Write("tpl");
            }
        }

        [TestMethod]
        public void ConstructorCreatesDefaultProxy()
        {
            using (var repo = new ExtendRepository("https://extend.example/", "k"))
            {
                Assert.IsNotNull(repo.GetProxy());
                Assert.IsInstanceOfType(repo.GetProxy(), typeof(CastReporting.Mediation.Core.ExtendProxy));
            }
        }

        [TestMethod]
        public void IsExtendValidAcceptsPackageJson()
        {
            var proxy = new InfraExtendProxy();
            using (var repo = new InfraExtendRepo("https://extend.example/", proxy))
            {
                Assert.IsTrue(repo.IsExtendValid("ignored"));
                Assert.AreEqual("https://extend.example/api/package/com.castsoftware.aip.reportgenerator/latest", proxy.InfoQueries[0]);
            }
        }

        [TestMethod]
        public void IsExtendValidRejectsGarbageAndFailures()
        {
            var proxy = new InfraExtendProxy { Info = q => "this is <not> json" };
            using (var repo = new InfraExtendRepo("https://extend.example", proxy))
            {
                Assert.IsFalse(repo.IsExtendValid("x"));
                proxy.Info = q => { throw new HttpRequestException("down"); };
                Assert.IsFalse(repo.IsExtendValid("x"));
            }
        }

        [TestMethod]
        public void SearchForLatestVersionReadsVersion()
        {
            var proxy = new InfraExtendProxy();
            using (var repo = new InfraExtendRepo("https://extend.example/", proxy))
            {
                Assert.AreEqual("2.0.1", repo.SearchForLatestVersion("my.pkg"));
                Assert.AreEqual("https://extend.example/api/package/my.pkg/latest", proxy.InfoQueries[0]);
            }
        }

        [TestMethod]
        public void SearchForLatestVersionHandlesWebExceptionAndOtherErrors()
        {
            var proxy = new InfraExtendProxy { Info = q => { throw new WebException("offline"); } };
            using (var repo = new InfraExtendRepo("https://extend.example", proxy))
            {
                Assert.IsNull(repo.SearchForLatestVersion("p"));
                // only WebException is handled: other failures reach the caller
                proxy.Info = q => { throw new HttpRequestException("503"); };
                Assert.ThrowsException<HttpRequestException>(() => repo.SearchForLatestVersion("p"));
            }
        }

        [TestMethod]
        public void GetPackageTemplateDownloadsAndUnzipsRequestedVersion()
        {
            var proxy = new InfraExtendProxy { Download = (q, f) => WriteZip(f) };
            string target = Path.Combine(_root, "templates");
            using (var repo = new InfraExtendRepo("https://extend.example/", proxy))
            {
                repo.GetPackageTemplate("my.pkg", target, "1.5.0");

                Assert.AreEqual("https://extend.example/api/package/download/my.pkg/1.5.0", proxy.DownloadQueries[0]);
                Assert.AreEqual(0, proxy.InfoQueries.Count, "version given: no lookup");
                Assert.AreEqual("tpl", File.ReadAllText(Path.Combine(target, "Application", "template.docx")));
            }
        }

        [TestMethod]
        public void GetPackageTemplateLooksUpLatestVersionWhenNoneGiven()
        {
            string downloadedFile = null;
            var proxy = new InfraExtendProxy { Download = (q, f) => { downloadedFile = f; WriteZip(f); } };
            string target = Path.Combine(_root, "templates2");
            using (var repo = new InfraExtendRepo("https://extend.example", proxy))
            {
                repo.GetPackageTemplate("my.pkg", target, null);

                Assert.AreEqual(1, proxy.InfoQueries.Count);
                Assert.AreEqual("https://extend.example/api/package/download/my.pkg/2.0.1", proxy.DownloadQueries[0]);
                StringAssert.EndsWith(downloadedFile, "my.pkg.2.0.1.nupkg");
                Assert.IsTrue(File.Exists(Path.Combine(target, "Application", "template.docx")));
                Assert.IsFalse(File.Exists(downloadedFile), "work folder is removed");
            }
        }

        [TestMethod]
        public void GetPackageTemplateSurvivesDownloadFailure()
        {
            var proxy = new InfraExtendProxy { Download = (q, f) => { throw new WebException("cannot download"); } };
            string target = Path.Combine(_root, "never");
            using (var repo = new InfraExtendRepo("https://extend.example", proxy))
            {
                repo.GetPackageTemplate("my.pkg", target, "1.0.0");
                Assert.IsFalse(Directory.Exists(target), "nothing to unzip");
            }
        }

        [TestMethod]
        public void DisposeDisposesProxy()
        {
            var proxy = new InfraExtendProxy();
            var repo = new InfraExtendRepo("https://extend.example", proxy);
            repo.Dispose();
            Assert.IsTrue(proxy.Disposed);
        }

        [TestMethod]
        public void WorkFolderNameCollisionsAreCleanedUp()
        {
            // The work folder name only has 1000 possible values: after 1001 calls a name is necessarily reused,
            // which exercises the 'delete the stale folder first' branch.
            var method = typeof(ExtendRepository).GetMethod("GetWorkTempPath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.IsNotNull(method);
            var created = new System.Collections.Generic.HashSet<string>();
            bool collided = false;
            try
            {
                for (int i = 0; i < 1100 && !collided; i++)
                {
                    string path = (string)method.Invoke(null, null);
                    Assert.IsTrue(Directory.Exists(path));
                    collided = !created.Add(path);
                }
                Assert.IsTrue(collided);
            }
            finally
            {
                foreach (string p in created)
                    if (Directory.Exists(p)) Directory.Delete(p, true);
            }
        }
    }
}
