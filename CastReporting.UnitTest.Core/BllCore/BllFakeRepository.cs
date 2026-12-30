using CastReporting.Domain;
using CastReporting.Repositories;
using CastReporting.Repositories.Interfaces;
using System;
using System.Collections.Generic;

namespace CastReporting.UnitTest.BllCore
{
    /// <summary>
    /// Hand-made fake of ICastRepsitory. It derives from CastRepository so that it can be put in the
    /// BaseBLL repository cache, and re-implements the whole interface with scripted handlers.
    /// </summary>
    internal sealed class BllFakeRepository : CastRepository, ICastRepsitory
    {
        public readonly Dictionary<string, Func<object[], object>> Handlers = new Dictionary<string, Func<object[], object>>();
        public readonly List<KeyValuePair<string, object[]>> Calls = new List<KeyValuePair<string, object[]>>();

        public BllFakeRepository(WSConnection connection) : base(connection, null) { }

        /// <summary>Script a method result.</summary>
        public BllFakeRepository On(string method, Func<object[], object> handler)
        {
            Handlers[method] = handler;
            return this;
        }

        public BllFakeRepository Returns(string method, object value)
        {
            return On(method, a => value);
        }

        public BllFakeRepository Throws(string method, Exception ex)
        {
            return On(method, a => { throw ex; });
        }

        public int CountOf(string method)
        {
            int n = 0;
            foreach (var c in Calls) if (c.Key == method) n++;
            return n;
        }

        private T Call<T>(string name, params object[] args)
        {
            lock (Calls) Calls.Add(new KeyValuePair<string, object[]>(name, args));
            Func<object[], object> h;
            if (Handlers.TryGetValue(name, out h)) return (T)h(args);
            return default(T);
        }

