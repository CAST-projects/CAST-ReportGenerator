using CastReporting.Domain;
using CastReporting.Domain.Interfaces;
using CastReporting.Reporting.ReportingModel;
using System;
using System.Collections.Generic;
using System.Linq;
using Module = CastReporting.Domain.Module;

namespace CastReporting.UnitTest.Blocks
{
    /// <summary>
    /// Configurable ISnapshotExplorer: everything returns empty/default data unless a delegate or a list is set.
    /// </summary>
    internal class BlkExplorer : ISnapshotExplorer
    {
        public List<Transaction> Transactions = new List<Transaction>();
        public List<IfpugFunction> IfpugFunctions = new List<IfpugFunction>();
        public List<IfpugFunction> IfpugFunctionsEvolutions = new List<IfpugFunction>();
        public List<OmgFunction> OmgFunctionsEvolutions = new List<OmgFunction>();
        public List<OmgFunctionTechnical> OmgFunctionsTechnical = new List<OmgFunctionTechnical>();
        public List<CommonCategories> CommonCategories = new List<CommonCategories>();
        public Func<string, string, bool, bool, IEnumerable<Result>> BackgroundFactsFunc = (h, id, m, t) => new List<Result>();
        public Func<string, string, IEnumerable<Result>> BackgroundFactsSimpleFunc = (h, id) => new List<Result>();
        public Func<string, string, IEnumerable<Result>> SizingFunc = (h, id) => new List<Result>();
        public Func<string, string, IEnumerable<Result>> QualityIndicatorFunc = (h, id) => new List<Result>();
        public Func<string, string, bool, IEnumerable<Result>> StandardsRulesResultsFunc = (h, t, e) => new List<Result>();
        public Func<string, string, IEnumerable<Result>> StandardsTagsResultsFunc = (h, t) => new List<Result>();
        public Func<string, string, List<string>> StandardsRulesListFunc = (h, t) => new List<string>();
        public List<MetricTopArtifact> MetricTopArtefacts = new List<MetricTopArtifact>();
        public List<Violation> Violations = new List<Violation>();
        public List<Violation> RemovedViolations = new List<Violation>();
        public List<Violation> ViolationsInActionPlan = new List<Violation>();
        public List<Component> Components = new List<Component>();
        public List<Component> ComponentsByModule = new List<Component>();
        public List<ComponentWithProperties> ComponentsByProperties = new List<ComponentWithProperties>();
        public AssociatedValue AssociatedValue;
        public AssociatedValuePath AssociatedValuePath;
        public AssociatedValueGroup AssociatedValueGroup;
        public AssociatedValueObject AssociatedValueObject;
        public List<Tuple<string, Dictionary<int, string>>> SourceCode = new List<Tuple<string, Dictionary<int, string>>>();
        public Dictionary<int, string> BookmarkCode = new Dictionary<int, string>();
        public TypedComponent TypedComponent = new TypedComponent { Type = new ObjectType { Label = "Java Class", Name = "JavaClass" } };
        public List<Tuple<string, int, int>> FilePaths = new List<Tuple<string, int, int>>();
        public Func<string, int, string, IEnumerable<Result>> OmgDetailsFunc = (h, i, s) => new List<Result>();

