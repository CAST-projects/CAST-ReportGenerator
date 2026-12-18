using Cast.Util;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;

namespace CastReporting.UnitTest.Infra
{
    [TestClass]
    public class InfraUtilTests
    {
        private string _root;

        [TestInitialize]
        public void Init()
        {
            _root = Path.Combine(Path.GetTempPath(), "InfraUtilTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (_root != null && Directory.Exists(_root))
            {
                foreach (var f in Directory.GetFiles(_root, "*", SearchOption.AllDirectories))
                    File.SetAttributes(f, FileAttributes.Normal);
                Directory.Delete(_root, true);
            }
        }

        private string NewFile(string relative, string content = "content")
        {
            string full = Path.Combine(_root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllText(full, content);
            return full;
        }

        #region CreateTempCopy

        [TestMethod]
        public void CreateTempCopyCreatesFolderAndCopiesFile()
        {
            string template = NewFile("src\\Report.docx", "abc");
            string tempFolder = Path.Combine(_root, "tmp1");

            string copy = PathUtil.CreateTempCopy(tempFolder, template);

            Assert.IsTrue(Directory.Exists(tempFolder));
            Assert.IsTrue(File.Exists(copy));
            Assert.AreEqual("abc", File.ReadAllText(copy));
            string name = Path.GetFileName(copy);
            Assert.IsTrue(name.StartsWith("~Report_"), name);
            Assert.IsTrue(name.EndsWith(".docx"), name);
            Assert.AreEqual(tempFolder, Path.GetDirectoryName(copy));
        }

        [TestMethod]
        public void CreateTempCopyWithExistingFolderAndEmptyFolderArgument()
        {
            string template = NewFile("src\\Report.pptx");
            string tempFolder = Path.Combine(_root, "existing");
            Directory.CreateDirectory(tempFolder);
            string copy = PathUtil.CreateTempCopy(tempFolder, template);
            Assert.IsTrue(File.Exists(copy));

            // empty folder: no folder is created, the copy is made relative to the working directory
            string relCopy = PathUtil.CreateTempCopy(string.Empty, template);
            try
            {
                Assert.IsFalse(Path.IsPathRooted(relCopy));
                Assert.IsTrue(File.Exists(relCopy));
            }
            finally
            {
                File.Delete(relCopy);
            }
        }

        [TestMethod]
        public void CreateTempCopyFlexiUsesShortYearFormat()
        {
            string template = NewFile("src\\Flex.xlsx", "x");
            string copy = PathUtil.CreateTempCopyFlexi(Path.Combine(_root, "flex"), template);
            Assert.IsTrue(File.Exists(copy));
            string name = Path.GetFileNameWithoutExtension(copy);
            // ~Flex_yyMMdd_HHmmss
            string stamp = name.Substring("~Flex_".Length);
            Assert.AreEqual(13, stamp.Length, stamp);
            Assert.IsTrue(DateTime.TryParseExact(stamp, "yyMMdd_HHmmss", null, System.Globalization.DateTimeStyles.None, out _));

            string copy2 = PathUtil.CreateTempCopyFlexi(string.Empty, template);
            try { Assert.IsTrue(File.Exists(copy2)); }
            finally { File.Delete(copy2); }
        }

        [TestMethod]
        public void CreateTempCopyMissingTemplateThrows()
        {
            Assert.ThrowsException<FileNotFoundException>(
                () => PathUtil.CreateTempCopy(Path.Combine(_root, "t"), Path.Combine(_root, "missing.docx")));
            Assert.ThrowsException<FileNotFoundException>(
                () => PathUtil.CreateTempCopyFlexi(Path.Combine(_root, "t"), Path.Combine(_root, "missing.docx")));
        }

        #endregion

        #region templates root lookup

        [TestMethod]
        public void CreateTempCopyWithRootKeepsExistingTemplatePath()
        {
            string template = NewFile("templates\\a.docx", "direct");
            var root = new DirectoryInfo(Path.Combine(_root, "templates"));

            string copy = PathUtil.CreateTempCopy(Path.Combine(_root, "out"), template, root);
            Assert.AreEqual("direct", File.ReadAllText(copy));
            string flexi = PathUtil.CreateTempCopyFlexi(Path.Combine(_root, "out2"), template, root);
            Assert.AreEqual("direct", File.ReadAllText(flexi));
        }

        [TestMethod]
        public void CreateTempCopyWithRootSearchesSubFolders()
        {
            NewFile("templates\\top.docx", "top");
            NewFile("templates\\sub\\deeper\\nested.docx", "nested");
            NewFile("templates\\sub\\other.docx", "other");
            var root = new DirectoryInfo(Path.Combine(_root, "templates"));

            // a stale path pointing to a folder that no longer exists: the file is found by name in the tree
            string stale = Path.Combine(_root, "elsewhere", "nested.docx");
            string copy = PathUtil.CreateTempCopy(Path.Combine(_root, "o1"), stale, root);
            Assert.AreEqual("nested", File.ReadAllText(copy));

            string staleTop = Path.Combine(_root, "elsewhere", "top.docx");
            string flexi = PathUtil.CreateTempCopyFlexi(Path.Combine(_root, "o2"), staleTop, root);
            Assert.AreEqual("top", File.ReadAllText(flexi));
        }

        [TestMethod]
        public void CreateTempCopyWithRootAndUnknownFileFails()
        {
            NewFile("templates\\a.docx");
            var root = new DirectoryInfo(Path.Combine(_root, "templates"));
            string unknown = Path.Combine(_root, "elsewhere", "unknown.docx");
            Assert.ThrowsException<DirectoryNotFoundException>(() => PathUtil.CreateTempCopy(Path.Combine(_root, "o"), unknown, root));
            Assert.ThrowsException<DirectoryNotFoundException>(() => PathUtil.CreateTempCopyFlexi(Path.Combine(_root, "o"), unknown, root));
        }

        #endregion

        #region UnzipAndCopy

        private string BuildZip()
        {
            string zip = Path.Combine(_root, "pack.zip");
            using (var fs = new FileStream(zip, FileMode.Create))
            using (var archive = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                foreach (var entry in new[] { "root.txt", "Application/a.docx", "Application/deep/b.docx" })
                {
                    var e = archive.CreateEntry(entry);
                    using (var w = new StreamWriter(e.Open())) w.Write("data:" + entry);
                }
            }
            return zip;
        }

        [TestMethod]
        public void UnzipAndCopyExtractsEverythingIncludingSubFolders()
        {
            string zip = BuildZip();
            string target = Path.Combine(_root, "target");
            string workDir = Path.Combine(Path.GetTempPath(), "RG-templates_" + DateTime.Today.ToString("yyyyMMdd"));
            try
            {
                PathUtil.UnzipAndCopy(zip, target);

                Assert.AreEqual("data:root.txt", File.ReadAllText(Path.Combine(target, "root.txt")));
                Assert.AreEqual("data:Application/a.docx", File.ReadAllText(Path.Combine(target, "Application", "a.docx")));
                Assert.AreEqual("data:Application/deep/b.docx", File.ReadAllText(Path.Combine(target, "Application", "deep", "b.docx")));

                // second call: overwrite of the existing target files and re-creation of the shared work folder
                PathUtil.UnzipAndCopy(zip, target);
                Assert.IsTrue(File.Exists(Path.Combine(target, "root.txt")));
            }
            finally
            {
                if (Directory.Exists(workDir)) Directory.Delete(workDir, true);
            }
        }

        [TestMethod]
        public void UnzipAndCopyLogsAndIgnoresMissingArchive()
        {
            string workDir = Path.Combine(Path.GetTempPath(), "RG-templates_" + DateTime.Today.ToString("yyyyMMdd"));
            try
            {
                PathUtil.UnzipAndCopy(Path.Combine(_root, "does-not-exist.zip"), Path.Combine(_root, "target"));
                Assert.IsFalse(Directory.Exists(Path.Combine(_root, "target")));
            }
            finally
            {
                if (Directory.Exists(workDir)) Directory.Delete(workDir, true);
            }
        }

        [TestMethod]
        public void DirectoryCopyRejectsMissingSourceAndHonoursSubDirFlag()
        {
            MethodInfo copy = typeof(PathUtil).GetMethod("DirectoryCopy", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(copy);

            var ex = Assert.ThrowsException<TargetInvocationException>(
                () => copy.Invoke(null, new object[] { Path.Combine(_root, "nope"), Path.Combine(_root, "dst"), true, true }));
            Assert.IsInstanceOfType(ex.InnerException, typeof(DirectoryNotFoundException));

            NewFile("src\\one.txt", "1");
            NewFile("src\\child\\two.txt", "2");
            string flatDst = Path.Combine(_root, "flat");
            copy.Invoke(null, new object[] { Path.Combine(_root, "src"), flatDst, false, true });
            Assert.IsTrue(File.Exists(Path.Combine(flatDst, "one.txt")));
            Assert.IsFalse(Directory.Exists(Path.Combine(flatDst, "child")));

            // no overwrite allowed => copying onto existing file throws IOException
            var ex2 = Assert.ThrowsException<TargetInvocationException>(
                () => copy.Invoke(null, new object[] { Path.Combine(_root, "src"), flatDst, false, false }));
            Assert.IsInstanceOfType(ex2.InnerException, typeof(IOException));
        }

        #endregion

        #region exception / private constructors

        [TestMethod]
        public void CastReportingExceptionConstructorsAndEquality()
        {
            var inner = new InvalidOperationException("inner");
            var a = new CastReportingException("msg");
            var b = new CastReportingException("msg");
            var c = new CastReportingException("msg", inner);
            var d = new CastReportingException("other");

            Assert.AreEqual("msg", a.Message);
            Assert.IsNull(a.InnerException);
            Assert.AreSame(inner, c.InnerException);

            Assert.IsTrue(a.Equals(b));
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
            Assert.IsFalse(a.Equals(c), "different inner exception");
            Assert.IsFalse(a.Equals(d), "different message");
            Assert.IsFalse(a.Equals(null));
            Assert.IsFalse(a.Equals("msg"));
            Assert.AreNotEqual(a.GetHashCode(), d.GetHashCode());
        }

        [TestMethod]
        public void CastReportingExceptionCanBeThrownAndCaught()
        {
            try
            {
                throw new CastReportingException("boom", new Exception("why"));
            }
            catch (CastReportingException e)
            {
                Assert.AreEqual("boom", e.Message);
                Assert.AreEqual("why", e.InnerException.Message);
            }
        }

        [TestMethod]
        public void UtilityClassesWithPrivateConstructorsStayNonInstantiable()
        {
            foreach (Type t in new[] { typeof(Cast.Util.Date.DateUtil), typeof(Cast.Util.Version.VersionUtil) })
            {
                Assert.AreEqual(0, t.GetConstructors().Length, t.Name + " must not expose a public constructor");
                ConstructorInfo ctor = t.GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                Assert.IsNotNull(ctor, t.Name);
                Assert.IsNotNull(ctor.Invoke(null));
            }
        }

        [TestMethod]
        public void DateUtilQuarterAndYear()
        {
            for (int month = 1; month <= 12; month++)
            {
                Assert.AreEqual((month - 1) / 3 + 1, Cast.Util.Date.DateUtil.GetQuarter(new DateTime(2021, month, 15)));
            }
            Assert.AreEqual(2021, Cast.Util.Date.DateUtil.GetYear(new DateTime(2021, 5, 5)));
        }

        [TestMethod]
        public void VersionUtilFromAssembly()
        {
            Assert.IsNull(Cast.Util.Version.VersionUtil.GetRGVersion(null));
            string v = Cast.Util.Version.VersionUtil.GetRGVersion(typeof(PathUtil).Assembly);
            Assert.IsNotNull(v);
            Assert.AreEqual(typeof(PathUtil).Assembly.GetName().Version.ToString(), v);
        }

        #endregion
    }
}
