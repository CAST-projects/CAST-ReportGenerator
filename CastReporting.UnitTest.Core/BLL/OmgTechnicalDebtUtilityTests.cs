using CastReporting.BLL.Computing;
using CastReporting.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;

namespace CastReporting.UnitTest.BLL
{
    [TestClass]
    public class OmgTechnicalDebtUtilityTests
    {
        // 480 minutes = 1 day (8 hours of 60 minutes)
        private static OmgTechnicalDebt Debt(long total, long added, long removed)
        {
            return new OmgTechnicalDebt { Total = total, Added = added, Removed = removed };
        }

        private static ResultDetail Detail(long total, long added, long removed)
        {
            return new ResultDetail { OmgTechnicalDebt = Debt(total, added, removed) };
        }

        private static ApplicationResult Result(int key, ResultDetail app, ModuleResult mod = null, TechnologyResult techno = null)
        {
            return new ApplicationResult
            {
                Reference = new ResultReference { Key = key },
                DetailResult = app,
                ModulesResult = mod == null ? new ModuleResult[0] : new[] { mod },
                TechnologyResult = techno == null ? new TechnologyResult[0] : new[] { techno }
            };
        }

        private static ModuleResult Mod(int id, ResultDetail d, TechnologyResult techno = null)
        {
            return new ModuleResult
            {
                Module = new Module { Href = "AAD/modules/" + id },
                DetailResult = d,
                TechnologyResults = techno == null ? new TechnologyResult[0] : new[] { techno }
            };
        }

        private static TechnologyResult Techno(string name, ResultDetail d)
        {
            return new TechnologyResult { Technology = name, DetailResult = d };
        }

        [TestMethod]
        public void TestGetOmgIndex()
        {
            Assert.AreEqual(1062100, OmgTechnicalDebtUtility.GetOmgIndex("CISQ"));
            Assert.AreEqual(1062100, OmgTechnicalDebtUtility.GetOmgIndex("CISQ-Index"));
            Assert.AreEqual(60017, OmgTechnicalDebtUtility.GetOmgIndex("AIP"));
            Assert.AreEqual(60017, OmgTechnicalDebtUtility.GetOmgIndex("TQI"));
            Assert.AreEqual(1061000, OmgTechnicalDebtUtility.GetOmgIndex("ISO"));
            Assert.AreEqual(1061000, OmgTechnicalDebtUtility.GetOmgIndex("ISO-5055"));
            Assert.AreEqual(1061000, OmgTechnicalDebtUtility.GetOmgIndex("ISO-5055-Index"));
            Assert.AreEqual(4672, OmgTechnicalDebtUtility.GetOmgIndex("4672"));
            Assert.AreEqual(0, OmgTechnicalDebtUtility.GetOmgIndex("unknown"));
            Assert.AreEqual(0, OmgTechnicalDebtUtility.GetOmgIndex(null));
        }

        [TestMethod]
        public void TestApplicationLevelForBusinessTechnicalAndQualityRules()
        {
            var s = new Snapshot
            {
                BusinessCriteriaResults = new[] { Result(60017, Detail(480, 240, 960)) },
                TechnicalCriteriaResults = new[] { Result(61001, Detail(960, 0, 480)) },
                QualityRulesResults = new[] { Result(7000, Detail(1440, 480, 0)) }
            };

            var bc = OmgTechnicalDebtUtility.GetOmgTechDebt(s, 60017);
            Assert.AreEqual(60017, bc.Id);
            Assert.AreEqual(1.0, bc.Total);
            Assert.AreEqual(0.5, bc.Added);
            Assert.AreEqual(2.0, bc.Removed);

            Assert.AreEqual(2.0, OmgTechnicalDebtUtility.GetOmgTechDebt(s, 61001).Total);
            Assert.AreEqual(3.0, OmgTechnicalDebtUtility.GetOmgTechDebt(s, 7000).Total);
            Assert.AreEqual(1.0, OmgTechnicalDebtUtility.GetOmgTechDebt(s, 7000).Added);

            Assert.IsNull(OmgTechnicalDebtUtility.GetOmgTechDebt(s, 1));
            Assert.AreEqual(1.0, OmgTechnicalDebtUtility.GetOmgTechDebt(s, "TQI").Total, "index name resolved to 60017");
        }

        [TestMethod]
        public void TestApplicationLevelWithoutDebt()
        {
            var s = new Snapshot { BusinessCriteriaResults = new[] { Result(60017, new ResultDetail()) } };
            Assert.IsNull(OmgTechnicalDebtUtility.GetOmgTechDebt(s, 60017));
            Assert.IsNull(OmgTechnicalDebtUtility.GetOmgTechDebt(new Snapshot(), 60017));
        }

        [TestMethod]
        public void TestNullValuesStayNull()
        {
            var s = new Snapshot
            {
                BusinessCriteriaResults = new[] { Result(60017, new ResultDetail { OmgTechnicalDebt = new OmgTechnicalDebt { Total = 480 } }) }
            };
            var r = OmgTechnicalDebtUtility.GetOmgTechDebt(s, 60017);
            Assert.AreEqual(1.0, r.Total);
            Assert.IsNull(r.Added);
            Assert.IsNull(r.Removed);
        }

