using CastReporting.Reporting.Helper;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;

namespace CastReporting.UnitTest.Util
{
    [TestClass]
    public class OptionsHelperTests
    {
        private static Dictionary<string, string> Options(params string[] keyValues)
        {
            var d = new Dictionary<string, string>();
            for (var i = 0; i < keyValues.Length; i += 2) d[keyValues[i]] = keyValues[i + 1];
            return d;
        }

        [TestMethod]
        public void TestGetOption()
        {
            var o = Options("A", "x", "B", "a\tb\r\nc");
            Assert.AreEqual("x", o.GetOption("A"));
            Assert.AreEqual("abc", o.GetOption("B"), "tabs and line breaks are removed");
            Assert.IsNull(o.GetOption("Z"));
            Assert.AreEqual("def", o.GetOption("Z", "def"));
            Assert.AreEqual("def", ((Dictionary<string, string>)null).GetOption("A", "def"));
        }

        [TestMethod]
        public void TestGetIntOption()
        {
            var o = Options("A", "12", "B", "abc", "C", " ");
            Assert.AreEqual(12, o.GetIntOption("A"));
            Assert.AreEqual(5, o.GetIntOption("B", 5));
            Assert.AreEqual(5, o.GetIntOption("C", 5));
            Assert.AreEqual(7, o.GetIntOption("Z", 7));
            Assert.AreEqual(0, o.GetIntOption("Z"));
        }

        [TestMethod]
        public void TestGetDoubleOption()
        {
            Reporting.TestUtility.SetCulture("en-US");
            var o = Options("A", "1.5", "B", " ", "C", "-2");
            Assert.AreEqual(1.5, o.GetDoubleOption("A"));
            Assert.AreEqual(-2.0, o.GetDoubleOption("C"));
            Assert.IsNull(o.GetDoubleOption("B"));
            Assert.IsNull(o.GetDoubleOption("Z"));
            Assert.AreEqual(3.0, o.GetDoubleOption("Z", 3.0));
        }

        [TestMethod]
        public void TestGetDoubleOptionFallsBackToEnglishFormat()
        {
            Reporting.TestUtility.SetCulture("fr-FR");
            try
            {
                var o = Options("A", "1.5", "B", "1,5");
                Assert.AreEqual(1.5, o.GetDoubleOption("A"), "invariant format accepted whatever the culture");
                Assert.AreEqual(1.5, o.GetDoubleOption("B"));
            }
            finally
            {
                Reporting.TestUtility.SetCulture("en-US");
            }
        }

        [TestMethod]
        public void TestGetBoolOption()
        {
            var o = Options("a", "true", "b", "FALSE", "c", "yes", "d", "No", "e", "y", "f", "n", "g", "1", "h", "0", "i", "2", "j", "maybe", "k", " ");
            Assert.IsTrue(o.GetBoolOption("a"));
            Assert.IsFalse(o.GetBoolOption("b", true));
            Assert.IsTrue(o.GetBoolOption("c"));
            Assert.IsFalse(o.GetBoolOption("d", true));
            Assert.IsTrue(o.GetBoolOption("e"));
            Assert.IsFalse(o.GetBoolOption("f", true));
            Assert.IsTrue(o.GetBoolOption("g"));
            Assert.IsFalse(o.GetBoolOption("h", true));
            Assert.IsTrue(o.GetBoolOption("i"), "any non zero integer is true");
            Assert.IsTrue(o.GetBoolOption("j", true), "unknown text gives the default value");
            Assert.IsFalse(o.GetBoolOption("j", false));
            Assert.IsTrue(o.GetBoolOption("k", true));
            Assert.IsFalse(o.GetBoolOption("z"));
            Assert.IsTrue(o.GetBoolOption("z", true));
        }
    }
}
