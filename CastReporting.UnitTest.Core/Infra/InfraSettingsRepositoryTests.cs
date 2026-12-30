using CastReporting.Domain;
using CastReporting.Repositories;
using CastReporting.Repositories.Interfaces;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace CastReporting.UnitTest.Infra
{
    [TestClass]
    public class InfraSettingsRepositoryTests
    {
        private const string SettingFileName = "CastReportingSetting.xml";
        private string _root;
        private string _backup;
        private string _settingFile;

        [TestInitialize]
        public void Init()
        {
            _root = Path.Combine(Path.GetTempPath(), "InfraSettings_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            _backup = null;
            _settingFile = null;
        }

        [TestCleanup]
        public void Cleanup()
        {
            RestoreSettingFile();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        /// <summary>
        /// The repository reads/writes the settings file in the application folder (the real ProgramData folder when the
        /// current version is installed, otherwise the test host folder). Never touch an installed product's settings.
        /// </summary>
        private void PrepareSettingFile(SettingsRepository repo)
        {
            if (Directory.Exists(repo.GetWinApplicationPath()))
                Assert.Inconclusive("The product folder exists on this machine; its settings file is not touched by tests.");

            _settingFile = Path.Combine(repo.GetApplicationPath(), SettingFileName);
            if (File.Exists(_settingFile))
            {
                _backup = Path.Combine(_root, "settings.backup");
                File.Copy(_settingFile, _backup, true);
                File.Delete(_settingFile);
            }
        }

        private void RestoreSettingFile()
        {
            if (_settingFile == null) return;
            if (_backup != null && File.Exists(_backup)) File.Copy(_backup, _settingFile, true);
            else if (File.Exists(_settingFile)) File.Delete(_settingFile);
            _settingFile = null;
        }

        [TestMethod]
        public void GetSettingWithoutFileReturnsDefaultsWithTemplatePath()
        {
            var repo = new SettingsRepository();
            PrepareSettingFile(repo);

            Setting setting = repo.GetSeting();

            Assert.IsNotNull(setting);
            Assert.AreEqual(0, setting.WSConnections.Count);
            string expected = Path.Combine(Path.GetDirectoryName(typeof(SettingsRepository).Assembly.Location), "Templates");
            Assert.AreEqual(expected, setting.ReportingParameter.TemplatePath);
        }

        [TestMethod]
        public void SaveThenGetSettingRoundTrips()
        {
            var repo = new SettingsRepository();
            PrepareSettingFile(repo);

            var setting = new Setting();
            setting.ReportingParameter.TemplatePath = Path.Combine(_root, "MyTemplates");
            setting.ReportingParameter.NbResultDefault = 11;
            setting.WSConnections.Add(new WSConnection("http://saved", "login", "pass", "saved") { IsActive = true });

            repo.SaveSetting(setting);
            Assert.IsTrue(File.Exists(_settingFile));

            Setting back = repo.GetSeting();
            Assert.AreEqual(11, back.ReportingParameter.NbResultDefault);
            Assert.AreEqual(Path.Combine(_root, "MyTemplates"), back.ReportingParameter.TemplatePath);
            Assert.AreEqual(1, back.WSConnections.Count);
            Assert.AreEqual("http://saved/rest", back.WSConnections[0].Url);
            Assert.IsTrue(back.WSConnections[0].IsActive);
            Assert.AreEqual("saved", back.WSConnections[0].Name);
        }

        [TestMethod]
        public void SaveSettingWithoutTemplatePathGetsDefaultOnReload()
        {
            var repo = new SettingsRepository();
            PrepareSettingFile(repo);

            repo.SaveSetting(new Setting());
            Setting back = repo.GetSeting();
            StringAssert.EndsWith(back.ReportingParameter.TemplatePath, "Templates");
        }

        [TestMethod]
        public void ApplicationPathsAreConsistent()
        {
            var repo = new SettingsRepository();
            string win = repo.GetWinApplicationPath();
            Version v = typeof(SettingsRepository).Assembly.GetName().Version;
            string suffix = Path.Combine("Cast", "ReportGenerator", v.Major + "." + v.Minor + "." + v.Build);
            StringAssert.EndsWith(win, suffix);
            StringAssert.StartsWith(win, Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));

            string app = repo.GetApplicationPath();
            Assert.IsFalse(string.IsNullOrEmpty(app));
            if (Directory.Exists(win)) Assert.AreEqual(win, app);
            else Assert.AreEqual(Path.GetDirectoryName(Assembly.GetEntryAssembly().Location), app);
        }

        [TestMethod]
        public void TemplateFileListFiltersOnConfiguredExtensions()
        {
            File.WriteAllText(Path.Combine(_root, "a.docx"), "");
            File.WriteAllText(Path.Combine(_root, "B.PPTX"), "");
            File.WriteAllText(Path.Combine(_root, "c.potx"), "");
            File.WriteAllText(Path.Combine(_root, "d.xlsx"), "");
            File.WriteAllText(Path.Combine(_root, "ignored.txt"), "");
            File.WriteAllText(Path.Combine(_root, "noextension"), "");
            Directory.CreateDirectory(Path.Combine(_root, "SubFolder"));

            ISettingRepository repo = new SettingsRepository();
            List<FileSystemInfo> list = repo.GetTemplateFileList(_root);

            var names = list.Select(f => f.Name).OrderBy(n => n).ToList();
            CollectionAssert.AreEqual(new[] { "a.docx", "B.PPTX", "c.potx", "d.xlsx", "SubFolder" }.OrderBy(n => n).ToList(), names);
            Assert.IsInstanceOfType(list.Last(), typeof(DirectoryInfo), "directories come after files");
        }

        [TestMethod]
        public void TemplateFileListHandlesEmptyAndMissingFolders()
        {
            ISettingRepository repo = new SettingsRepository();
            Assert.AreEqual(0, repo.GetTemplateFileList(null).Count);
            Assert.AreEqual(0, repo.GetTemplateFileList(string.Empty).Count);
            Assert.AreEqual(0, repo.GetTemplateFileList(Path.Combine(_root, "missing")).Count);
            Assert.AreEqual(0, repo.GetTemplateFileList(_root).Count);
        }

        [TestMethod]
        public void DisposeDoesNothingHarmful()
        {
            IDisposable repo = new SettingsRepository();
            repo.Dispose();
            repo.Dispose();
        }
    }
}
