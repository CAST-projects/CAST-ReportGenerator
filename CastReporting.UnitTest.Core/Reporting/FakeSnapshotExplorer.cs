using CastReporting.Domain;
using CastReporting.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.UnitTest.Reporting
{
    /// <summary>
    /// Minimal ISnapshotExplorer for the tests of the violation bookmarks helpers: only the members used by these helpers are configurable.
    /// </summary>
    internal class FakeSnapshotExplorer : ISnapshotExplorer
    {
        public TypedComponent TypedComponent = new TypedComponent { Type = new ObjectType { Label = "Java Class" } };
        public AssociatedValue AssociatedValue;
        public AssociatedValuePath AssociatedValuePath;
        public AssociatedValueGroup AssociatedValueGroup;
        public AssociatedValueObject AssociatedValueObject;
        public List<Tuple<string, int, int>> FilePaths = new List<Tuple<string, int, int>>();
        public List<Tuple<string, Dictionary<int, string>>> SourceCode;
        public Dictionary<int, string> BookmarkCode;
        public string LastMetricId;
        public List<string> StandardRules;
        public List<Result> BackgroundFacts = new List<Result>();

        public List<List<Violation>> GetViolationsListsIDbyBC(string snapshotHref, IList<string> ruleIds, string bcId, int count, string technos)
        {
            return ruleIds.Select(ruleId => GetViolationsListIDbyBC(snapshotHref, ruleId, bcId, count, technos)?.ToList()).ToList();
        }

        public void PrefetchViolationsBookmarks(string domainId, string typedSnapshotId, string snapshotId, IEnumerable<Tuple<string, string>> componentsAndMetrics, bool withCodeLines) { }

        public void PrefetchViolationsData(string domainId, string typedSnapshotId, string snapshotId, IEnumerable<Tuple<string, string>> componentsAndMetrics) { }

        public AssociatedValue GetAssociatedValue(string domainId, string componentId, string snapshotId, string metricId)
        {
            LastMetricId = metricId;
            return AssociatedValue;
        }
        public AssociatedValuePath GetAssociatedValuePath(string domainId, string componentId, string snapshotId, string metricId) { return AssociatedValuePath; }
        public AssociatedValueGroup GetAssociatedValueGroup(string domainId, string componentId, string snapshotId, string metricId) { return AssociatedValueGroup; }
        public AssociatedValueObject GetAssociatedValueObject(string domainId, string componentId, string snapshotId, string metricId) { return AssociatedValueObject; }
        public List<Tuple<string, Dictionary<int, string>>> GetSourceCode(string domainId, string componentId, string snapshotId, int offset, bool withCodeLines) { return SourceCode; }
        public Dictionary<int, string> GetSourceCodeBookmark(string domainId, CodeBookmark bookmark, int offset) { return BookmarkCode; }
        public TypedComponent GetTypedComponent(string domainId, string componentId, string snapshotId) { return TypedComponent; }
        public List<Tuple<string, int, int>> GetComponentFilePath(string domainId, string componentId, string snapshotId) { return FilePaths; }

        public IEnumerable<Transaction> GetTransactions(string snapshotHref, string businessCriteria, int count) { throw new NotImplementedException(); }
        public IEnumerable<IfpugFunction> GetIfpugFunctions(string snapshotHref, int count) { throw new NotImplementedException(); }
        public IEnumerable<IfpugFunction> GetIfpugFunctionsEvolutions(string snapshotHref, int count) { throw new NotImplementedException(); }
        public IEnumerable<OmgFunction> GetOmgFunctionsEvolutions(string snapshotHref, int count) { throw new NotImplementedException(); }
        public IEnumerable<OmgFunctionTechnical> GetOmgFunctionsTechnical(string snapshotHref, int count) { throw new NotImplementedException(); }
        public IEnumerable<CommonCategories> GetCommonCategories(WSConnection connection) { throw new NotImplementedException(); }
        public IEnumerable<Result> GetBackgroundFacts(string snapshotHref, string backgroundFacts) { throw new NotImplementedException(); }
        public IEnumerable<Result> GetBackgroundFacts(string snapshotHref, string backgroundFacts, bool modules, bool technologies) { return BackgroundFacts; }
        public IEnumerable<Result> GetSizingMeasureResults(string snapshotHref, string sizingMeasure) { throw new NotImplementedException(); }
        public IEnumerable<Result> GetQualityIndicatorResults(string snapshotHref, string qualityIndicator) { throw new NotImplementedException(); }
        public IEnumerable<Result> GetQualityStandardsRulesResults(string snapshotHref, string standardTag, bool evolutionSummary) { throw new NotImplementedException(); }
        public IEnumerable<Result> GetQualityStandardsTagsResults(string snapshotHref, string standardTag) { throw new NotImplementedException(); }
        public List<string> GetQualityStandardsRulesList(string snapshotHref, string standardTag) { return StandardRules; }
        public IEnumerable<MetricTopArtifact> GetMetricTopArtefact(string snapshotHref, string ruleId, int count) { throw new NotImplementedException(); }
        public IEnumerable<Violation> GetViolationsListIDbyBC(string snapshotHref, string ruleId, string bcId, int count, string technos) { throw new NotImplementedException(); }
        public IEnumerable<Violation> GetRemovedViolationsbyBC(string snapshotHref, string bcId, int count, string criticity) { throw new NotImplementedException(); }
        public IEnumerable<Violation> GetViolationsInActionPlan(string snapshotHref, int count) { throw new NotImplementedException(); }
        public IEnumerable<Component> GetComponents(string snapshotHref, string businessCriteria, int count) { throw new NotImplementedException(); }
        public IEnumerable<Component> GetComponentsByModule(string domainId, int moduleId, int snapshotId, string businessCriteria, int count) { throw new NotImplementedException(); }
        public IEnumerable<ComponentWithProperties> GetComponentsByProperties(string snapshotHref, int businessCriteria, string prop1, string prop2, string order1, string order2, int count) { throw new NotImplementedException(); }
        public IEnumerable<Result> GetOmgTechnicalDebtDetailsForSnapshots(string appHRef, int indexId, string snapshotIds) { throw new NotImplementedException(); }
        public void Dispose() { }
    }
}