        public IEnumerable<Transaction> GetTransactions(string snapshotHref, string businessCriteria, int count) { return Transactions; }
        public Func<string, int, IEnumerable<IfpugFunction>> IfpugFunc;
        public Func<string, int, IEnumerable<OmgFunction>> OmgEvolFunc;
        public IEnumerable<IfpugFunction> GetIfpugFunctions(string snapshotHref, int count) { return IfpugFunc != null ? IfpugFunc(snapshotHref, count) : IfpugFunctions; }
        public IEnumerable<IfpugFunction> GetIfpugFunctionsEvolutions(string snapshotHref, int count) { return IfpugFunctionsEvolutions; }
        public IEnumerable<OmgFunction> GetOmgFunctionsEvolutions(string snapshotHref, int count) { return OmgEvolFunc != null ? OmgEvolFunc(snapshotHref, count) : OmgFunctionsEvolutions; }
        public IEnumerable<OmgFunctionTechnical> GetOmgFunctionsTechnical(string snapshotHref, int count) { return OmgFunctionsTechnical; }
        public IEnumerable<CommonCategories> GetCommonCategories(WSConnection connection) { return CommonCategories; }
        public IEnumerable<Result> GetBackgroundFacts(string snapshotHref, string backgroundFacts) { return BackgroundFactsSimpleFunc(snapshotHref, backgroundFacts); }
        public IEnumerable<Result> GetBackgroundFacts(string snapshotHref, string backgroundFacts, bool modules, bool technologies) { return BackgroundFactsFunc(snapshotHref, backgroundFacts, modules, technologies); }
        public IEnumerable<Result> GetSizingMeasureResults(string snapshotHref, string sizingMeasure) { return SizingFunc(snapshotHref, sizingMeasure); }
        public IEnumerable<Result> GetQualityIndicatorResults(string snapshotHref, string qualityIndicator) { return QualityIndicatorFunc(snapshotHref, qualityIndicator); }
        public IEnumerable<Result> GetQualityStandardsRulesResults(string snapshotHref, string standardTag, bool evolutionSummary) { return StandardsRulesResultsFunc(snapshotHref, standardTag, evolutionSummary); }
        public IEnumerable<Result> GetQualityStandardsTagsResults(string snapshotHref, string standardTag) { return StandardsTagsResultsFunc(snapshotHref, standardTag); }
        public List<string> GetQualityStandardsRulesList(string snapshotHref, string standardTag) { return StandardsRulesListFunc(snapshotHref, standardTag); }
        public IEnumerable<MetricTopArtifact> GetMetricTopArtefact(string snapshotHref, string ruleId, int count) { return MetricTopArtefacts; }
        public IEnumerable<Violation> GetViolationsListIDbyBC(string snapshotHref, string ruleId, string bcId, int count, string technos) { return Violations; }
        public IEnumerable<Violation> GetRemovedViolationsbyBC(string snapshotHref, string bcId, int count, string criticity) { return RemovedViolations; }
        public IEnumerable<Violation> GetViolationsInActionPlan(string snapshotHref, int count) { return ViolationsInActionPlan; }
        public IEnumerable<Component> GetComponents(string snapshotHref, string businessCriteria, int count) { return Components; }
        public IEnumerable<Component> GetComponentsByModule(string domainId, int moduleId, int snapshotId, string businessCriteria, int count) { return ComponentsByModule; }
        public IEnumerable<ComponentWithProperties> GetComponentsByProperties(string snapshotHref, int businessCriteria, string prop1, string prop2, string order1, string order2, int count) { return ComponentsByProperties; }
        public List<List<Violation>> GetViolationsListsIDbyBC(string snapshotHref, IList<string> ruleIds, string bcId, int count, string technos)
        {
            return ruleIds.Select(ruleId => GetViolationsListIDbyBC(snapshotHref, ruleId, bcId, count, technos)?.ToList()).ToList();
        }

        public void PrefetchViolationsBookmarks(string domainId, string typedSnapshotId, string snapshotId, IEnumerable<Tuple<string, string>> componentsAndMetrics, bool withCodeLines) { }

        public void PrefetchViolationsData(string domainId, string typedSnapshotId, string snapshotId, IEnumerable<Tuple<string, string>> componentsAndMetrics) { }

        public AssociatedValue GetAssociatedValue(string domainId, string componentId, string snapshotId, string metricId) { return AssociatedValue; }
        public AssociatedValuePath GetAssociatedValuePath(string domainId, string componentId, string snapshotId, string metricId) { return AssociatedValuePath; }
        public AssociatedValueGroup GetAssociatedValueGroup(string domainId, string componentId, string snapshotId, string metricId) { return AssociatedValueGroup; }
        public AssociatedValueObject GetAssociatedValueObject(string domainId, string componentId, string snapshotId, string metricId) { return AssociatedValueObject; }
        public List<Tuple<string, Dictionary<int, string>>> GetSourceCode(string domainId, string componentId, string snapshotId, int offset, bool withCodeLines) { return SourceCode; }
        public Dictionary<int, string> GetSourceCodeBookmark(string domainId, CodeBookmark bookmark, int offset) { return BookmarkCode; }
        public TypedComponent GetTypedComponent(string domainId, string componentId, string snapshotId) { return TypedComponent; }
        public List<Tuple<string, int, int>> GetComponentFilePath(string domainId, string componentId, string snapshotId) { return FilePaths; }
        public IEnumerable<Result> GetOmgTechnicalDebtDetailsForSnapshots(string appHRef, int indexId, string snapshotIds) { return OmgDetailsFunc(appHRef, indexId, snapshotIds); }
        public void Dispose() { }
    }

