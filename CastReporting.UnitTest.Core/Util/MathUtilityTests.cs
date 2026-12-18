using CastReporting.BLL.Computing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CastReporting.UnitTest.Util
{
    [TestClass]
    public class MathUtilityTests
    {
        [TestMethod]
        public void TestGetVerticalMinValue()
        {
            Assert.AreEqual(1.0, MathUtility.GetVerticalMinValue(2.0, 1.0), 1e-9);
            Assert.AreEqual(1.7, MathUtility.GetVerticalMinValue(2.0, 0.25), 1e-9);
            Assert.AreEqual(-0.1, MathUtility.GetVerticalMinValue(0.0, 0.05), 1e-9);
        }

        [TestMethod]
        public void TestGetVerticalMaxValue()
        {
            Assert.AreEqual(3.0, MathUtility.GetVerticalMaxValue(2.0, 1.0), 1e-9);
            Assert.AreEqual(2.3, MathUtility.GetVerticalMaxValue(2.0, 0.25), 1e-9);
        }

        [TestMethod]
        public void TestGetEvolution()
        {
            Assert.AreEqual(1.5, MathUtility.GetEvolution(3.5, 2.0));
            Assert.AreEqual(-1.5, MathUtility.GetEvolution(2.0, 3.5));
            Assert.IsNull(MathUtility.GetEvolution(null, 2.0));
            Assert.IsNull(MathUtility.GetEvolution(2.0, null));
            Assert.IsNull(MathUtility.GetEvolution(null, null));
        }

        [TestMethod]
        public void TestGetSum()
        {
            Assert.AreEqual(5.5, MathUtility.GetSum(3.5, 2.0));
            Assert.IsNull(MathUtility.GetSum(null, 2.0));
            Assert.IsNull(MathUtility.GetSum(2.0, null));
        }

        [TestMethod]
        public void TestGetPercent()
        {
            Assert.AreEqual(0.25, MathUtility.GetPercent(1.0, 4.0));
            Assert.AreEqual(-0.5, MathUtility.GetPercent(-2.0, 4.0));
            Assert.AreEqual(-0.5, MathUtility.GetPercent(2.0, -4.0));
            Assert.IsNull(MathUtility.GetPercent(1.0, 0.0), "no division by zero");
            Assert.IsNull(MathUtility.GetPercent(null, 4.0));
            Assert.IsNull(MathUtility.GetPercent(1.0, null));
        }

        [TestMethod]
        public void TestGetVariationPercent()
        {
            Assert.AreEqual(0.5, MathUtility.GetVariationPercent(3.0, 2.0));
            Assert.AreEqual(-0.5, MathUtility.GetVariationPercent(1.0, 2.0));
            Assert.IsNull(MathUtility.GetVariationPercent(3.0, 0.0), "no variation without a previous value");
            Assert.IsNull(MathUtility.GetVariationPercent(3.0, null));
            Assert.IsNull(MathUtility.GetVariationPercent(null, 2.0));
        }

        [TestMethod]
        public void TestGetRound()
        {
            Assert.AreEqual(1.23, MathUtility.GetRound(1.2345));
            Assert.AreEqual(1.0, MathUtility.GetRound(1.0));
            Assert.IsNull(MathUtility.GetRound(null));
        }
    }
}
