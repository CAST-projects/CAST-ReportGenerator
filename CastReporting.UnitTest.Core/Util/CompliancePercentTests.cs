using CastReporting.BLL.Computing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CastReporting.UnitTest.Util
{
    [TestClass]
    public class CompliancePercentTests
    {
        [TestMethod]
        public void TestGetCompliancePercent()
        {
            Assert.IsNull(BusinessCriteriaUtility.GetCompliancePercent(null));
            Assert.AreEqual(0.0, BusinessCriteriaUtility.GetCompliancePercent(0.0));
            Assert.AreEqual(100.0, BusinessCriteriaUtility.GetCompliancePercent(1.0));
            Assert.AreEqual(92.6, BusinessCriteriaUtility.GetCompliancePercent(0.9256));
            Assert.AreEqual(74.3, BusinessCriteriaUtility.GetCompliancePercent(0.7425), "half rounds away from zero");
        }
    }
}
