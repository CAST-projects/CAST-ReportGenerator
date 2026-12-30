using CastReporting.BLL;
using CastReporting.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;

namespace CastReporting.UnitTest.BllCore
{
    /// <summary>
    /// SettingsBLL works on the real settings file. Every test backs the file up and restores it afterwards
    /// (and serializes with a machine wide mutex).
    /// </summary>
    [TestClass]
    public class BllSettingsTests
    {
        private BllSettingsGuard _guard;
        private string _tmp;

        [TestInitialize]
        public void Init()
        {
            BllHarness.Reset();
            _guard = new BllSettingsGuard();
            _tmp = Path.Combine(Path.GetTempPath(), "bll-settings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tmp);
        }

        [TestCleanup]
        public void Clean()
        {
            _guard.Dispose();
            BllHarness.Reset();
            if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
        }

        private Setting SaveWith(Action<ReportingParameter> tweak)
        {
            var s = new Setting();
            tweak(s.ReportingParameter);
            SettingsBLL.SaveSetting(s);
            return s;
        }

        [TestMethod]
        public void PrivateConstructor_IsNotInstantiableFromOutside()
        {
            Assert.IsNotNull(Activator.CreateInstance(typeof(SettingsBLL), true));
            Assert.AreEqual(0, typeof(SettingsBLL).GetConstructors().Length);
        }

        [TestMethod]
        public void SaveAndGetSetting_RoundTrip()
        {
            SaveWith(p => { p.TemplatePath = _tmp; p.NbResultDefault = 11; });
            var read = SettingsBLL.GetSetting();
            Assert.AreEqual(_tmp, read.ReportingParameter.TemplatePath);
            Assert.AreEqual(11, read.ReportingParameter.NbResultDefault);
        }

        [TestMethod]
        public void GetSetting_NoFile_UsesDefaultsAndDefaultTemplatePath()
        {
            var path = Path.Combine(SettingsBLL.GetApplicationPath(), "CastReportingSetting.xml");
            if (File.Exists(path)) File.Delete(path); // restored by the guard
            var s = SettingsBLL.GetSetting();
            Assert.IsFalse(string.IsNullOrEmpty(s.ReportingParameter.TemplatePath));
            Assert.AreEqual(200000, s.ReportingParameter.ApplicationSizeLimitSupSmall);
        }

        [TestMethod]
        public void TemplateRootPaths_ConcatenateFolderNames()
        {
            SaveWith(p => p.TemplatePath = _tmp);
            var rp = new ReportingParameter();
            Assert.AreEqual(_tmp + rp.ApplicationFolderNamePath, SettingsBLL.GetApplicationTemplateRootPath());
            Assert.AreEqual(_tmp + rp.PortfolioFolderNamePath, SettingsBLL.GetPortfolioTemplateRootPath());
        }

        [TestMethod]
        public void GetTemplateFileList_ListsTemplatesAndFolders()
        {
            var rp = new ReportingParameter();
            SaveWith(p => p.TemplatePath = _tmp);
            string app = _tmp + rp.ApplicationFolderNamePath;
            Directory.CreateDirectory(app);
            Directory.CreateDirectory(Path.Combine(app, "sub"));
            File.WriteAllText(Path.Combine(app, "a.docx"), "x");
            File.WriteAllText(Path.Combine(app, "b.XLSX"), "x");
            File.WriteAllText(Path.Combine(app, "c.txt"), "x");
            var names = SettingsBLL.GetTemplateFileList().Select(f => f.Name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(new[] { "a.docx", "b.XLSX", "sub" }, names);
        }

        [TestMethod]
        public void GetTemplateFileList_MissingFolder_Empty()
        {
            SaveWith(p => p.TemplatePath = Path.Combine(_tmp, "nope"));
            Assert.AreEqual(0, SettingsBLL.GetTemplateFileList().Count);
            Assert.AreEqual(0, SettingsBLL.GetTemplateFileListPortfolio().Count);
        }

        [TestMethod]
        public void GetTemplateFileListPortfolio_ListsPortfolioTemplates()
        {
            var rp = new ReportingParameter();
            SaveWith(p => p.TemplatePath = _tmp);
            string pf = _tmp + rp.PortfolioFolderNamePath;
            Directory.CreateDirectory(pf);
            File.WriteAllText(Path.Combine(pf, "p.pptx"), "x");
            var list = SettingsBLL.GetTemplateFileListPortfolio();
            Assert.AreEqual(1, list.Count);
            Assert.AreEqual("p.pptx", list[0].Name);
        }

        [TestMethod]
        public void GetCertificateValidationStrategy_Values()
        {
            SaveWith(p => p.ServerCertificateValidation = null);
            Assert.IsTrue(SettingsBLL.GetCertificateValidationStrategy());
            SaveWith(p => p.ServerCertificateValidation = "disable");
            Assert.IsFalse(SettingsBLL.GetCertificateValidationStrategy());
            SaveWith(p => p.ServerCertificateValidation = "enable");
            Assert.IsTrue(SettingsBLL.GetCertificateValidationStrategy());
        }

        [TestMethod]
        public void GetExtendUrl_ReadsSetting()
        {
            SaveWith(p => p.ExtendUrl = "http://extend.test");
            Assert.AreEqual("http://extend.test", SettingsBLL.GetExtendUrl());
        }

        [TestMethod]
        public void GetApplicationPath_IsAnExistingDirectory()
        {
            Assert.IsTrue(Directory.Exists(SettingsBLL.GetApplicationPath()));
        }

        [TestMethod]
        public void IsUserMissingForApiKey_Combinations()
        {
            Assert.IsFalse(SettingsBLL.IsUserMissingForApiKey(null));
            Assert.IsFalse(SettingsBLL.IsUserMissingForApiKey(new WSConnection("http://h", "u", "k", "n") { ApiKey = false }));
            Assert.IsFalse(SettingsBLL.IsUserMissingForApiKey(new WSConnection("http://h", "u", "k", "n") { ApiKey = true }));
            Assert.IsTrue(SettingsBLL.IsUserMissingForApiKey(new WSConnection("http://h", " ", "k", "n") { ApiKey = true }));
            Assert.IsTrue(SettingsBLL.IsUserMissingForApiKey(new WSConnection("http://h", null, "k", "n") { ApiKey = true }));
        }

        [TestMethod]
        public void AddConnection_ApiKeyWithoutUser_IsRejected()
        {
            SaveWith(p => { });
            var cnx = new WSConnection("http://bll-add.local", null, "k", "n") { ApiKey = true };
            StatesEnum state;
            var s = SettingsBLL.AddConnection(cnx, true, out state);
            Assert.AreEqual(StatesEnum.ApiKeyRequiresUser, state);
            Assert.AreEqual(0, s.WSConnections.Count);
        }

        [TestMethod]
        public void AddConnection_ServiceInvalid_IsRejected()
        {
            SaveWith(p => { });
            var cnx = BllHarness.NewConnection("http://bll-add.local");
            BllHarness.Install(cnx).Returns("IsServiceValid", false);
            StatesEnum state;
            var s = SettingsBLL.AddConnection(cnx, true, out state);
            Assert.AreEqual(StatesEnum.ServiceInvalid, state);
            Assert.AreEqual(0, s.WSConnections.Count);
            Assert.AreEqual(0, SettingsBLL.GetSetting().WSConnections.Count);
        }

        [TestMethod]
        public void AddConnection_NewConnection_AddedAndOptionallyActivated()
        {
            SaveWith(p => { });
            var cnx = BllHarness.NewConnection("http://bll-add.local");
            BllHarness.Install(cnx).Returns("IsServiceValid", true);
            StatesEnum state;
            var s = SettingsBLL.AddConnection(cnx, false, out state);
            Assert.AreEqual(StatesEnum.ConnectionAddedSuccessfully, state);
            Assert.AreEqual(1, s.WSConnections.Count);
            Assert.IsNull(s.GetActiveConnection());

            var cnx2 = BllHarness.NewConnection("http://bll-add2.local");
            BllHarness.Install(cnx2).Returns("IsServiceValid", true);
            s = SettingsBLL.AddConnection(cnx2, true, out state);
            Assert.AreEqual(StatesEnum.ConnectionAddedAndActivated, state);
            Assert.AreEqual(2, SettingsBLL.GetSetting().WSConnections.Count);
            Assert.AreEqual(cnx2.Url, SettingsBLL.GetSetting().GetActiveConnection().Url);
        }

        [TestMethod]
        public void AddConnection_ExistingConnection_SameOrChangedCredentials()
        {
            SaveWith(p => { });
            // credentials are not persisted in the settings file: only credential-less entries compare equal after a reload
            var cnx = BllHarness.NewConnection("http://bll-add.local", null, null);
            BllHarness.Install(cnx).Returns("IsServiceValid", true);
            StatesEnum state;
            SettingsBLL.AddConnection(cnx, false, out state);

            // same credentials: no duplicate
            var same = BllHarness.NewConnection("http://bll-add.local", null, null);
            var s = SettingsBLL.AddConnection(same, false, out state);
            Assert.AreEqual(1, s.WSConnections.Count);
            Assert.AreNotSame(same, s.WSConnections[0]); // existing entry kept

            // same url, other login: replaced
            var other = BllHarness.NewConnection("http://bll-add.local", "other", "p");
            BllHarness.Install(other).Returns("IsServiceValid", true);
            s = SettingsBLL.AddConnection(other, true, out state);
            Assert.AreEqual(StatesEnum.ConnectionAddedAndActivated, state);
            Assert.AreEqual(1, s.WSConnections.Count);
            Assert.AreEqual("other", s.WSConnections[0].Login);
        }

        [TestMethod]
        public void RemoveConnection_RemovesAndPersists()
        {
            var cnx = BllHarness.NewConnection("http://bll-rm.local");
            var s = new Setting();
            s.WSConnections.Add(cnx);
            s.WSConnections.Add(BllHarness.NewConnection("http://bll-keep.local"));
            SettingsBLL.SaveSetting(s);
            var after = SettingsBLL.RemoveConnection(cnx);
            Assert.AreEqual(1, after.WSConnections.Count);
            Assert.AreEqual(1, SettingsBLL.GetSetting().WSConnections.Count);
            Assert.IsFalse(SettingsBLL.GetSetting().WSConnections.Contains(cnx));
        }
    }
}
