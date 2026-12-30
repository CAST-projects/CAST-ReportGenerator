using CastReporting.BLL.Computing;
using CastReporting.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.UnitTest.BLL
{
    [TestClass]
    public class MeasureUtilityTests
    {
        private static ApplicationResult Measure(Constants.SizingInformations id, double? value, params ModuleResult[] modules)
        {
            return Measure((int)id, value, modules);
        }

        private static ApplicationResult Measure(int id, double? value, params ModuleResult[] modules)
        {
            return new ApplicationResult
            {
                Reference = new ResultReference { Key = id, Name = "Name " + id, ShortName = "Short " + id },
                DetailResult = new ResultDetail { Value = value },
                ModulesResult = modules,
                TechnologyResult = new TechnologyResult[0]
            };
        }

        private static ModuleResult Mod(int id, string name, double? value, params TechnologyResult[] technos)
        {
            return new ModuleResult
            {
                Module = new Module { Href = "AAD/modules/" + id, Name = name },
                DetailResult = value.HasValue ? new ResultDetail { Value = value } : null,
                TechnologyResults = technos
            };
        }

        private static TechnologyResult Techno(string name, double value)
        {
            return new TechnologyResult { Technology = name, DetailResult = new ResultDetail { Value = value } };
        }

        private static Snapshot Snap(params ApplicationResult[] measures)
        {
            return new Snapshot { SizingMeasuresResults = measures, Technologies = new string[0] };
        }

        private static Snapshot DatedSnap(double time, params ApplicationResult[] measures)
        {
            var s = Snap(measures);
            s.Annotation = new Annotation { Date = new CastDate { Time = time } };
            return s;
        }

        [TestMethod]
        public void TestGetSizingMeasureByEnumIsRounded()
        {
            var s = Snap(Measure(Constants.SizingInformations.CodeLineNumber, 1234.5678));
            Assert.AreEqual(1234.57, MeasureUtility.GetSizingMeasure(s, Constants.SizingInformations.CodeLineNumber));
            Assert.IsNull(MeasureUtility.GetSizingMeasure(s, Constants.SizingInformations.FileNumber));
            Assert.IsNull(MeasureUtility.GetSizingMeasure(null, Constants.SizingInformations.FileNumber));
            Assert.IsNull(MeasureUtility.GetSizingMeasure(new Snapshot(), Constants.SizingInformations.FileNumber));
            Assert.IsNull(MeasureUtility.GetSizingMeasure(Snap(new ApplicationResult { Reference = new ResultReference { Key = 10154 } }), Constants.SizingInformations.FileNumber), "no detail result");
        }

        [TestMethod]
        public void TestGetSizingMeasureByIdIsNotRounded()
        {
            var s = Snap(Measure(10151, 1234.5678));
            Assert.AreEqual(1234.5678, MeasureUtility.GetSizingMeasure(s, 10151));
            Assert.IsNull(MeasureUtility.GetSizingMeasure(s, 1));
            Assert.IsNull(MeasureUtility.GetSizingMeasure(null, 10151));
        }

        [TestMethod]
        public void TestGetSizingMeasureName()
        {
            var s = Snap(Measure(10151, 1));
            Assert.AreEqual("Name 10151", MeasureUtility.GetSizingMeasureName(s, 10151));
            Assert.AreEqual("Short 10151", MeasureUtility.GetSizingMeasureName(s, 10151, true));
            Assert.IsNull(MeasureUtility.GetSizingMeasureName(s, 1));
            Assert.IsNull(MeasureUtility.GetSizingMeasureName(null, 10151));
            var noShort = Snap(new ApplicationResult { Reference = new ResultReference { Key = 5, Name = "Only name" } });
            Assert.AreEqual("Only name", MeasureUtility.GetSizingMeasureName(noShort, 5, true), "falls back to the name");
        }

        [TestMethod]
        public void TestGetSizingMeasureModule()
        {
            var s = Snap(Measure(10151, 100, Mod(1, "A", 60), Mod(2, "B", 40), Mod(3, "C", null)));
            Assert.AreEqual(60.0, MeasureUtility.GetSizingMeasureModule(s, 1, 10151));
            Assert.AreEqual(40.0, MeasureUtility.GetSizingMeasureModule(s, 2, 10151));
            Assert.IsNull(MeasureUtility.GetSizingMeasureModule(s, 3, 10151), "module without detail");
            Assert.IsNull(MeasureUtility.GetSizingMeasureModule(s, 9, 10151), "unknown module");
            Assert.IsNull(MeasureUtility.GetSizingMeasureModule(s, 1, 1), "unknown measure");
            Assert.IsNull(MeasureUtility.GetSizingMeasureModule(null, 1, 10151));
        }

        [TestMethod]
        public void TestNamedSizingMeasures()
        {
            var s = Snap(
                Measure(Constants.SizingInformations.AddedFunctionPoints, 1),
                Measure(Constants.SizingInformations.DeletedFunctionPoints, 2),
                Measure(Constants.SizingInformations.ModifiedFunctionPoints, 3),
                Measure(Constants.SizingInformations.UnadjustedDataFunctions, 4),
                Measure(Constants.SizingInformations.UnadjustedTransactionalFunctions, 5),
                Measure(Constants.SizingInformations.TechnicalDebt, 6),
                Measure(Constants.SizingInformations.RemovedViolationsTechnicalDebt, 7),
                Measure(Constants.SizingInformations.AddedViolationsTechnicalDebt, 8),
                Measure(Constants.SizingInformations.FileNumber, 9),
                Measure(Constants.SizingInformations.ClassNumber, 10),
                Measure(Constants.SizingInformations.SQLArtifactNumber, 11),
                Measure(Constants.SizingInformations.TableNumber, 12),
                Measure(Constants.SizingInformations.AutomatedIFPUGFunctionPointsEstimation, 13),
                Measure(Constants.SizingInformations.DecisionPointsNumber, 14),
                Measure(Constants.SizingInformations.BackfiredIFPUGFunctionPoints, 15),
                Measure(Constants.SizingInformations.CodeLineNumber, 16),
                Measure(Constants.SizingInformations.CriticalQualityRulesWithViolationsNewModifiedCodeNumber, 17));

            Assert.AreEqual(1.0, MeasureUtility.GetAddedFunctionPoint(s));
            Assert.AreEqual(2.0, MeasureUtility.GetDeletedFunctionPoint(s));
            Assert.AreEqual(3.0, MeasureUtility.GetModifiedFunctionPoint(s));
            Assert.AreEqual(4.0, MeasureUtility.GetAfpMetricDF(s));
            Assert.AreEqual(5.0, MeasureUtility.GetAfpMetricTF(s));
            Assert.AreEqual(6.0, MeasureUtility.GetTechnicalDebtMetric(s));
            Assert.AreEqual(7.0, MeasureUtility.GetRemovedTechDebtMetric(s));
            Assert.AreEqual(8.0, MeasureUtility.GetAddedTechDebtMetric(s));
            Assert.AreEqual(9.0, MeasureUtility.GetFileNumber(s));
            Assert.AreEqual(10.0, MeasureUtility.GetClassNumber(s));
            Assert.AreEqual(11.0, MeasureUtility.GetSqlArtifactNumber(s));
            Assert.AreEqual(12.0, MeasureUtility.GetTableNumber(s));
            Assert.AreEqual(13.0, MeasureUtility.GetAutomatedIFPUGFunction(s));
            Assert.AreEqual(14.0, MeasureUtility.GetDecisionPointsNumber(s));
            Assert.AreEqual(15.0, MeasureUtility.GetBackfiredIFPUGFunction(s));
            Assert.AreEqual(16.0, MeasureUtility.GetCodeLineNumber(s));
            Assert.AreEqual(17, MeasureUtility.GetAddedCriticalViolations(s));

            Assert.IsNull(MeasureUtility.GetCodeLineNumber(Snap()));
            Assert.IsNull(MeasureUtility.GetAddedCriticalViolations(Snap()));
        }

        [TestMethod]
        public void TestSumDeltaIndicatorWithoutPreviousSnapshot()
        {
            var cur = DatedSnap(3000, Measure(Constants.SizingInformations.AddedFunctionPoints, 10));
            var app = new Application { Snapshots = new[] { cur } };
            Assert.AreEqual(10.0, MeasureUtility.SumDeltaIndicator(cur, null, app, Constants.SizingInformations.AddedFunctionPoints));
            Assert.IsNull(MeasureUtility.SumDeltaIndicator(cur, null, null, Constants.SizingInformations.AddedFunctionPoints));
            Assert.IsNull(MeasureUtility.SumDeltaIndicator(null, null, app, Constants.SizingInformations.AddedFunctionPoints));
            Assert.IsNull(MeasureUtility.SumDeltaIndicator(new Snapshot(), null, app, Constants.SizingInformations.AddedFunctionPoints));
        }

        [TestMethod]
        public void TestSumDeltaIndicatorAddsIntermediateSnapshots()
        {
            var id = Constants.SizingInformations.AddedFunctionPoints;
            var prev = DatedSnap(1000, Measure(id, 1));
            var mid1 = DatedSnap(2000, Measure(id, 5));
            var mid2 = DatedSnap(3000, Measure(id, 7));
            var cur = DatedSnap(4000, Measure(id, 10));
            var after = DatedSnap(5000, Measure(id, 100));
            var app = new Application { Snapshots = new[] { prev, mid1, mid2, cur, after } };

            Assert.AreEqual(22.0, MeasureUtility.SumDeltaIndicator(cur, prev, app, id), "current + snapshots strictly between previous and current");
            Assert.AreEqual(10.0, MeasureUtility.SumDeltaIndicator(cur, mid2, app, id), "nothing between consecutive snapshots");
        }

        [TestMethod]
        public void TestGetSizingMeasureTechnologies()
        {
            var s = Snap(Measure(10151, 100, Mod(1, "A", 60, Techno("Java", 40), Techno("SQL", 20)), Mod(2, "B", 40)));
            var result = MeasureUtility.GetSizingMeasureTechnologies(s, "AAD/modules/1", 10151);
            Assert.AreEqual(2, result.Count);
            Assert.AreEqual("Java", result[0].Name);
            Assert.AreEqual(40.0, result[0].Value);
            Assert.AreEqual("SQL", result[1].Name);

            Assert.AreEqual(0, MeasureUtility.GetSizingMeasureTechnologies(s, "AAD/modules/9", 10151).Count);
            Assert.AreEqual(0, MeasureUtility.GetSizingMeasureTechnologies(s, "AAD/modules/1", 1).Count);
            Assert.AreEqual(0, MeasureUtility.GetSizingMeasureTechnologies(null, "AAD/modules/1", 10151).Count);
        }

        [TestMethod]
        public void TestGetTechnoLoc()
        {
            var loc = Measure(Constants.SizingInformations.CodeLineNumber, 100);
            loc.TechnologyResult = new[] { Techno("Java", 70), Techno("SQL", 25), Techno("HTML5", 5) };
            var s = Snap(loc);
            s.Technologies = new[] { "Java", "SQL", "HTML5", "APM Module", "Unused" };

            var all = MeasureUtility.GetTechnoLoc(s, 10);
            CollectionAssert.AreEqual(new[] { "Java", "SQL", "HTML5" }, all.Select(_ => _.Name).ToArray(), "sorted by value, only technologies with a result, APM modules excluded");
            var top2 = MeasureUtility.GetTechnoLoc(s, 2);
            Assert.AreEqual(2, top2.Count);
            Assert.AreEqual(70.0, top2[0].Value);

            Assert.IsNull(MeasureUtility.GetTechnoLoc(null, 2));
            Assert.IsNull(MeasureUtility.GetTechnoLoc(new Snapshot(), 2));
        }

        [TestMethod]
        public void TestGetTechnoLocIgnoresNullMeasure()
        {
            var s = Snap(Measure(Constants.SizingInformations.CodeLineNumber, 0));
            s.Technologies = new[] { "Java" };
            Assert.AreEqual(0, MeasureUtility.GetTechnoLoc(s, 5).Count, "no code line means no technology");
        }

        [TestMethod]
        public void TestGetTechnoClassesAndComplexity()
        {
            var classes = Measure(Constants.SizingInformations.ClassNumber, 30);
            classes.TechnologyResult = new[] { Techno("Java", 20), Techno("C#", 10) };
            var decisions = Measure(Constants.SizingInformations.DecisionPointsNumber, 300);
            decisions.TechnologyResult = new[] { Techno("Java", 100), Techno("C#", 200) };
            var s = Snap(classes, decisions);
            s.Technologies = new[] { "Java", "C#", "APM Module" };

            var c = MeasureUtility.GetTechnoClasses(s, 5);
            Assert.AreEqual("Java", c[0].Name);
            Assert.AreEqual(20.0, c[0].Value);
            Assert.AreEqual(2, c.Count);

            var d = MeasureUtility.GetTechnoComplexity(s, 5);
            Assert.AreEqual("C#", d[0].Name, "sorted by decreasing value");
            Assert.AreEqual(200.0, d[0].Value);

            Assert.AreEqual(1, MeasureUtility.GetTechnoClasses(s, 1).Count);
            Assert.IsNull(MeasureUtility.GetTechnoClasses(null, 1));
            Assert.IsNull(MeasureUtility.GetTechnoComplexity(new Snapshot(), 1));
        }

        [TestMethod]
        public void TestGetTechnoClassesGivesMinusOneWithoutTechnologyResult()
        {
            var classes = Measure(Constants.SizingInformations.ClassNumber, 30);
            classes.TechnologyResult = new[] { Techno("Java", 20) };
            var s = Snap(classes);
            s.Technologies = new[] { "Java", "Cobol" };
            var c = MeasureUtility.GetTechnoClasses(s, 5);
            Assert.AreEqual(-1.0, c.Single(_ => _.Name == "Cobol").Value);
        }

        [TestMethod]
        public void TestGetModulesMeasure()
        {
            var s = Snap(
                Measure(Constants.SizingInformations.CodeLineNumber, 100, Mod(1, "A", 10), Mod(2, "B", 60), Mod(3, "C", null), Mod(4, "D", 30)),
                Measure(Constants.SizingInformations.FileNumber, 5, Mod(1, "A", 999)));

            var all = MeasureUtility.GetModulesMeasure(s, 10, Constants.SizingInformations.CodeLineNumber);
            CollectionAssert.AreEqual(new[] { "B", "D", "A" }, all.Select(_ => _.Name).ToArray(), "sorted, module without result skipped");
            Assert.AreEqual(60.0, all[0].Value);
            Assert.AreEqual(2, MeasureUtility.GetModulesMeasure(s, 2, Constants.SizingInformations.CodeLineNumber).Count);
            Assert.AreEqual(0, MeasureUtility.GetModulesMeasure(s, 2, Constants.SizingInformations.ClassNumber).Count);
            Assert.IsNull(MeasureUtility.GetModulesMeasure(null, 2, Constants.SizingInformations.CodeLineNumber));
        }
    }
}
