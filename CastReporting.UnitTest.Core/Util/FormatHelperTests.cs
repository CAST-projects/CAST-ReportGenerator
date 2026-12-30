using CastReporting.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CastReporting.UnitTest.Util
{
    [TestClass]
    public class FormatHelperTests
    {
        [TestInitialize]
        public void Init()
        {
            Reporting.TestUtility.SetCulture("en-US");
        }

        [TestMethod]
        public void TestNAIfEmptyObject()
        {
            Assert.AreEqual(Constants.No_Value, ((object)null).NAIfEmpty());
            Assert.AreEqual(Constants.No_Value, "".NAIfEmpty());
            Assert.AreEqual(Constants.No_Value, "  ".NAIfEmpty());
            Assert.AreEqual("abc", "abc".NAIfEmpty());
            Assert.AreEqual("12", ((object)12).NAIfEmpty());
        }

        [TestMethod]
        public void TestNAIfEmptyNullableInt()
        {
            Assert.AreEqual(Constants.No_Value, ((int?)null).NAIfEmpty("N0"));
            Assert.AreEqual("1,234", ((int?)1234).NAIfEmpty("N0"));
            Assert.AreEqual("0", ((int?)0).NAIfEmpty("N0"));
        }

        [TestMethod]
        public void TestFormatPercentWithSign()
        {
            Assert.AreEqual("", ((double?)null).FormatPercent(true));
            Assert.AreEqual("+3.65%", ((double?)0.0365).FormatPercent(true));
            Assert.AreEqual("+10.4%", ((double?)0.104).FormatPercent(true));
            Assert.AreEqual("+243%", ((double?)2.43).FormatPercent(true));
            Assert.AreEqual("-3.65%", ((double?)-0.0365).FormatPercent(true));
            Assert.AreEqual("0%", ((double?)0.0).FormatPercent(true));
            Assert.AreEqual("+50%", ((double?)0.5).FormatPercent(true));
        }

        [TestMethod]
        public void TestFormatPercentWithoutSign()
        {
            Assert.AreEqual("3.65%", ((double?)0.0365).FormatPercent(false));
            Assert.AreEqual("92.6%", ((double?)0.926).FormatPercent(false));
            Assert.AreEqual("100%", ((double?)1.0).FormatPercent(false));
            Assert.AreEqual("-3.65%", ((double?)-0.0365).FormatPercent(false));
        }

        [TestMethod]
        public void TestFormatPercentDefaultHasSign()
        {
            Assert.AreEqual("+3.65%", ((double?)0.0365).FormatPercent());
            Assert.AreEqual("", ((double?)null).FormatPercent());
        }

        [TestMethod]
        public void TestFormatEvolutionLong()
        {
            Assert.AreEqual("+1,234", 1234L.FormatEvolution());
            Assert.AreEqual("-1,234", (-1234L).FormatEvolution());
            Assert.AreEqual("0", 0L.FormatEvolution());
        }

        [TestMethod]
        public void TestFormatEvolutionDouble()
        {
            Assert.AreEqual("+3.65", 3.654.FormatEvolution());
            Assert.AreEqual("+10.4", 10.44.FormatEvolution());
            Assert.AreEqual("+243", 243.4.FormatEvolution());
            Assert.AreEqual("-3.65", (-3.654).FormatEvolution());
            Assert.AreEqual("0.00", 0.0.FormatEvolution());
        }

        [TestMethod]
        public void TestFormatEvolutionNullableAndDecimal()
        {
            Assert.AreEqual(Constants.No_Value, ((double?)null).FormatEvolution());
            Assert.AreEqual("+3.65", ((double?)3.654).FormatEvolution());
            Assert.AreEqual("+3.65", 3.654m.FormatEvolution());
        }
    }
}