    /// <summary>
    /// Configurable IRuleExplorer returning empty data unless set.
    /// </summary>
    internal class BlkRules : IRuleExplorer
    {
        public Func<string, string, RuleDescription> SpecificRuleFunc = (d, id) => new RuleDescription { Key = id, Name = "Rule " + id, Description = "Description " + id, Rationale = "Rationale", Remediation = "Remediation", Reference = "Ref", Output = "Output", Total = "Total", Sample = "Sample", RemediationSample = "RSample", AssociatedValueName = "Assoc" };
        public Func<string, string, IEnumerable<StandardTag>> TagsByCategoryFunc = (d, c) => new List<StandardTag>();
        public Func<string, string, IEnumerable<Result>> RulesViolationsFunc = (h, id) => new List<Result>();
        public Func<string, int, long, IEnumerable<RuleDetails>> RulesDetailsFunc = (d, bc, s) => new List<RuleDetails>();
        public Func<string, string, long, IEnumerable<Contributor>> ContributorsFunc = (d, tc, s) => new List<Contributor>();
        public Func<string, string, string, string, string, IEnumerable<DeltaComponent>> DeltaFunc = (h, st, c, p, t) => new List<DeltaComponent>();

        public void PrefetchRules(string domain, IEnumerable<string> ruleIds) { }
        public void PrefetchCriteriaContributors(string domain, IEnumerable<string> criteriaIds, long snapshotId) { }

        public RuleDescription GetSpecificRule(string domain, string ruleId) { return SpecificRuleFunc(domain, ruleId); }
        public IEnumerable<StandardTag> GetQualityStandardTagsApplicabilityByCategory(string domain, string category) { return TagsByCategoryFunc(domain, category); }
        public IEnumerable<Result> GetRulesViolations(string snapshotHRef, string ruleId) { return RulesViolationsFunc(snapshotHRef, ruleId); }
        public IEnumerable<RuleDetails> GetRulesDetails(string domain, int businessCriteria, long snapshotId) { return RulesDetailsFunc(domain, businessCriteria, snapshotId); }
        public IEnumerable<Contributor> GetCriteriaContributors(string domain, string technicalCriteria, long snapshotHRef) { return ContributorsFunc(domain, technicalCriteria, snapshotHRef); }
        public IEnumerable<DeltaComponent> GetDeltaComponents(string href, string status, string currentSnapshotId, string previousSnapshotId, string technology) { return DeltaFunc(href, status, currentSnapshotId, previousSnapshotId, technology); }
        public void Dispose() { }
    }

    /// <summary>
    /// Synthetic domain data builders: a snapshot has 2 modules (M1/M2), 2 technologies (Java/SQL) and results at the
    /// application, module, technology and module+technology levels for a few metrics (all numbers derive from a seed).
    /// </summary>
    internal static class BlkData
    {
        public const int Tqi = 60017;
        public const int Efficiency = 60014;
        public const int Robustness = 60013;
        public const int TcId = 61001;
        public const int QrId = 7424;
        public const int Loc = 10151;
        public const int Afp = 10202;

        public static readonly string[] Technos = { "Java", "SQL" };

        public static Module Mod(int id)
        {
            return new Module { Name = "M" + id, Href = "AED/modules/" + id, Technologies = Technos };
        }

        /// <summary>DetailResult with every kind of figure filled from the seed.</summary>
        public static ResultDetail Dr(double seed)
        {
            return new ResultDetail
            {
                Grade = 1 + seed % 3,
                Value = Math.Round(seed * 100),
                Score = (seed % 10) / 10.0,
                ViolationRatio = new ViolationRatio { TotalChecks = (int)(seed * 50), FailedChecks = (int)(seed * 10), SuccessfulChecks = (int)(seed * 40), Ratio = 0.8 },
                EvolutionSummary = new EvolutionSummary
                {
                    TotalViolations = (int)(seed * 10), AddedViolations = (int)seed, RemovedViolations = (int)seed / 2,
                    TotalCriticalViolations = (int)(seed * 5), AddedCriticalViolations = (int)seed / 2, RemovedCriticalViolations = (int)seed / 4,
                    ViolationsInNewAndModifiedCode = 1, CriticalViolationsInNewAndModifiedCode = 1
                },
                OmgTechnicalDebt = new OmgTechnicalDebt { Total = (long)(seed * 960), Added = (long)(seed * 480), Removed = (long)(seed * 240), NumberOccurrences = 3 }
            };
        }

