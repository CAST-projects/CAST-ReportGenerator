/*
 *   Copyright (c) 2019 CAST
 *
 * Licensed under a custom license, Version 1.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License, accessible in the main project
 * source code: Empowerment.
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 *
 */

using Cast.Util.Log;
using Cast.Util.Version;
using CastReporting.Domain;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;

namespace CastReporting.BLL
{
    public class PortfolioSnapshotsBLL : BaseBLL
    {
        /// <summary>
        /// 
        /// </summary>
        protected Snapshot[] Snapshots;

        /// <summary>
        /// 
        /// </summary>
        /// <param name="connection"></param>
        /// <param name="snapshots"></param>
        public PortfolioSnapshotsBLL(WSConnection connection, Snapshot[] snapshots)
            : base(connection)
        {
            Snapshots = snapshots;
        }



        /// <summary>
        /// 
        /// </summary>
        public List<string> SetQualityIndicators()
        {
            const string qualityIndicators = "business-criteria,technical-criteria,quality-rules,quality-distributions,quality-measures";

            var castRepsitory = GetRepository(); // create the repository before going parallel
            List<string> _ignore_snaps = RunForEach(Snapshots, _ => _.Href, snap =>
            {
                try
                {
                    var qualityIndicatorsResults = castRepsitory.GetResultsQualityIndicators(snap.Href, qualityIndicators, string.Empty, "$all", "$all")
                        .Where(_ => _.ApplicationResults != null)
                        .SelectMany(_ => _.ApplicationResults)
                        .ToList();

                    snap.BusinessCriteriaResults = qualityIndicatorsResults.Where(_ => _.Type == "business-criteria").ToList();
                    snap.QualityDistributionsResults = qualityIndicatorsResults.Where(_ => _.Type == "quality-distributions").ToList();
                    snap.QualityMeasuresResults = qualityIndicatorsResults.Where(_ => _.Type == "quality-measures").ToList();
                    snap.QualityRulesResults = qualityIndicatorsResults.Where(_ => _.Type == "quality-rules").ToList();
                    snap.TechnicalCriteriaResults = qualityIndicatorsResults.Where(_ => _.Type == "technical-criteria").ToList();
                }
                catch (WebException)
                {
                    // the following steps iterate over these results: keep them empty instead of null
                    snap.BusinessCriteriaResults = snap.BusinessCriteriaResults ?? new List<ApplicationResult>();
                    snap.TechnicalCriteriaResults = snap.TechnicalCriteriaResults ?? new List<ApplicationResult>();
                    throw;
                }
            });

            IEnumerable<string> _ignore_setBusinessCriteriaCCRulesViolations = SetBusinessCriteriaCCRulesViolations();
            IEnumerable<string> _ignore_setBusinessCriteriaNCRulesViolations = SetBusinessCriteriaNCRulesViolations();
            IEnumerable<string> _ignore_setTechnicalCriteriaRulesViolations = SetTechnicalCriteriaRulesViolations();

            var _all = _ignore_snaps.Concat(_ignore_setBusinessCriteriaCCRulesViolations).Concat(_ignore_setBusinessCriteriaNCRulesViolations).Concat(_ignore_setTechnicalCriteriaRulesViolations).ToList();

            return _all;
        }


        /// <summary>
        /// 
        /// </summary>
        public List<string> SetModules()
        {
            var castRepsitory = GetRepository();
            return RunForEach(Snapshots, _ => _.Href, snap => snap.Modules = castRepsitory.GetModules(snap.Href));
        }

        /// <summary>
        /// 
        /// </summary>
        public List<string> SetSizingMeasure()
        {
            var castRepsitory = GetRepository();
            return RunForEach(Snapshots, _ => _.Href, snap =>
            {
                if (VersionUtil.IsAdgVersion82Compliant(snap.AdgVersion))
                {
                    const string strSizingMeasures = "technical-size-measures,run-time-statistics,technical-debt-statistics,functional-weight-measures,critical-violation-statistics,violation-statistics";
                    snap.SizingMeasuresResults = castRepsitory.GetResultsSizingMeasures(snap.Href, strSizingMeasures, string.Empty, "$all", "$all").SelectMany(_ => _.ApplicationResults);
                }
                else
                {
                    const string strSizingMeasureOld = "technical-size-measures,run-time-statistics,technical-debt-statistics,functional-weight-measures,critical-violation-statistics";
                    snap.SizingMeasuresResults = castRepsitory.GetResultsSizingMeasures(snap.Href, strSizingMeasureOld, string.Empty, "$all", "$all").SelectMany(_ => _.ApplicationResults);
                }
            });
        }


