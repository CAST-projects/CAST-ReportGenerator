using CastReporting.BLL.Computing;
using CastReporting.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace CastReporting.UnitTest.BLL
{
    [TestClass]
    public class BusinessCriteriaUtilityTests
    {
        private const int Tqi = 60017;
        private const int Robustness = 60013;

        private static ApplicationResult Res(int key, double? grade, double? score = null, double? value = null, string name = null, string shortName = null, params ModuleResult[] modules)
        {
            return new ApplicationResult
            {
                Reference = new ResultReference { Key = key, Name = name ?? "Name " + key, ShortName = shortName },
                DetailResult = new ResultDetail { Grade = grade, Score = score, Value = value },
                ModulesResult = modules,
                TechnologyResult = new TechnologyResult[0]
            };
        }

        private static ModuleResult Mod(int id, double? grade)
        {
            return new ModuleResult { Module = new Module { Href = "AAD/modules/" + id, Name = "Mod" + id }, DetailResult = grade.HasValue ? new ResultDetail { Grade = grade } : null };
        }

        [TestMethod]
        public void TestSnapshotGradeAndRounding()
        {
            var s = new Snapshot { BusinessCriteriaResults = new[] { Res(Tqi, 3.14159) } };
            Assert.AreEqual(3.14, BusinessCriteriaUtility.GetSnapshotBusinessCriteriaGrade(s, Tqi, true));
            Assert.AreEqual(3.14159, BusinessCriteriaUtility.GetSnapshotBusinessCriteriaGrade(s, Tqi, false));
            Assert.IsNull(BusinessCriteriaUtility.GetSnapshotBusinessCriteriaGrade(s, 1, true));
            Assert.IsNull(BusinessCriteriaUtility.GetSnapshotBusinessCriteriaGrade(null, Tqi, true));
            Assert.IsNull(BusinessCriteriaUtility.GetSnapshotBusinessCriteriaGrade(new Snapshot(), Tqi, true));
        }

        [TestMethod]
        public void TestGradesOfTheSnapshot()
        {
            var s = new Snapshot
            {
                BusinessCriteriaResults = new[]
                {
                    Res(60017, 3.111), Res(60013, 2.222), Res(60014, 1.333), Res(60016, 4.0), Res(60011, 2.5),
                    Res(60012, 3.5), Res(66031, 1.0), Res(66032, 1.5), Res(66033, 2.0), Res(60015, 2.75)
                }
            };
            var r = BusinessCriteriaUtility.GetBusinessCriteriaGradesSnapshot(s, true);
            Assert.AreEqual(3.11, r.TQI);
            Assert.AreEqual(2.22, r.Robustness);
            Assert.AreEqual(1.33, r.Performance);
            Assert.AreEqual(4.0, r.Security);
            Assert.AreEqual(2.5, r.Transferability);
            Assert.AreEqual(3.5, r.Changeability);
            Assert.AreEqual(1.0, r.ProgrammingPractices);
            Assert.AreEqual(1.5, r.ArchitecturalDesign);
            Assert.AreEqual(2.0, r.Documentation);
            Assert.AreEqual(2.75, r.SEIMaintainability);
            Assert.AreEqual(3.111, BusinessCriteriaUtility.GetBusinessCriteriaGradesSnapshot(s, false).TQI);

            Assert.IsNull(BusinessCriteriaUtility.GetBusinessCriteriaGradesSnapshot(null, true));
            Assert.IsNull(BusinessCriteriaUtility.GetBusinessCriteriaGradesSnapshot(new Snapshot(), true).TQI);
        }

        [TestMethod]
        public void TestModuleGrade()
        {
            var s = new Snapshot { BusinessCriteriaResults = new[] { Res(Tqi, 3.0, modules: new[] { Mod(1, 2.346), Mod(2, 3.456), Mod(3, null) }) } };
            Assert.AreEqual(2.35, BusinessCriteriaUtility.GetBusinessCriteriaModuleGrade(s, 1, Tqi, true));
            Assert.AreEqual(2.346, BusinessCriteriaUtility.GetBusinessCriteriaModuleGrade(s, 1, Tqi, false));
            Assert.AreEqual(3.456, BusinessCriteriaUtility.GetBusinessCriteriaModuleGrade(s, "AAD/modules/2", Tqi, false));
            Assert.AreEqual(3.46, BusinessCriteriaUtility.GetBusinessCriteriaModuleGrade(s, "AAD/modules/2", Tqi, true));
            Assert.IsNull(BusinessCriteriaUtility.GetBusinessCriteriaModuleGrade(s, 3, Tqi, true), "module without detail");
            Assert.IsNull(BusinessCriteriaUtility.GetBusinessCriteriaModuleGrade(s, 9, Tqi, true));
            Assert.IsNull(BusinessCriteriaUtility.GetBusinessCriteriaModuleGrade(s, 1, 1, true));
            Assert.IsNull(BusinessCriteriaUtility.GetBusinessCriteriaModuleGrade(null, 1, Tqi, true));
            Assert.IsNull(BusinessCriteriaUtility.GetBusinessCriteriaModuleGrade(null, "AAD/modules/1", Tqi, true));
        }

        [TestMethod]
        public void TestGradesOfTheModules()
        {
            var s = new Snapshot
            {
                BusinessCriteriaResults = new[]
                {
                    Res(Tqi, 3.0, modules: new[] { Mod(1, 2.0), Mod(2, 3.0) }),
                    Res(Robustness, 3.0, modules: new[] { Mod(1, 1.0) })
                }
            };
            var r = BusinessCriteriaUtility.GetBusinessCriteriaGradesModules(s, true);
            Assert.AreEqual(2, r.Count);
            var m1 = r.Single(_ => _.Name == "Mod1");
            Assert.AreEqual(2.0, m1.TQI);
            Assert.AreEqual(1.0, m1.Robustness);
            Assert.IsNull(m1.Security);
            var m2 = r.Single(_ => _.Name == "Mod2");
            Assert.AreEqual(3.0, m2.TQI);
            Assert.IsNull(m2.Robustness);

            Assert.IsNull(BusinessCriteriaUtility.GetBusinessCriteriaGradesModules(null, true));
            Assert.IsNull(BusinessCriteriaUtility.GetBusinessCriteriaGradesModules(new Snapshot(), true));
        }

        [TestMethod]
        public void TestMetricValueLooksInEveryResultFamily()
        {
            var s = new Snapshot
            {
                BusinessCriteriaResults = new[] { Res(1, 1.5) },
                QualityDistributionsResults = new[] { Res(2, 2.5) },
                QualityMeasuresResults = new[] { Res(3, 3.5) },
                QualityRulesResults = new[] { Res(4, 4.5) },
                TechnicalCriteriaResults = new[] { Res(5, 5.5) },
                SizingMeasuresResults = new[] { Res(6, null, value: 600) },
                CostComplexityResults = new[] { Res(7, 7.5) }
            };
            for (var id = 1; id <= 5; id++)
                Assert.AreEqual(id + 0.5, BusinessCriteriaUtility.GetMetricValue(s, id), "grade of metric " + id);
            Assert.AreEqual(600.0, BusinessCriteriaUtility.GetMetricValue(s, 6), "sizing measure gives its value");
            Assert.AreEqual(7.5, BusinessCriteriaUtility.GetMetricValue(s, 7));
            Assert.IsNull(BusinessCriteriaUtility.GetMetricValue(s, 99));
            Assert.IsNull(BusinessCriteriaUtility.GetMetricValue(null, 1));
        }

        [TestMethod]
        public void TestMetricValueWithCompliance()
        {
            var s = new Snapshot
            {
                BusinessCriteriaResults = new[] { Res(1, 3.0, 0.9256) },
                TechnicalCriteriaResults = new[] { Res(5, 2.0, 0.5) },
                QualityRulesResults = new[] { Res(4, 1.0, 0.7425), Res(8, 1.0, null) },
                SizingMeasuresResults = new[] { Res(6, null, value: 600) },
                QualityDistributionsResults = new[] { Res(2, 2.5, 0.1) }
            };
            Assert.AreEqual(92.6, BusinessCriteriaUtility.GetMetricValue(s, 1, true));
            Assert.AreEqual(50.0, BusinessCriteriaUtility.GetMetricValue(s, 5, true));
            Assert.AreEqual(74.3, BusinessCriteriaUtility.GetMetricValue(s, 4, true));
            Assert.IsNull(BusinessCriteriaUtility.GetMetricValue(s, 8, true), "no score gives null, not the grade");
            Assert.AreEqual(600.0, BusinessCriteriaUtility.GetMetricValue(s, 6, true), "sizing has no compliance");
            Assert.AreEqual(2.5, BusinessCriteriaUtility.GetMetricValue(s, 2, true), "distribution has no compliance");
            Assert.AreEqual(3.0, BusinessCriteriaUtility.GetMetricValue(s, 1, false));
        }

        [TestMethod]
        public void TestMetricName()
        {
            var s = new Snapshot
            {
                BusinessCriteriaResults = new[] { Res(1, 1, name: "Business", shortName: "Biz") },
                QualityDistributionsResults = new[] { Res(2, 1, name: "Distribution") },
                QualityMeasuresResults = new[] { Res(3, 1, name: "Measure", shortName: "Meas") },
                QualityRulesResults = new[] { Res(4, 1, name: "Rule", shortName: "R") },
                TechnicalCriteriaResults = new[] { Res(5, 1, name: "Technical", shortName: "Tech") },
                SizingMeasuresResults = new[] { Res(6, null, name: "Sizing", shortName: "Siz") },
                CostComplexityResults = new[] { Res(7, 1, name: "Complexity", shortName: "Cx") }
            };
            Assert.AreEqual("Business", BusinessCriteriaUtility.GetMetricName(s, 1));
            Assert.AreEqual("Biz", BusinessCriteriaUtility.GetMetricName(s, 1, true));
            Assert.AreEqual("Distribution", BusinessCriteriaUtility.GetMetricName(s, 2, true), "no short name: the name");
            Assert.AreEqual("Meas", BusinessCriteriaUtility.GetMetricName(s, 3, true));
            Assert.AreEqual("Rule", BusinessCriteriaUtility.GetMetricName(s, 4));
            Assert.AreEqual("Tech", BusinessCriteriaUtility.GetMetricName(s, 5, true));
            Assert.AreEqual("Siz", BusinessCriteriaUtility.GetMetricName(s, 6, true));
            Assert.AreEqual("Complexity", BusinessCriteriaUtility.GetMetricName(s, 7));
            Assert.AreEqual("Cx", BusinessCriteriaUtility.GetMetricName(s, 7, true));
            Assert.AreEqual(string.Empty, BusinessCriteriaUtility.GetMetricName(s, 99));
            Assert.IsNull(BusinessCriteriaUtility.GetMetricName(null, 1));
        }

        [TestMethod]
        public void TestShortNameOfEveryResultFamily()
        {
            var s = new Snapshot
            {
                QualityDistributionsResults = new[] { Res(2, 1, name: "Distribution", shortName: "Dist") },
                QualityMeasuresResults = new[] { Res(3, 1, name: "Measure", shortName: "Meas") },
                QualityRulesResults = new[] { Res(4, 1, name: "Rule", shortName: "R") },
                SizingMeasuresResults = new[] { Res(6, null, name: "Sizing", shortName: "Siz") }
            };
            Assert.AreEqual("Dist", BusinessCriteriaUtility.GetMetricName(s, 2, true));
            Assert.AreEqual("Meas", BusinessCriteriaUtility.GetMetricName(s, 3, true));
            Assert.AreEqual("R", BusinessCriteriaUtility.GetMetricName(s, 4, true));
            Assert.AreEqual("Siz", BusinessCriteriaUtility.GetMetricName(s, 6, true));
            Assert.AreEqual("Measure", BusinessCriteriaUtility.GetMetricName(s, 3, false));
            Assert.AreEqual("Sizing", BusinessCriteriaUtility.GetMetricName(s, 6, false));
        }

        [TestMethod]
        public void TestClassCannotBeInstantiatedFromOutside()
        {
            Assert.AreEqual(0, typeof(BusinessCriteriaUtility).GetConstructors().Length);
            Assert.IsNotNull(System.Activator.CreateInstance(typeof(BusinessCriteriaUtility), true));
        }

        [TestMethod]
        public void TestTechnicalCriteriasByBusinessCriterias()
        {
            var s = new Snapshot
            {
                QIBusinessCriterias = new[]
                {
                    new QIBusinessCriteria { Key = Tqi, Contributors = new[] { new QITechnicalCriteria { Key = 2 }, new QITechnicalCriteria { Key = 1 } } },
                    new QIBusinessCriteria { Key = Robustness, Contributors = new[] { new QITechnicalCriteria { Key = 3 } } },
                    new QIBusinessCriteria { Key = 60014, Contributors = null }
                },
                TechnicalCriteriaResults = new[] { Res(1, 2.346, name: "B tech"), Res(2, 3.0, name: "A tech"), Res(3, 4.0, name: "C tech"), Res(4, 1.0, name: "Not listed") }
            };

            var r = BusinessCriteriaUtility.GetTechnicalCriteriasByBusinessCriterias(s, new[] { "60017" }, -1).ToList();
            CollectionAssert.AreEqual(new[] { "A tech", "B tech" }, r.Select(_ => _.Name).ToArray(), "sorted by name");
            Assert.AreEqual(2.35, r[1].Grade, "grade rounded");
            Assert.AreEqual(2, r[0].Key);

            Assert.AreEqual(3, BusinessCriteriaUtility.GetTechnicalCriteriasByBusinessCriterias(s, new[] { "60017", "60013" }, 0).Count());
            Assert.AreEqual(1, BusinessCriteriaUtility.GetTechnicalCriteriasByBusinessCriterias(s, new[] { "60017", "60013" }, 1).Count());

            Assert.IsNull(BusinessCriteriaUtility.GetTechnicalCriteriasByBusinessCriterias(s, new string[0], 5));
            Assert.IsNull(BusinessCriteriaUtility.GetTechnicalCriteriasByBusinessCriterias(new Snapshot(), new[] { "60017" }, 5));
            Assert.IsNull(BusinessCriteriaUtility.GetTechnicalCriteriasByBusinessCriterias(s, new[] { "60014" }, 5), "criteria without contributors");
        }
    }
}