        public static ApplicationResult Ar(string type, int key, string name, double seed, bool critical = false)
        {
            var modules = new[] { 1, 2 };
            return new ApplicationResult
            {
                Type = type,
                Reference = new ResultReference { Key = key, Name = name, ShortName = name, HRef = "AED/quality-indicators/" + key + "/snapshots/1", Critical = critical ? "true" : "false" },
                DetailResult = Dr(seed),
                TechnologyResult = Technos.Select((t, i) => new TechnologyResult { Technology = t, DetailResult = Dr(seed + i + 1) }).ToArray(),
                ModulesResult = modules.Select(m => new ModuleResult
                {
                    Module = Mod(m),
                    DetailResult = Dr(seed + m),
                    TechnologyResults = Technos.Select((t, i) => new TechnologyResult { Technology = t, DetailResult = Dr(seed + m + i + 1) }).ToArray()
                }).ToArray()
            };
        }

        public static Snapshot Snap(int id, string name, string version, double seed, double? time = null)
        {
            var s = new Snapshot
            {
                Href = "AED/applications/3/snapshots/" + id,
                Name = name,
                Annotation = new Annotation { Name = name, Version = version, Date = new CastDate { Time = time ?? (1484953200000 + id * 86400000.0) } },
                Modules = new List<Module> { Mod(1), Mod(2) },
                Technologies = Technos,
                BusinessCriteriaResults = new List<ApplicationResult>
                {
                    Ar("business-criteria", Tqi, "Total Quality Index", seed),
                    Ar("business-criteria", Efficiency, "Efficiency", seed + 1),
                    Ar("business-criteria", Robustness, "Robustness", seed + 2)
                },
                TechnicalCriteriaResults = new List<ApplicationResult> { Ar("technical-criteria", TcId, "Programming Practices", seed + 3) },
                QualityRulesResults = new List<ApplicationResult> { Ar("quality-rules", QrId, "Avoid using SQL queries inside a loop", seed + 4) },
                SizingMeasuresResults = new List<ApplicationResult>
                {
                    Ar("technical-size-measures", Loc, "Number of Code Lines", seed + 5),
                    Ar("functional-weight-measures", Afp, "Automated Function Points", seed + 6)
                },
                CostComplexityResults = new List<ApplicationResult>(),
                ActionsPlan = new List<ActionPlan>()
            };
            return s;
        }

        /// <summary>ReportData with a current snapshot (seed 10) and optionally a previous one (seed 6), one application and the fake explorers.</summary>
        public static ReportData Rd(bool withPrevious = true, BlkExplorer explorer = null, BlkRules rules = null)
        {
            var rd = new ReportData
            {
                Parameter = new ReportingParameter(),
                CurrencySymbol = "$",
                ServerVersion = "2.3.1-80",
                SnapshotExplorer = explorer ?? new BlkExplorer(),
                RuleExplorer = rules ?? new BlkRules()
            };
            rd.CurrentSnapshot = Snap(6, "Snap6", "V6", 10);
            var snaps = new List<Snapshot> { rd.CurrentSnapshot };
            if (withPrevious)
            {
                rd.PreviousSnapshot = Snap(3, "Snap3", "V3", 6);
                snaps.Add(rd.PreviousSnapshot);
            }
            rd.Application = new Application { Name = "App", Href = "AED/applications/3", AdgDatabase = "central", DomainType = "ADG", Snapshots = snaps, Technologies = Technos };
            rd.Applications = new[] { rd.Application };
            rd.Snapshots = snaps.ToArray();
            return rd;
        }

        public static Dictionary<string, string> Opts(params string[] kv)
        {
            var d = new Dictionary<string, string>();
            for (int i = 0; i < kv.Length; i += 2) d[kv[i]] = kv[i + 1];
            return d;
        }
    }
}

namespace CastReporting.UnitTest.Blocks
{
    /// <summary>Report data enriched with standards (BC "CISQ" with sub BCs, TCs, rules) and the matching rule/snapshot explorers.</summary>
    internal static class BlkStd
    {
        public static List<Contributor> Contribs(params int[] keys)
        {
            return keys.Select(k => new Contributor { Key = k, Name = "C" + k, Href = "AED/c/" + k }).ToList();
        }