        bool ICastRepsitory.IsServiceValid() { return Call<bool>("IsServiceValid"); }
        string ICastRepsitory.GetServerVersion() { return Call<string>("GetServerVersion"); }
        IEnumerable<CastDomain> ICastRepsitory.GetDomains() { return Call<IEnumerable<CastDomain>>("GetDomains"); }
        IEnumerable<Application> ICastRepsitory.GetApplicationsByDomain(string domainHRef) { return Call<IEnumerable<Application>>("GetApplicationsByDomain", domainHRef); }
        Application ICastRepsitory.GetApplication(string hRef) { return Call<Application>("GetApplication", hRef); }
        IEnumerable<Snapshot> ICastRepsitory.GetSnapshotsByApplication(string applicationHRef) { return Call<IEnumerable<Snapshot>>("GetSnapshotsByApplication", applicationHRef); }
        IEnumerable<Domain.System> ICastRepsitory.GetSystemsByApplication(string applicationHRef) { return Call<IEnumerable<Domain.System>>("GetSystemsByApplication", applicationHRef); }
        Snapshot ICastRepsitory.GetSnapshot(string hRef) { return Call<Snapshot>("GetSnapshot", hRef); }
        IEnumerable<Module> ICastRepsitory.GetModules(string hRef) { return Call<IEnumerable<Module>>("GetModules", hRef); }
        Module ICastRepsitory.GetModule(string hRef) { return Call<Module>("GetModule", hRef); }
        IEnumerable<Result> ICastRepsitory.GetResultsQualityIndicators(string hRef, string qiParam, string snapshotsParam, string modulesParam, string technologiesParam) { return Call<IEnumerable<Result>>("GetResultsQualityIndicators", hRef, qiParam, snapshotsParam, modulesParam, technologiesParam); }
        IEnumerable<Result> ICastRepsitory.GetResultsQualityStandardsRules(string hRef, string stgTagParam, string modulesParam, string technologiesParam, bool evolutionSummary) { return Call<IEnumerable<Result>>("GetResultsQualityStandardsRules", hRef, stgTagParam, modulesParam, technologiesParam, evolutionSummary); }
        IEnumerable<Result> ICastRepsitory.GetResultsQualityStandardsTags(string hRef, string stgTagParam) { return Call<IEnumerable<Result>>("GetResultsQualityStandardsTags", hRef, stgTagParam); }
        IEnumerable<StandardTag> ICastRepsitory.GetQualityStandardsTagsDoc(string hRef) { return Call<IEnumerable<StandardTag>>("GetQualityStandardsTagsDoc", hRef); }
        IEnumerable<StandardTag> ICastRepsitory.GetQualityStandardsTagsApplicabilityByCategory(string domain, string category) { return Call<IEnumerable<StandardTag>>("GetQualityStandardsTagsApplicabilityByCategory", domain, category); }
        IEnumerable<Result> ICastRepsitory.GetResultsSizingMeasures(string hRef, string param, string snapshotsParam, string technologiesParam, string moduleParam) { return Call<IEnumerable<Result>>("GetResultsSizingMeasures", hRef, param, snapshotsParam, technologiesParam, moduleParam); }
        IEnumerable<Result> ICastRepsitory.GetResultsBackgroundFacts(string hRef, string param, string snapshotsParam, string technologiesParam, string moduleParam) { return Call<IEnumerable<Result>>("GetResultsBackgroundFacts", hRef, param, snapshotsParam, technologiesParam, moduleParam); }
        IEnumerable<QIQualityRules> ICastRepsitory.GetConfQualityRulesBySnapshot(string domainHRef, long snapshotId) { return Call<IEnumerable<QIQualityRules>>("GetConfQualityRulesBySnapshot", domainHRef, snapshotId); }
        QIQualityRules ICastRepsitory.GetConfQualityRules(string href) { return Call<QIQualityRules>("GetConfQualityRules", href); }
        IEnumerable<QIBusinessCriteria> ICastRepsitory.GetConfBusinessCriteriaBySnapshot(string domainHRef, long snapshotId) { return Call<IEnumerable<QIBusinessCriteria>>("GetConfBusinessCriteriaBySnapshot", domainHRef, snapshotId); }
        QIBusinessCriteria ICastRepsitory.GetConfBusinessCriteria(string href) { return Call<QIBusinessCriteria>("GetConfBusinessCriteria", href); }
        IEnumerable<ActionPlan> ICastRepsitory.GetActionPlanBySnapshot(string snapshotHRef) { return Call<IEnumerable<ActionPlan>>("GetActionPlanBySnapshot", snapshotHRef); }
        IEnumerable<Result> ICastRepsitory.GetRulesViolations(string snapshotHRef, string criticity, string businessCriteria) { return Call<IEnumerable<Result>>("GetRulesViolations", snapshotHRef, criticity, businessCriteria); }
        IEnumerable<Violation> ICastRepsitory.GetRemovedViolations(string snapshotHRef, string businessCriteria, int count, string criticity) { return Call<IEnumerable<Violation>>("GetRemovedViolations", snapshotHRef, businessCriteria, count, criticity); }
        IEnumerable<Result> ICastRepsitory.GetComplexityIndicators(string snapshotHRef, string qualityDistribution) { return Call<IEnumerable<Result>>("GetComplexityIndicators", snapshotHRef, qualityDistribution); }
        RuleDescription ICastRepsitory.GetSpecificRule(string domain, string ruleId) { return Call<RuleDescription>("GetSpecificRule", domain, ruleId); }
        IEnumerable<RuleDetails> ICastRepsitory.GetRulesDetails(string domain, int businessCriteria, long snapshotId) { return Call<IEnumerable<RuleDetails>>("GetRulesDetails", domain, businessCriteria, snapshotId); }
        IEnumerable<Contributor> ICastRepsitory.GetCriteriaContributors(string domain, string technicalCriteria, long snapshotId) { return Call<IEnumerable<Contributor>>("GetCriteriaContributors", domain, technicalCriteria, snapshotId); }
        IEnumerable<Transaction> ICastRepsitory.GetTransactions(string snapshotHref, string businessCriteria, int count) { return Call<IEnumerable<Transaction>>("GetTransactions", snapshotHref, businessCriteria, count); }
        IEnumerable<CommonCategories> ICastRepsitory.GetCommonCategories() { return Call<IEnumerable<CommonCategories>>("GetCommonCategories"); }
        IEnumerable<CommonTaggedApplications> ICastRepsitory.GetCommonTaggedApplications() { return Call<IEnumerable<CommonTaggedApplications>>("GetCommonTaggedApplications"); }
        IEnumerable<IfpugFunction> ICastRepsitory.GetIfpugFunctions(string snapshotHref, int count) { return Call<IEnumerable<IfpugFunction>>("GetIfpugFunctions", snapshotHref, count); }
        IEnumerable<IfpugFunction> ICastRepsitory.GetIfpugFunctionsEvolutions(string snapshotHref, int count) { return Call<IEnumerable<IfpugFunction>>("GetIfpugFunctionsEvolutions", snapshotHref, count); }
        IEnumerable<MetricTopArtifact> ICastRepsitory.GetMetricTopArtefact(string snapshotHref, string ruleId, int count) { return Call<IEnumerable<MetricTopArtifact>>("GetMetricTopArtefact", snapshotHref, ruleId, count); }
        TypedComponent ICastRepsitory.GetTypedComponent(string domainHRef, string componentId, string snapshotId) { return Call<TypedComponent>("GetTypedComponent", domainHRef, componentId, snapshotId); }
        IEnumerable<Component> ICastRepsitory.GetComponents(string snapshotHref, string businessCriteria, int count) { return Call<IEnumerable<Component>>("GetComponents", snapshotHref, businessCriteria, count); }
        IEnumerable<Component> ICastRepsitory.GetComponentsByModule(string domainId, int moduleId, int snapshotId, string businessCriteria, int count) { return Call<IEnumerable<Component>>("GetComponentsByModule", domainId, moduleId, snapshotId, businessCriteria, count); }
        IEnumerable<Violation> ICastRepsitory.GetViolationsListIDbyBC(string snapshotHref, string ruleId, string bcId, int count, string technos) { return Call<IEnumerable<Violation>>("GetViolationsListIDbyBC", snapshotHref, ruleId, bcId, count, technos); }
        IEnumerable<Violation> ICastRepsitory.GetViolationsInActionPlan(string snapshotHref, int count) { return Call<IEnumerable<Violation>>("GetViolationsInActionPlan", snapshotHref, count); }
        AssociatedValue ICastRepsitory.GetAssociatedValue(string domainHRef, string snapshotId, string objectId, string metricId) { return Call<AssociatedValue>("GetAssociatedValue", domainHRef, snapshotId, objectId, metricId); }
        AssociatedValuePath ICastRepsitory.GetAssociatedValuePath(string domainHRef, string snapshotId, string objectId, string metricId) { return Call<AssociatedValuePath>("GetAssociatedValuePath", domainHRef, snapshotId, objectId, metricId); }
        AssociatedValueGroup ICastRepsitory.GetAssociatedValueGroup(string domainHRef, string snapshotId, string objectId, string metricId) { return Call<AssociatedValueGroup>("GetAssociatedValueGroup", domainHRef, snapshotId, objectId, metricId); }
        AssociatedValueObject ICastRepsitory.GetAssociatedValueObject(string domainHRef, string snapshotId, string objectId, string metricId) { return Call<AssociatedValueObject>("GetAssociatedValueObject", domainHRef, snapshotId, objectId, metricId); }
        IEnumerable<CodeFragment> ICastRepsitory.GetSourceCode(string domainHRef, string snapshotId, string objectId) { return Call<IEnumerable<CodeFragment>>("GetSourceCode", domainHRef, snapshotId, objectId); }
        List<string> ICastRepsitory.GetFileContent(string domainHRef, string siteId, string fileId, int startLine, int endLine) { return Call<List<string>>("GetFileContent", domainHRef, siteId, fileId, startLine, endLine); }
        IEnumerable<ComponentWithProperties> ICastRepsitory.GetComponentsWithProperties(string snapshothref, int bcId, string prop1, string prop2, string order1, string order2, int count) { return Call<IEnumerable<ComponentWithProperties>>("GetComponentsWithProperties", snapshothref, bcId, prop1, prop2, order1, order2, count); }
        IEnumerable<OmgFunction> ICastRepsitory.GetOmgFunctionsEvolutions(string snapshotHref, int count) { return Call<IEnumerable<OmgFunction>>("GetOmgFunctionsEvolutions", snapshotHref, count); }
        IEnumerable<OmgFunctionTechnical> ICastRepsitory.GetOmgFunctionsTechnical(string snapshotHref, int count) { return Call<IEnumerable<OmgFunctionTechnical>>("GetOmgFunctionsTechnical", snapshotHref, count); }
        IEnumerable<DeltaComponent> ICastRepsitory.GetDeltaComponents(string levelHRef, string snapshotId, string previousSnapshotId, string status, string technology) { return Call<IEnumerable<DeltaComponent>>("GetDeltaComponents", levelHRef, snapshotId, previousSnapshotId, status, technology); }
        IEnumerable<Result> ICastRepsitory.GetOmgTechnicalDebtDetails(string hRef, string indexId, string snapshotId) { return Call<IEnumerable<Result>>("GetOmgTechnicalDebtDetails", hRef, indexId, snapshotId); }
    }
}
