using CastReporting.BLL.Computing;
using CastReporting.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace CastReporting.UnitTest.BLL
{
    [TestClass]
    public class CastComplexityUtilityTests
    {
        private const int CatId = 65501;

        private static Category[] Cats(params string[] namesAndValues)
        {
            var list = new System.Collections.Generic.List<Category>();
            for (var i = 0; i < namesAndValues.Length; i += 2)
                list.Add(new Category { key = 100 + i / 2, Name = namesAndValues[i], Value = double.Parse(namesAndValues[i + 1], System.Globalization.CultureInfo.InvariantCulture) });
            return list.ToArray();
        }

        private static readonly string[] LowAvgHighVeryHigh = { "Low Complexity", "10.123", "Average Complexity", "20", "High Complexity", "30", "Very High Complexity", "40" };
        private static readonly string[] SmallModerateLargeVeryLarge = { "Small", "1", "Moderate", "2", "Large", "3", "Very Large", "4" };

        private static Snapshot Build(string[] app, string[] mod = null, string[] techno = null, string[] modTechno = null)
        {
            var result = new ApplicationResult
            {
                Reference = new ResultReference { Key = CatId, Name = "Cost Complexity" },
                DetailResult = new ResultDetail { Categories = Cats(app) },
                ModulesResult = new ModuleResult[0],
                TechnologyResult = new TechnologyResult[0]
            };
            if (mod != null)
            {
                var m = new ModuleResult
                {
                    Module = new Module { Href = "AAD/modules/1", Name = "Mod1" },
                    DetailResult = new ResultDetail { Categories = Cats(mod) },
                    TechnologyResults = modTechno == null ? new TechnologyResult[0]
                        : new[] { new TechnologyResult { Technology = "Java", DetailResult = new ResultDetail { Categories = Cats(modTechno) } } }
                };
                result.ModulesResult = new[] { m };
            }
            if (techno != null)
                result.TechnologyResult = new[] { new TechnologyResult { Technology = "Java", DetailResult = new ResultDetail { Categories = Cats(techno) } } };
            return new Snapshot { CostComplexityResults = new[] { result } };
        }

        [TestMethod]
        public void TestGradeByMetricId()
        {
            var s = Build(LowAvgHighVeryHigh);
            Assert.AreEqual(20.0, CastComplexityUtility.GetCostComplexityGrade(s, CatId, 101));
            Assert.AreEqual(10.12, CastComplexityUtility.GetCostComplexityGrade(s, CatId, 100), "rounded to 2 decimals");
            Assert.IsNull(CastComplexityUtility.GetCostComplexityGrade(s, CatId, 999));
            Assert.IsNull(CastComplexityUtility.GetCostComplexityGrade(s, 1, 100));
            Assert.IsNull(CastComplexityUtility.GetCostComplexityGrade(null, CatId, 100));
        }

        [TestMethod]
        public void TestGradeByPositionWithLowHighNames()
        {
            var s = Build(LowAvgHighVeryHigh);
            Assert.AreEqual(10.12, CastComplexityUtility.GetCostComplexityGrade(s, CatId, "low"));
            Assert.AreEqual(20.0, CastComplexityUtility.GetCostComplexityGrade(s, CatId, "average"));
            Assert.AreEqual(30.0, CastComplexityUtility.GetCostComplexityGrade(s, CatId, "high"), "'very high' is not 'high'");
            Assert.AreEqual(40.0, CastComplexityUtility.GetCostComplexityGrade(s, CatId, "very_high"));
            Assert.IsNull(CastComplexityUtility.GetCostComplexityGrade(s, CatId, "unknown"));
            Assert.IsNull(CastComplexityUtility.GetCostComplexityGrade(null, CatId, "low"));
        }

        [TestMethod]
        public void TestGradeByPositionWithSmallLargeNames()
        {
            var s = Build(SmallModerateLargeVeryLarge);
            Assert.AreEqual(1.0, CastComplexityUtility.GetCostComplexityGrade(s, CatId, "low"));
            Assert.AreEqual(2.0, CastComplexityUtility.GetCostComplexityGrade(s, CatId, "average"));
            Assert.AreEqual(3.0, CastComplexityUtility.GetCostComplexityGrade(s, CatId, "high"));
            Assert.AreEqual(4.0, CastComplexityUtility.GetCostComplexityGrade(s, CatId, "very_high"));
        }

        [TestMethod]
        public void TestModuleGrade()
        {
            var s = Build(LowAvgHighVeryHigh, mod: SmallModerateLargeVeryLarge);
            var module = new Module { Href = "AAD/modules/1", Name = "Mod1" };
            Assert.AreEqual(1.0, CastComplexityUtility.GetModuleCostComplexityGrade(s, CatId, "low", module));
            Assert.AreEqual(2.0, CastComplexityUtility.GetModuleCostComplexityGrade(s, CatId, "average", module));
            Assert.AreEqual(3.0, CastComplexityUtility.GetModuleCostComplexityGrade(s, CatId, "high", module));
            Assert.AreEqual(4.0, CastComplexityUtility.GetModuleCostComplexityGrade(s, CatId, "very_high", module));
            Assert.IsNull(CastComplexityUtility.GetModuleCostComplexityGrade(s, CatId, "low", new Module { Href = "AAD/modules/2", Name = "Other" }));
            Assert.IsNull(CastComplexityUtility.GetModuleCostComplexityGrade(s, CatId, "bad", module));
        }

        [TestMethod]
        public void TestTechnologyGrade()
        {
            var s = Build(LowAvgHighVeryHigh, techno: LowAvgHighVeryHigh);
            Assert.AreEqual(10.12, CastComplexityUtility.GetTechnologyCostComplexityGrade(s, CatId, "low", "Java"));
            Assert.AreEqual(20.0, CastComplexityUtility.GetTechnologyCostComplexityGrade(s, CatId, "average", "Java"));
            Assert.AreEqual(30.0, CastComplexityUtility.GetTechnologyCostComplexityGrade(s, CatId, "high", "Java"));
            Assert.AreEqual(40.0, CastComplexityUtility.GetTechnologyCostComplexityGrade(s, CatId, "very_high", "Java"));
            Assert.IsNull(CastComplexityUtility.GetTechnologyCostComplexityGrade(s, CatId, "low", "SQL"));
        }

        [TestMethod]
        public void TestModuleTechnologyGrade()
        {
            var s = Build(LowAvgHighVeryHigh, mod: LowAvgHighVeryHigh, modTechno: SmallModerateLargeVeryLarge);
            var module = new Module { Href = "AAD/modules/1", Name = "Mod1" };
            Assert.AreEqual(1.0, CastComplexityUtility.GetModuleTechnoCostComplexityGrade(s, CatId, "low", module, "Java"));
            Assert.AreEqual(4.0, CastComplexityUtility.GetModuleTechnoCostComplexityGrade(s, CatId, "very_high", module, "Java"));
            Assert.IsNull(CastComplexityUtility.GetModuleTechnoCostComplexityGrade(s, CatId, "low", module, "SQL"));
            Assert.IsNull(CastComplexityUtility.GetModuleTechnoCostComplexityGrade(s, CatId, "low", new Module { Name = "x" }, "Java"));
        }

        [TestMethod]
        public void TestNamesAndCategoryValues()
        {
            var s = Build(LowAvgHighVeryHigh);
            Assert.AreEqual("Cost Complexity", CastComplexityUtility.GetCostComplexityName(s, CatId));
            Assert.IsNull(CastComplexityUtility.GetCostComplexityName(s, 1));

            Assert.AreEqual(30.0, CastComplexityUtility.GetCategoryValue(s, 102));
            Assert.IsNull(CastComplexityUtility.GetCategoryValue(s, 999));
            Assert.IsNull(CastComplexityUtility.GetCategoryValue(null, 102));
            Assert.AreEqual("High Complexity", CastComplexityUtility.GetCategoryName(s, 102));
            Assert.IsNull(CastComplexityUtility.GetCategoryName(s, 999));
            Assert.IsNull(CastComplexityUtility.GetCategoryName(null, 102));
        }

        [TestMethod]
        public void TestModuleTechnologyCategoryValues()
        {
            var s = Build(LowAvgHighVeryHigh, mod: SmallModerateLargeVeryLarge, techno: LowAvgHighVeryHigh, modTechno: SmallModerateLargeVeryLarge);
            var module = new Module { Href = "AAD/modules/1", Name = "Mod1" };

            Assert.AreEqual(3.0, CastComplexityUtility.GetModuleCategoryValue(s, 102, module));
            Assert.AreEqual(30.0, CastComplexityUtility.GetTechnoCategoryValue(s, 102, "Java"));
            Assert.AreEqual(3.0, CastComplexityUtility.GetModuleTechnoCategoryValue(s, 102, module, "Java"));

            Assert.IsNull(CastComplexityUtility.GetTechnoCategoryValue(s, 102, "SQL"));
            Assert.IsNull(CastComplexityUtility.GetModuleTechnoCategoryValue(s, 102, module, "SQL"));
            Assert.IsNull(CastComplexityUtility.GetModuleCategoryValue(null, 102, module));
            Assert.IsNull(CastComplexityUtility.GetTechnoCategoryValue(null, 102, "Java"));
            Assert.IsNull(CastComplexityUtility.GetModuleTechnoCategoryValue(null, 102, module, "Java"));
        }
    }
}