        /// <summary>Adds the business criteria missing from the base snapshot (every BC of the Constants.BusinessCriteria enumeration).</summary>
        public static void AllBcs(Snapshot s, double seed)
        {
            var bcs = s.BusinessCriteriaResults.ToList();
            foreach (var key in new[] { 60011, 60012, 60015, 60016, 66031, 66032, 66033 })
            {
                if (bcs.Any(_ => _.Reference.Key == key)) continue;
                bcs.Add(BlkData.Ar("business-criteria", key, "BC" + key, seed + key % 7));
            }
            s.BusinessCriteriaResults = bcs;
        }

        public static void Enrich(Snapshot s, double seed)
        {
            var bcs = s.BusinessCriteriaResults.ToList();
            bcs.Add(BlkData.Ar("business-criteria", 1062100, "CISQ", seed + 1));
            bcs.Last().Reference.ShortName = "CISQ";
            bcs.Add(BlkData.Ar("business-criteria", 1062101, "CISQ-Security", seed + 2));
            bcs.Last().Reference.ShortName = "CISQ-Security";
            bcs.Add(BlkData.Ar("business-criteria", 1062102, "CISQ-Reliability", seed + 3));
            bcs.Last().Reference.ShortName = "CISQ-Reliability";
            bcs.Add(BlkData.Ar("business-criteria", 1062200, "Quality-Index", seed + 4));
            bcs.Last().Reference.ShortName = "Quality";
            s.BusinessCriteriaResults = bcs;
            var tcs = s.TechnicalCriteriaResults.ToList();
            tcs.Add(BlkData.Ar("technical-criteria", 61002, "Secure Coding", seed + 5));
            tcs.Add(BlkData.Ar("technical-criteria", 61003, "No violation TC", 0));
            s.TechnicalCriteriaResults = tcs;
            var qrs = s.QualityRulesResults.ToList();
            qrs.Add(BlkData.Ar("quality-rules", 7425, "Rule 7425", seed + 6));
            qrs.Add(BlkData.Ar("quality-rules", 7426, "Rule 7426 without violation", 0));
            s.QualityRulesResults = qrs;
        }

        public static ReportData Rd(bool withPrevious = true, BlkExplorer explorer = null, BlkRules rules = null)
        {
            var expl = explorer ?? new BlkExplorer();
            var r = rules ?? new BlkRules();
            r.ContributorsFunc = (d, key, sid) =>
            {
                switch (key)
                {
                    case "60017": case "1062100": case "1062101": case "1062102": case "1062200": return Contribs(61001, 61002, 61003);
                    case "61001": return Contribs(7424, 7425, 7426);
                    case "61002": return Contribs(7425, 7424);
                    case "61003": return Contribs(7426);
                    default: return new List<Contributor>();
                }
            };
            Func<string, IEnumerable<Result>> tags = tag =>
            {
                switch (tag)
                {
                    case "CWE":
                        return new[] { new Result { ApplicationResults = new[] { BlkData.Ar("tags", 1001, "CWE-1", 4), BlkData.Ar("tags", 1002, "CWE-2", 0) } } };
                    case "CWE-1":
                        return new[] { new Result { ApplicationResults = new[] { BlkData.Ar("tags", 1011, "CWE-1a", 3), BlkData.Ar("tags", 1012, "CWE-1b", 0) } } };
                    default:
                        return new List<Result>();
                }
            };
            expl.StandardsTagsResultsFunc = (h, tag) => tags(tag);
            expl.StandardsRulesResultsFunc = (h, tag, evol) =>
            {
                if (tag == "CWE-1" || tag == "CWE-2")
                    return new[] { new Result { ApplicationResults = new[] { BlkData.Ar("quality-rules", 7424, "Avoid using SQL queries inside a loop", 4), BlkData.Ar("quality-rules", 7426, "Rule 7426 without violation", 0), BlkData.Ar("quality-rules", 7425, "Rule 7425", 2) } } };
                return new List<Result>();
            };
            var rd = BlkData.Rd(withPrevious, expl, r);
            Enrich(rd.CurrentSnapshot, 10);
            if (rd.PreviousSnapshot != null) Enrich(rd.PreviousSnapshot, 6);
            rd.Application.StandardTags = new[] { new StandardTag { Key = "CWE-1", Name = "Tag one" } };
            return rd;
        }
    }
}
