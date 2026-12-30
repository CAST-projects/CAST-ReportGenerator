using CastReporting.Domain;
using CastReporting.Domain.Interfaces;
using Cast.Util.Log;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.BLL
{
    public class RuleBLL : BaseBLL, IRuleExplorer
    {
        // Rule descriptions are requested by several blocks: keep them for the lifetime of this instance, i.e. one report generation.
        private readonly ConcurrentDictionary<string, RuleDescription> _rules = new ConcurrentDictionary<string, RuleDescription>();

        private readonly ConcurrentDictionary<string, IEnumerable<Contributor>> _contributors = new ConcurrentDictionary<string, IEnumerable<Contributor>>();

        public RuleBLL(WSConnection connection)
            : base(connection) { }


        /// <summary>
        /// 
        /// </summary>
        /// <param name="domain"></param>
        /// <param name="ruleId"></param>
        /// <returns></returns>
        public RuleDescription GetSpecificRule(string domain, string ruleId)
        {
            return GetCached(_rules, domain + "|" + ruleId, () => GetRepository().GetSpecificRule(domain, ruleId));
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="domain"></param>
        /// <param name="category"></param>
        /// <returns></returns>
        public IEnumerable<StandardTag> GetQualityStandardTagsApplicabilityByCategory(string domain, string category)
        {
            return GetRepository().GetQualityStandardsTagsApplicabilityByCategory(domain, category);
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="snapshotHRef"></param>
        /// <param name="ruleId"></param>
        /// <returns></returns>
        public IEnumerable<Result> GetRulesViolations(string snapshotHRef, string ruleId)
        {
            return GetRepository().GetRulesViolations(snapshotHRef, string.Empty, ruleId);
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="businessCriteria"></param>
        /// <param name="snapshotHRef"></param>
        /// <param name="domain"></param>
        /// <returns></returns>
        public IEnumerable<RuleDetails> GetRulesDetails(string domain, int businessCriteria, long snapshotHRef)
        {
            return GetRepository().GetRulesDetails(domain, businessCriteria, snapshotHRef);
        }

        public IEnumerable<Contributor> GetCriteriaContributors(string domain, string technicalCriteria, long snapshotHRef)
        {
            return GetCached(_contributors, domain + "|" + technicalCriteria + "|" + snapshotHRef,
                () => GetRepository().GetCriteriaContributors(domain, technicalCriteria, snapshotHRef));
        }

        /// <summary>
        /// Loads in parallel into the cache the descriptions of the rules. Whatever fails here is requested again by GetSpecificRule.
        /// </summary>
        public void PrefetchRules(string domain, IEnumerable<string> ruleIds)
        {
            Prefetch(ruleIds, ruleId => GetSpecificRule(domain, ruleId));
        }

        /// <summary>
        /// Loads in parallel into the cache the contributors of the criteria.
        /// </summary>
        public void PrefetchCriteriaContributors(string domain, IEnumerable<string> criteriaIds, long snapshotId)
        {
            Prefetch(criteriaIds, criteriaId => GetCriteriaContributors(domain, criteriaId, snapshotId));
        }

        private void Prefetch(IEnumerable<string> ids, Action<string> load)
        {
            GetRepository(); // create the repository before going parallel
            RunInParallel(ids.Distinct(), id =>
            {
                try
                {
                    load(id);
                }
                catch (Exception ex)
                {
                    LogHelper.LogInfo(ex.Message);
                }
            });
        }

        public IEnumerable<DeltaComponent> GetDeltaComponents(string href, string status, string currentSnapshotId, string previousSnapshotId, string technology)
        {
            return GetRepository().GetDeltaComponents(href, currentSnapshotId, previousSnapshotId, status, technology);
        }
    }
}
