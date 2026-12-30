using CastReporting.BLL;
using CastReporting.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;

namespace CastReporting.UnitTest.BllCore
{
    /// <summary>ExtendBLL reads the extend url from the settings: point it to a loopback server (settings restored afterwards).</summary>
    [TestClass]
    public class BllExtendTests
    {
        private const string Route = "/api/package/com.castsoftware.aip.reportgenerator/latest";
        private BllSettingsGuard _guard;
        private BllLoopbackServer _server;

        [TestInitialize]
        public void Init()
        {
            _guard = new BllSettingsGuard();
            _server = new BllLoopbackServer();
            var s = new Setting();
            s.ReportingParameter.ExtendUrl = _server.BaseUrl + "/";
            SettingsBLL.SaveSetting(s);
        }

        [TestCleanup]
        public void Clean()
        {
            _server.Dispose();
            _guard.Dispose();
        }

        [TestMethod]
        public void CheckExtendValid_True_WhenPackageInfoServed()
        {
            _server.Routes[Route] = "{\"id\":\"x\",\"version\":\"9.9.9-funcrel\"}";
            Assert.IsTrue(ExtendBLL.CheckExtendValid());
        }

        [TestMethod]
        public void CheckExtendValid_False_WhenServerAnswersError()
        {
            Assert.IsFalse(ExtendBLL.CheckExtendValid());
        }

        [TestMethod]
        public void LatestRGversion_ReturnsServedVersion()
        {
            _server.Routes[Route] = "{\"version\":\"9.9.9-funcrel\"}";
            Assert.AreEqual("9.9.9-funcrel", ExtendBLL.LatestRGversion());
        }

        [TestMethod]
        public void IsRGVersionLatest_ComparesWithAssemblyVersion()
        {
            _server.Routes[Route] = "{\"version\":\"999.0.0-funcrel\"}";
            Assert.IsFalse(ExtendBLL.IsRGVersionLatest());
            _server.Routes[Route] = "{\"version\":\"0.0.1-funcrel\"}";
            Assert.IsTrue(ExtendBLL.IsRGVersionLatest());
        }

        [TestMethod]
        public void IsRGVersionLatest_VersionWithoutSuffix()
        {
            _server.Routes[Route] = "{\"version\":\"999.0.0\"}";
            Assert.IsFalse(ExtendBLL.IsRGVersionLatest());
            _server.Routes[Route] = "{\"version\":\"0.0.1\"}";
            Assert.IsTrue(ExtendBLL.IsRGVersionLatest());
        }

        [TestMethod]
        public void Constructor_Works()
        {
            using (var bll = new ExtendBLL()) Assert.IsNotNull(bll);
        }
    }
}