        [TestMethod]
        public void TestModuleLevel()
        {
            var s = new Snapshot
            {
                BusinessCriteriaResults = new[] { Result(60017, Detail(9999, 0, 0), Mod(1, Detail(480, 0, 0))) },
                TechnicalCriteriaResults = new[] { Result(61001, null, Mod(1, Detail(960, 0, 0))) },
                QualityRulesResults = new[] { Result(7000, null, Mod(2, Detail(1440, 0, 0))) }
            };
            Assert.AreEqual(1.0, OmgTechnicalDebtUtility.GetOmgTechDebtModule(s, 1, 60017).Total);
            Assert.AreEqual(2.0, OmgTechnicalDebtUtility.GetOmgTechDebtModule(s, 1, 61001).Total);
            Assert.AreEqual(3.0, OmgTechnicalDebtUtility.GetOmgTechDebtModule(s, 2, 7000).Total);
            Assert.IsNull(OmgTechnicalDebtUtility.GetOmgTechDebtModule(s, 2, 60017), "unknown module");
            Assert.IsNull(OmgTechnicalDebtUtility.GetOmgTechDebtModule(s, 1, 1), "unknown metric");
        }

        [TestMethod]
        public void TestTechnologyLevel()
        {
            var s = new Snapshot
            {
                BusinessCriteriaResults = new[] { Result(60017, null, null, Techno("Java", Detail(480, 0, 0))) },
                TechnicalCriteriaResults = new[] { Result(61001, null, null, Techno("Java", Detail(960, 0, 0))) },
                QualityRulesResults = new[] { Result(7000, null, null, Techno("SQL", Detail(1440, 0, 0))) }
            };
            Assert.AreEqual(1.0, OmgTechnicalDebtUtility.GetOmgTechDebtTechno(s, "Java", 60017).Total);
            Assert.AreEqual(2.0, OmgTechnicalDebtUtility.GetOmgTechDebtTechno(s, "Java", 61001).Total);
            Assert.AreEqual(3.0, OmgTechnicalDebtUtility.GetOmgTechDebtTechno(s, "SQL", 7000).Total);
            Assert.IsNull(OmgTechnicalDebtUtility.GetOmgTechDebtTechno(s, "SQL", 60017));
        }

        [TestMethod]
        public void TestModuleTechnologyLevel()
        {
            var s = new Snapshot
            {
                BusinessCriteriaResults = new[] { Result(60017, null, Mod(1, null, Techno("Java", Detail(480, 0, 0)))) },
                TechnicalCriteriaResults = new[] { Result(61001, null, Mod(1, null, Techno("Java", Detail(960, 0, 0)))) },
                QualityRulesResults = new[] { Result(7000, null, Mod(1, null, Techno("Java", Detail(1440, 0, 0)))) }
            };
            Assert.AreEqual(1.0, OmgTechnicalDebtUtility.GetOmgTechDebtModuleTechno(s, 1, "Java", 60017).Total);
            Assert.AreEqual(2.0, OmgTechnicalDebtUtility.GetOmgTechDebtModuleTechno(s, 1, "Java", 61001).Total);
            Assert.AreEqual(3.0, OmgTechnicalDebtUtility.GetOmgTechDebtModuleTechno(s, 1, "Java", 7000).Total);
            Assert.IsNull(OmgTechnicalDebtUtility.GetOmgTechDebtModuleTechno(s, 1, "SQL", 60017));
            Assert.IsNull(OmgTechnicalDebtUtility.GetOmgTechDebtModuleTechno(s, 2, "Java", 60017));
        }

        [TestMethod]
        public void TestAggregatedIsTheSumOfTheApplications()
        {
            var a = new Snapshot
            {
                BusinessCriteriaResults = new[] { Result(60017, Detail(480, 480, 0), null, Techno("Java", Detail(240, 0, 0))) }
            };
            var b = new Snapshot
            {
                BusinessCriteriaResults = new[] { Result(60017, Detail(960, 0, 480), null, Techno("Java", Detail(480, 0, 0))) }
            };
            var none = new Snapshot();
            var list = new Dictionary<Application, Snapshot>
            {
                { new Application { Href = "a" }, a },
                { new Application { Href = "b" }, b },
                { new Application { Href = "c" }, none }
            };

            var total = OmgTechnicalDebtUtility.GetAggregatedOmgTechDebt(list, 60017);
            Assert.AreEqual(60017, total.Id);
            Assert.AreEqual(3.0, total.Total);
            Assert.AreEqual(1.0, total.Added);
            Assert.AreEqual(1.0, total.Removed);

            var techno = OmgTechnicalDebtUtility.GetAggregatedOmgTechDebtTechno(list, "Java", 60017);
            Assert.AreEqual(1.5, techno.Total);

            var empty = OmgTechnicalDebtUtility.GetAggregatedOmgTechDebt(new Dictionary<Application, Snapshot>(), 60017);
            Assert.AreEqual(0.0, empty.Total);
        }
    }
}