        /// <summary>
        /// 
        /// </summary>
        /// <remarks>A verifier s'il faut utiliser la conf</remarks>
        public List<string> SetConfigurationBusinessCriterias()
        {
            var castRepsitory = GetRepository();
            List<string> _ignoreSnaps = RunForEach(Snapshots, _ => _.Href,
                snap => snap.QIBusinessCriterias = castRepsitory.GetConfBusinessCriteriaBySnapshot(snap.DomainId, snap.Id));

            // then the detail of all the business criteria of all the snapshots at once
            var criterias = Snapshots
                .Where(snap => !_ignoreSnaps.Contains(snap.Href))
                .SelectMany(snap => snap.QIBusinessCriterias.Select((criteria, position) => new { snap, criteria.HRef, position }))
                .ToList();
            var details = new QIBusinessCriteria[criterias.Count];
            List<string> _ignoreDetails = RunForEach(Enumerable.Range(0, criterias.Count).ToList(), i => criterias[i].snap.Href,
                i => details[i] = castRepsitory.GetConfBusinessCriteria(criterias[i].HRef));

            foreach (var group in criterias.Select((criteria, i) => new { criteria.snap, detail = details[i] }).GroupBy(_ => _.snap))
            {
                // a snapshot with a missing detail keeps its list of business criteria
                if (_ignoreDetails.Contains(group.Key.Href)) continue;
                group.Key.QIBusinessCriterias = group.Select(_ => _.detail).ToList();
            }

            return _ignoreSnaps.Concat(_ignoreDetails).Distinct().ToList();
        }



        /// <summary>
        /// 
        /// </summary>
        public List<string> SetComplexity()
        {
            var values = (int[])Enum.GetValues(typeof(Constants.QualityDistribution));
            if (Snapshots.Length <= 0) return new List<string>();

            var castRepsitory = GetRepository();
            var requests = Snapshots.SelectMany(snap => values.Select(val => new { snap, val })).ToList();
            var answers = new List<Result>[requests.Count];
            List<string> _ignoreSnaps = RunForEach(Enumerable.Range(0, requests.Count).ToList(), i => requests[i].snap.Href,
                i => answers[i] = castRepsitory.GetComplexityIndicators(requests[i].snap.Href, requests[i].val.ToString())?.ToList());

            // the list is shared by the snapshots: it is filled in their order
            List<ApplicationResult> results = new List<ApplicationResult>();
            for (int i = 0; i < requests.Count; i++)
            {
                if (_ignoreSnaps.Contains(requests[i].snap.Href)) continue;
                foreach (var result in answers[i] ?? new List<Result>())
                {
                    results.AddRange(result?.ApplicationResults);
                }
                requests[i].snap.CostComplexityResults = results;
            }
            return _ignoreSnaps;
        }



        /// <summary>
        /// 
        /// </summary>
        private IEnumerable<string> SetBusinessCriteriaCCRulesViolations()
        {
            return SetRulesViolations(snap => snap.BusinessCriteriaResults, "cc",
                (businessCriteria, violations) => businessCriteria.CriticalRulesViolation = violations);
        }

        /// <summary>
        /// 
        /// </summary>
        private IEnumerable<string> SetBusinessCriteriaNCRulesViolations()
        {
            return SetRulesViolations(snap => snap.BusinessCriteriaResults, "nc",
                (businessCriteria, violations) => businessCriteria.NonCriticalRulesViolation = violations);
        }


        /// <summary>
        /// 
        /// </summary>
        private IEnumerable<string> SetTechnicalCriteriaRulesViolations()
        {
            return SetRulesViolations(snap => snap.TechnicalCriteriaResults, "c",
                (technicalCriteria, violations) => technicalCriteria.RulesViolation = violations);
        }

        private List<string> SetRulesViolations(Func<Snapshot, IEnumerable<ApplicationResult>> criteriaOf, string type,
            Action<ApplicationResult, List<ApplicationResult>> assign)
        {
            var castRepsitory = GetRepository();
            var requests = Snapshots.SelectMany(snap => criteriaOf(snap).Select(criteria => new { snap, criteria })).ToList();
            return RunForEach(requests, _ => _.snap.Href, request =>
            {
                var results = castRepsitory.GetRulesViolations(request.snap.Href, type, request.criteria.Reference.Key.ToString());
                assign(request.criteria, results?.SelectMany(x => x.ApplicationResults).ToList());
            });
        }


        /// <summary>
        /// 
        /// </summary>
        /// <param name="connection"></param>
        /// <param name="snapshot"></param>
        /// <param name="withActionPlan"></param>
        /// <returns></returns>
        public static string[] BuildSnapshotResult(WSConnection connection, Snapshot[] snapshot, bool withActionPlan)
        {
            //Build modules
            using (PortfolioSnapshotsBLL snapshotBll = new PortfolioSnapshotsBLL(connection, snapshot))
            {
                List<string> _snaps_setModules = snapshotBll.SetModules();
                List<string> _snaps_setQualityIndicators = snapshotBll.SetQualityIndicators();
                List<string> _snaps_setSizingMeasure = snapshotBll.SetSizingMeasure();
                List<string> _snaps_setConfigurationBusinessCriterias = snapshotBll.SetConfigurationBusinessCriterias();
                List<string> _snaps_setComplexity = snapshotBll.SetComplexity();

                string[] _allSnapsToIgnore = _snaps_setComplexity
                    .Concat(_snaps_setConfigurationBusinessCriterias)
                    .Concat(_snaps_setModules)
                    .Concat(_snaps_setQualityIndicators)
                    .Concat(_snaps_setSizingMeasure)
                    .ToArray();

                return _allSnapsToIgnore;
            }
        }


    }
}
