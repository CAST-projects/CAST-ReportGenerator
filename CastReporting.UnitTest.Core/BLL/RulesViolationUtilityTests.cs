using CastReporting.BLL.Computing;
using CastReporting.Domain;
using CastReporting.Domain.Interfaces;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.UnitTest.BLL
{
    [TestClass]
    public class RulesViolationUtilityTests
    {
        private const int Bc = 60017;
        private const int Tc = 61001;
        private const int Qr = 7000;

        #region helpers

        private class FakeRuleExplorer : IRuleExplorer
        {
            public Dictionary<int, List<RuleDetails>> RulesByCriteria = new Dictionary<int, List<RuleDetails>>();
            public string LastDomain;
            public long LastSnapshotId;

            public IEnumerable<RuleDetails> GetRulesDetails(string domain, int businessCriteria, long snapshotId)
            {
                LastDomain = domain;
                LastSnapshotId = snapshotId;
                return RulesByCriteria.TryGetValue(businessCriteria, out var l) ? l : new List<RuleDetails>();
            }

            public void PrefetchRules(string domain, IEnumerable<string> ruleIds) { }
            public void PrefetchCriteriaContributors(string domain, IEnumerable<string> criteriaIds, long snapshotId) { }

            public RuleDescription GetSpecificRule(string domain, string ruleId) { throw new NotImplementedException(); }
            public IEnumerable<StandardTag> GetQualityStandardTagsApplicabilityByCategory(string domain, string category) { throw new NotImplementedException(); }
            public IEnumerable<Result> GetRulesViolations(string snapshotHRef, string ruleId) { throw new NotImplementedException(); }
            public IEnumerable<Contributor> GetCriteriaContributors(string domain, string technicalCriteria, long snapshotHRef) { throw new NotImplementedException(); }
            public IEnumerable<DeltaComponent> GetDeltaComponents(string href, string status, string currentSnapshotId, string previousSnapshotId, string technology) { throw new NotImplementedException(); }
            public void Dispose() { }
        }

        private static EvolutionSummary Evo(int total, int added, int removed, int totalCrit, int addedCrit, int removedCrit)
        {
            return new EvolutionSummary
            {
                TotalViolations = total, AddedViolations = added, RemovedViolations = removed,
                TotalCriticalViolations = totalCrit, AddedCriticalViolations = addedCrit, RemovedCriticalViolations = removedCrit
            };
        }

        private static ResultDetail Detail(EvolutionSummary evo = null, int? failed = null, int? total = null, double? grade = null, double? score = null, double? ratio = null)
        {
            return new ResultDetail
            {
                EvolutionSummary = evo,
                Grade = grade,
                Score = score,
                ViolationRatio = failed.HasValue || total.HasValue || ratio.HasValue
                    ? new ViolationRatio { FailedChecks = failed, TotalChecks = total, Ratio = ratio } : null
            };
        }

        private static ApplicationResult Res(int key, ResultDetail detail, string name = null, string critical = "false", string href = null,
                                             ModuleResult[] modules = null, TechnologyResult[] technos = null)
        {
            return new ApplicationResult
            {
                Reference = new ResultReference { Key = key, Name = name ?? "N" + key, HRef = href ?? "ref/" + key, Critical = critical },
                DetailResult = detail,
                ModulesResult = modules ?? new ModuleResult[0],
                TechnologyResult = technos ?? new TechnologyResult[0]
            };
        }

        private static ModuleResult Mod(int id, ResultDetail d, params TechnologyResult[] technos)
        {
            return new ModuleResult { Module = new Module { Href = "AAD/modules/" + id, Name = "Mod" + id }, DetailResult = d, TechnologyResults = technos };
        }

        private static TechnologyResult Techno(string name, ResultDetail d)
        {
            return new TechnologyResult { Technology = name, DetailResult = d };
        }

        private static Snapshot Snap(IEnumerable<ApplicationResult> bc = null, IEnumerable<ApplicationResult> tc = null, IEnumerable<ApplicationResult> qr = null)
        {
            return new Snapshot
            {
                Href = "DOM/applications/1/snapshots/5",
                BusinessCriteriaResults = bc ?? new ApplicationResult[0],
                TechnicalCriteriaResults = tc ?? new ApplicationResult[0],
                QualityRulesResults = qr ?? new ApplicationResult[0]
            };
        }

        #endregion

        #region violation counters

        [TestMethod]
        public void TestGetViolStatForEachMetricType()
        {
            var s = Snap(
                new[] { Res(Bc, Detail(Evo(10, 2, 1, 5, 1, 0))) },
                new[] { Res(Tc, Detail(Evo(20, 4, 3, 8, 2, 1))) },
                new[] { Res(Qr, Detail(Evo(99, 6, 5, 99, 9, 9), failed: 30, total: 100)) });

            var bc = RulesViolationUtility.GetViolStat(s, Bc);
            Assert.AreEqual(Bc, bc.Id);
            Assert.AreEqual(10, bc.TotalViolations);
            Assert.AreEqual(2, bc.AddedViolations);
            Assert.AreEqual(1, bc.RemovedViolations);
            Assert.AreEqual(5, bc.TotalCriticalViolations);
            Assert.AreEqual(1, bc.AddedCriticalViolations);
            Assert.AreEqual(0, bc.RemovedCriticalViolations);

            Assert.AreEqual(20, RulesViolationUtility.GetViolStat(s, Tc).TotalViolations);

            var qr = RulesViolationUtility.GetViolStat(s, Qr);
            Assert.AreEqual(30, qr.TotalViolations, "quality rule: total is the number of failed checks");
            Assert.AreEqual(30, qr.TotalCriticalViolations, "no critical for a quality rule: same values");
            Assert.AreEqual(6, qr.AddedViolations);
            Assert.AreEqual(6, qr.AddedCriticalViolations);
            Assert.AreEqual(5, qr.RemovedViolations);

            Assert.IsNull(RulesViolationUtility.GetViolStat(s, 1));
        }

        [TestMethod]
        public void TestGetViolStatWithoutEvolutionSummary()
        {
            var s = Snap(new[] { Res(Bc, Detail()) });
            var r = RulesViolationUtility.GetViolStat(s, Bc);
            Assert.IsNull(r.TotalViolations);
            Assert.IsNull(r.AddedCriticalViolations);
        }

        [TestMethod]
        public void TestGetViolStatModule()
        {
            var s = Snap(
                new[] { Res(Bc, Detail(), modules: new[] { Mod(1, Detail(Evo(10, 2, 1, 5, 1, 0))), Mod(2, Detail(Evo(11, 0, 0, 0, 0, 0))) }) },
                new[] { Res(Tc, Detail(), modules: new[] { Mod(1, Detail(Evo(20, 4, 3, 8, 2, 1))) }) },
                new[] { Res(Qr, Detail(), modules: new[] { Mod(1, Detail(Evo(0, 6, 5, 0, 0, 0), failed: 30)) }) });

            Assert.AreEqual(10, RulesViolationUtility.GetViolStatModule(s, 1, Bc).TotalViolations);
            Assert.AreEqual(11, RulesViolationUtility.GetViolStatModule(s, 2, Bc).TotalViolations);
            Assert.AreEqual(8, RulesViolationUtility.GetViolStatModule(s, 1, Tc).TotalCriticalViolations);
            var qr = RulesViolationUtility.GetViolStatModule(s, 1, Qr);
            Assert.AreEqual(30, qr.TotalViolations);
            Assert.AreEqual(30, qr.TotalCriticalViolations);
            Assert.AreEqual(6, qr.AddedViolations);

            var unknownModule = RulesViolationUtility.GetViolStatModule(s, 9, Bc);
            Assert.IsNotNull(unknownModule);
            Assert.IsNull(unknownModule.TotalViolations);
            Assert.IsNull(RulesViolationUtility.GetViolStatModule(s, 1, 1));
        }

        [TestMethod]
        public void TestGetViolStatTechno()
        {
            var s = Snap(
                new[] { Res(Bc, Detail(), technos: new[] { Techno("Java", Detail(Evo(10, 2, 1, 5, 1, 0))) }) },
                new[] { Res(Tc, Detail(), technos: new[] { Techno("Java", Detail(Evo(20, 4, 3, 8, 2, 1))) }) },
                new[] { Res(Qr, Detail(), technos: new[] { Techno("SQL", Detail(Evo(0, 6, 5, 0, 0, 0), failed: 30)) }) });

            Assert.AreEqual(10, RulesViolationUtility.GetViolStatTechno(s, "Java", Bc).TotalViolations);
            Assert.AreEqual(3, RulesViolationUtility.GetViolStatTechno(s, "Java", Tc).RemovedViolations);
            Assert.AreEqual(30, RulesViolationUtility.GetViolStatTechno(s, "SQL", Qr).TotalCriticalViolations);
            Assert.IsNull(RulesViolationUtility.GetViolStatTechno(s, "SQL", Bc).TotalViolations);
            Assert.IsNull(RulesViolationUtility.GetViolStatTechno(s, "Java", 1));
        }

        [TestMethod]
        public void TestGetViolStatModuleTechno()
        {
            var s = Snap(
                new[] { Res(Bc, Detail(), modules: new[] { Mod(1, Detail(), Techno("Java", Detail(Evo(10, 2, 1, 5, 1, 0)))) }) },
                new[] { Res(Tc, Detail(), modules: new[] { Mod(1, Detail(), Techno("Java", Detail(Evo(20, 4, 3, 8, 2, 1)))) }) },
                new[] { Res(Qr, Detail(), modules: new[] { Mod(1, Detail(), Techno("Java", Detail(Evo(0, 6, 5, 0, 0, 0), failed: 30))) }) });

            Assert.AreEqual(10, RulesViolationUtility.GetViolStatModuleTechno(s, 1, "Java", Bc).TotalViolations);
            Assert.AreEqual(8, RulesViolationUtility.GetViolStatModuleTechno(s, 1, "Java", Tc).TotalCriticalViolations);
            Assert.AreEqual(30, RulesViolationUtility.GetViolStatModuleTechno(s, 1, "Java", Qr).TotalViolations);
            Assert.IsNull(RulesViolationUtility.GetViolStatModuleTechno(s, 1, "SQL", Bc).TotalViolations);
            Assert.IsNull(RulesViolationUtility.GetViolStatModuleTechno(s, 1, "Java", 1));
        }

        [TestMethod]
        public void TestAggregatedViolStatIsTheSum()
        {
            var a = Snap(new[] { Res(Bc, Detail(Evo(10, 2, 1, 5, 1, 0))) });
            var b = Snap(new[] { Res(Bc, Detail(Evo(20, 3, 2, 6, 2, 1))) });
            var c = Snap();
            var list = new Dictionary<Application, Snapshot>
            {
                { new Application { Href = "a" }, a }, { new Application { Href = "b" }, b }, { new Application { Href = "c" }, c }
            };
            var r = RulesViolationUtility.GetAggregatedViolStat(list, Bc);
            Assert.AreEqual(Bc, r.Id);
            Assert.AreEqual(30, r.TotalViolations);
            Assert.AreEqual(5, r.AddedViolations);
            Assert.AreEqual(3, r.RemovedViolations);
            Assert.AreEqual(11, r.TotalCriticalViolations);
            Assert.AreEqual(3, r.AddedCriticalViolations);
            Assert.AreEqual(1, r.RemovedCriticalViolations);
            Assert.AreEqual(0, RulesViolationUtility.GetAggregatedViolStat(new Dictionary<Application, Snapshot>(), Bc).TotalViolations);
        }

        [TestMethod]
        public void TestAggregatedViolStatTechnoIsTheSum()
        {
            var a = Snap(new[] { Res(Bc, Detail(), technos: new[] { Techno("Java", Detail(Evo(10, 2, 1, 5, 1, 0))) }) });
            var b = Snap(new[] { Res(Bc, Detail(), technos: new[] { Techno("Java", Detail(Evo(20, 3, 2, 6, 2, 1))), Techno("SQL", Detail(Evo(1, 1, 1, 1, 1, 1))) }) });
            var c = Snap(new[] { Res(Bc, Detail(), technos: new[] { Techno("SQL", Detail(Evo(7, 7, 7, 7, 7, 7))) }) });
            var list = new Dictionary<Application, Snapshot>
            {
                { new Application { Href = "a" }, a }, { new Application { Href = "b" }, b }, { new Application { Href = "c" }, c }
            };
            var java = RulesViolationUtility.GetAggregatedViolStatTechno(list, "Java", Bc);
            Assert.AreEqual(30, java.TotalViolations);
            Assert.AreEqual(11, java.TotalCriticalViolations);
            Assert.AreEqual(8, RulesViolationUtility.GetAggregatedViolStatTechno(list, "SQL", Bc).TotalViolations);
            Assert.AreEqual(0, RulesViolationUtility.GetAggregatedViolStatTechno(list, "Cobol", Bc).TotalViolations);
        }

        [TestMethod]
        public void TestGetBCEvolutionSummary()
        {
            var s = Snap(new[] { Res(Bc, Detail(Evo(10, 2, 1, 5, 1, 0))), Res(60016, Detail()) });
            var r = RulesViolationUtility.GetBCEvolutionSummary(s, Bc).ToList();
            Assert.AreEqual(1, r.Count);
            Assert.AreEqual(Constants.BusinessCriteria.TechnicalQualityIndex, r[0].BusinessCriteria);
            Assert.AreEqual(10, r[0].TotalViolations);
            Assert.AreEqual(1, r[0].RemovedViolations);
            Assert.AreEqual(0, r[0].RemovedCriticalViolations);

            Assert.AreEqual(0, RulesViolationUtility.GetBCEvolutionSummary(s, 60016).Count(), "no summary");
            Assert.IsNull(RulesViolationUtility.GetBCEvolutionSummary(null, Bc));
            Assert.IsNull(RulesViolationUtility.GetBCEvolutionSummary(new Snapshot(), Bc));
        }

        [TestMethod]
        public void TestGetStatViolationByModule()
        {
            var m1 = Mod(1, Detail(Evo(10, 2, 1, 5, 1, 0)));
            var m2 = Mod(2, Detail(Evo(11, 0, 0, 0, 0, 0)));
            var s = Snap(new[]
            {
                Res(Bc, Detail(), modules: new[] { m1, m2 }),
                Res(60016, Detail(), modules: new[] { Mod(1, Detail(Evo(3, 3, 3, 3, 3, 3))) })
            });
            var stats = RulesViolationUtility.GetStatViolation(s);
            Assert.AreEqual(2, stats.Count, "one entry per module (distinct by href)");
            var mod1 = stats.Single(_ => _.ModuleName == "Mod1");
            Assert.AreEqual(2, mod1.Stats.Count);
            Assert.AreEqual(10, mod1[Constants.BusinessCriteria.TechnicalQualityIndex].TotalViolations);
            Assert.AreEqual(3, mod1[Constants.BusinessCriteria.Security].TotalViolations);
            var mod2 = stats.Single(_ => _.ModuleName == "Mod2");
            Assert.AreEqual(1, mod2.Stats.Count);

            Assert.IsNull(RulesViolationUtility.GetStatViolation(null));
            Assert.IsNull(RulesViolationUtility.GetStatViolation(new Snapshot()));
        }

        #endregion

        #region checks

        [TestMethod]
        public void TestTotalAndFailedChecks()
        {
            var r = new Result { ApplicationResults = new[] { Res(Qr, Detail(failed: 3, total: 10)) } };
            Assert.AreEqual(10, RulesViolationUtility.GetTotalChecks(r));
            Assert.AreEqual(3, RulesViolationUtility.GetFailedChecks(r));

            Assert.IsNull(RulesViolationUtility.GetTotalChecks(null));
            Assert.IsNull(RulesViolationUtility.GetFailedChecks(null));
            var empty = new Result { ApplicationResults = new ApplicationResult[0] };
            Assert.IsNull(RulesViolationUtility.GetTotalChecks(empty));
            Assert.IsNull(RulesViolationUtility.GetFailedChecks(empty));
            var noRatio = new Result { ApplicationResults = new[] { Res(Qr, Detail()) } };
            Assert.IsNull(RulesViolationUtility.GetTotalChecks(noRatio));
            Assert.IsNull(RulesViolationUtility.GetFailedChecks(noRatio));
        }

        #endregion

        #region rule violations lists

        private static Snapshot SnapWithRuleViolations()
        {
            var bc = Res(Bc, Detail());
            bc.CriticalRulesViolation = new[]
            {
                Res(1, Detail(failed: 5, total: 50, grade: 2.0, ratio: 0.9), name: "Crit A", critical: "true", href: "r/1"),
                Res(2, Detail(failed: 0, total: 20, grade: 4.0, ratio: 1.0), name: "Crit B", critical: "true", href: "r/2")
            };
            bc.NonCriticalRulesViolation = new[]
            {
                Res(3, Detail(failed: 9, total: 90, grade: 3.0, ratio: 0.9), name: "Non C", critical: "false", href: "r/3"),
                Res(4, new ResultDetail(), name: "No ratio", href: "r/4")
            };
            var other = Res(60016, Detail());
            other.CriticalRulesViolation = new[] { Res(1, Detail(failed: 7, total: 50, grade: 1.0, ratio: 0.8), name: "Crit A", critical: "true", href: "r/1") };
            other.NonCriticalRulesViolation = new ApplicationResult[0];
            return Snap(new[] { bc, other });
        }

        [TestMethod]
        public void TestGetRuleViolationsCriticalOnlyFailed()
        {
            var s = SnapWithRuleViolations();
            var r = RulesViolationUtility.GetRuleViolations(s, Constants.RulesViolation.CriticalRulesViolation, Constants.BusinessCriteria.TechnicalQualityIndex, true, 10);
            Assert.AreEqual(1, r.Count, "rule without failed checks is dropped");
            Assert.AreEqual("Crit A", r[0].Rule.Name);
            Assert.AreEqual(5, r[0].TotalFailed);
            Assert.AreEqual(50, r[0].TotalChecks);
            Assert.AreEqual(2.0, r[0].Grade);
        }

        [TestMethod]
        public void TestGetRuleViolationsIncludingPassedAndTop()
        {
            var s = SnapWithRuleViolations();
            var all = RulesViolationUtility.GetRuleViolations(s, Constants.RulesViolation.All, Constants.BusinessCriteria.TechnicalQualityIndex, false, 10);
            CollectionAssert.AreEqual(new[] { "Non C", "Crit A", "Crit B" }, all.Select(_ => _.Rule.Name).ToArray(), "sorted by failed checks, rules without ratio ignored");
            var top = RulesViolationUtility.GetRuleViolations(s, Constants.RulesViolation.All, Constants.BusinessCriteria.TechnicalQualityIndex, false, 1);
            Assert.AreEqual(1, top.Count);
            Assert.AreEqual("Non C", top[0].Rule.Name);
        }

        [TestMethod]
        public void TestGetRuleViolationsAllCriteriaDistinctRules()
        {
            var s = SnapWithRuleViolations();
            var r = RulesViolationUtility.GetRuleViolations(s, Constants.RulesViolation.CriticalRulesViolation, 0, true, 10);
            Assert.AreEqual(1, r.Count, "rule 1 appears for two criteria: kept once");
        }

        [TestMethod]
        public void TestGetRuleViolationsNonCritical()
        {
            var s = SnapWithRuleViolations();
            var r = RulesViolationUtility.GetRuleViolations(s, Constants.RulesViolation.NonCriticalRulesViolation, Constants.BusinessCriteria.TechnicalQualityIndex, false, 10);
            Assert.AreEqual(1, r.Count);
            Assert.AreEqual("Non C", r[0].Rule.Name);
        }

        [TestMethod]
        public void TestGetAllRuleViolations()
        {
            var s = SnapWithRuleViolations();
            var r = RulesViolationUtility.GetAllRuleViolations(s, Constants.RulesViolation.All, Constants.BusinessCriteria.TechnicalQualityIndex, false);
            Assert.AreEqual(3, r.Count);
            Assert.AreEqual("Non C", r[0].Rule.Name);
            Assert.IsFalse(r[0].Rule.Critical);
            Assert.AreEqual(0.9, r[0].Compliance);
            Assert.IsTrue(r.Single(_ => _.Rule.Name == "Crit A").Rule.Critical);

            var onlyFailed = RulesViolationUtility.GetAllRuleViolations(s, Constants.RulesViolation.All, Constants.BusinessCriteria.TechnicalQualityIndex, true);
            Assert.AreEqual(2, onlyFailed.Count);

            Assert.IsNull(RulesViolationUtility.GetAllRuleViolations(null, Constants.RulesViolation.All, 0, false));
            Assert.IsNull(RulesViolationUtility.GetAllRuleViolations(new Snapshot(), Constants.RulesViolation.All, 0, false));
        }

        [TestMethod]
        public void TestGetNbRuleWithViolations()
        {
            var s = SnapWithRuleViolations();
            Assert.AreEqual(3, RulesViolationUtility.GetNbRuleWithViolations(s, Constants.RulesViolation.All, Constants.BusinessCriteria.TechnicalQualityIndex, false));
            Assert.AreEqual(2, RulesViolationUtility.GetNbRuleWithViolations(s, Constants.RulesViolation.All, Constants.BusinessCriteria.TechnicalQualityIndex, true));
            Assert.AreEqual(2, RulesViolationUtility.GetNbRuleWithViolations(s, Constants.RulesViolation.CriticalRulesViolation, 0, false), "distinct rules over all criteria");
            Assert.AreEqual(0, RulesViolationUtility.GetNbRuleWithViolations(s, Constants.RulesViolation.NonCriticalRulesViolation, Constants.BusinessCriteria.Security, false));
            Assert.IsNull(RulesViolationUtility.GetNbRuleWithViolations(null, Constants.RulesViolation.All, 0, false));
        }

        #endregion

        #region by technical criteria / rule

        [TestMethod]
        public void TestGetTechnicalCriteriaViolations()
        {
            var s = Snap(tc: new[]
            {
                TcWithRules(1, "TC one", 2.0, 0.5, failed: new[] { 3, 4 }, total: new[] { 10, 10 }),
                TcWithRules(2, "TC two", 3.0, 0.7, failed: new[] { 10 }, total: new[] { 50 }),
                TcWithRules(3, "Other BC", 1.0, 0.1, failed: new[] { 100 }, total: new[] { 100 })
            });
            s.QIBusinessCriterias = new[]
            {
                new QIBusinessCriteria { Key = Bc, Contributors = new[] { new QITechnicalCriteria { Key = 1 }, new QITechnicalCriteria { Key = 2 } } },
                new QIBusinessCriteria { Key = 60016, Contributors = new[] { new QITechnicalCriteria { Key = 3 } } }
            };
            var r = RulesViolationUtility.GetTechnicalCriteriaViolations(s, Constants.BusinessCriteria.TechnicalQualityIndex, 10);
            Assert.AreEqual(2, r.Count);
            Assert.AreEqual("TC two", r[0].Name, "sorted by failed checks");
            Assert.AreEqual(10, r[0].TotalFailed);
            Assert.AreEqual(50, r[0].TotalChecks);
            Assert.AreEqual(3.0, r[0].Grade);
            Assert.AreEqual(0.7, r[0].Compliance, "compliance is the score of the criteria");
            Assert.AreEqual(7, r[1].TotalFailed);
            Assert.AreEqual(20, r[1].TotalChecks);

            Assert.AreEqual(1, RulesViolationUtility.GetTechnicalCriteriaViolations(s, Constants.BusinessCriteria.TechnicalQualityIndex, 1).Count);
            Assert.IsNull(RulesViolationUtility.GetTechnicalCriteriaViolations(new Snapshot { TechnicalCriteriaResults = new ApplicationResult[0] }, Constants.BusinessCriteria.TechnicalQualityIndex, 1));
        }

        private static ApplicationResult TcWithRules(int key, string name, double grade, double score, int[] failed, int[] total)
        {
            var tc = Res(key, Detail(grade: grade, score: score), name: name);
            tc.RulesViolation = failed.Select((f, i) => Res(900 + i, Detail(failed: f, total: total[i]))).ToArray();
            return tc;
        }

        [TestMethod]
        public void TestGetNbViolationByRule()
        {
            var explorer = new FakeRuleExplorer();
            explorer.RulesByCriteria[Bc] = new List<RuleDetails>
            {
                new RuleDetails { Key = 10, Href = "h10", Name = "Rule B", CompoundedWeight = 4, Critical = false },
                new RuleDetails { Key = 11, Href = "h11", Name = "Rule A", CompoundedWeight = 8, Critical = true },
                new RuleDetails { Key = 12, Href = "h12", Name = "Rule without result", CompoundedWeight = 1 }
            };
            explorer.RulesByCriteria[60016] = new List<RuleDetails>
            {
                new RuleDetails { Key = 10, Href = "h10", Name = "Rule B", CompoundedWeight = 6, Critical = true }
            };

            var tc = Res(Tc, Detail(), name: "TC name");
            tc.RulesViolation = new[]
            {
                Res(10, Detail(failed: 2, total: 20, grade: 3.0, ratio: 0.9)),
                Res(11, Detail(failed: 5, total: 50, grade: 2.0, ratio: 0.9))
            };
            var s = Snap(tc: new[] { tc });

            var r = RulesViolationUtility.GetNbViolationByRule(s, explorer, new List<int> { Bc, 60016 }, -1);
            Assert.AreEqual("DOM", explorer.LastDomain);
            Assert.AreEqual(5, explorer.LastSnapshotId);
            Assert.AreEqual(2, r.Count, "rules without any result are skipped");
            Assert.AreEqual("Rule A", r[0].Rule.Name, "sorted by name");
            Assert.AreEqual(5, r[0].TotalFailed);
            Assert.AreEqual(50, r[0].TotalChecks);
            Assert.AreEqual(0.9, r[0].Compliance);
            Assert.AreEqual("TC name", r[0].TechnicalCriteriaName);
            Assert.IsTrue(r[0].Rule.Critical);
            Assert.AreEqual(8, r[0].Rule.CompoundedWeight);

            Assert.AreEqual(10, r[1].Rule.CompoundedWeight, "weights are summed over the criteria");
            Assert.IsTrue(r[1].Rule.Critical, "critical if critical for at least one criteria");

            Assert.AreEqual(1, RulesViolationUtility.GetNbViolationByRule(s, explorer, new List<int> { Bc, 60016 }, 1).Count);
        }

        [TestMethod]
        public void TestGetNbViolationByRuleWithoutTechnicalCriteria()
        {
            Assert.IsNull(RulesViolationUtility.GetNbViolationByRule(null, new FakeRuleExplorer(), new List<int> { Bc }, 5));
            Assert.IsNull(RulesViolationUtility.GetNbViolationByRule(new Snapshot(), new FakeRuleExplorer(), new List<int> { Bc }, 5));
        }

        #endregion
    }

}
