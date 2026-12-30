using Cast.Util.Log;
using Cast.Util.Version;
using CastReporting.Domain;
using CastReporting.Reporting.Atrributes;
using CastReporting.Reporting.Builder.BlockProcessing;
using CastReporting.Reporting.Core.Languages;
using CastReporting.Reporting.Helper;
using CastReporting.Reporting.ReportingModel;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CastReporting.Reporting.Block.Table
{
    [Block("LIST_RULES_VIOLATIONS_BOOKMARKS_TABLE")]
    public class RulesListViolationsBookmarksTable : TableBlock
    {
        public override TableDefinition Content(ReportData reportData, Dictionary<string, string> options)
        {
            List<string> rowData = new List<string>();
            var headers = new HeaderDefinition();

            List<string> metrics = options.GetOption("METRICS").Trim().Split('|').ToList();
            bool critical = options.GetOption("CRITICAL", "false").ToLower().Equals("true");
            bool displayHeader = !options.GetOption("HEADER", "YES").ToUpper().Equals("NO");
            bool omg = options.GetOption("OMG", "false").ToLower().Equals("true");

            if (!VersionUtil.Is111Compatible(reportData.ServerVersion))
            {
                LogHelper.LogError("Bad version of RestAPI. Should be 1.11 at least for component LIST_RULES_VIOLATIONS_BOOKMARKS_TABLE");
                return emptyTable(Labels.NoData, displayHeader);
            }

            headers.Append(Labels.RuleName);

            if (reportData.Application.DomainType != null && reportData.Application.DomainType.Equals("AAD"))
            {
                rowData.Add(Labels.BadDomain);
                return new TableDefinition
                {
                    HasRowHeaders = false,
                    HasColumnHeaders = displayHeader,
                    NbRows = rowData.Count,
                    NbColumns = 1,
                    Data = rowData
                };
            }

            headers.Append(Labels.ObjectName);
            headers.Append(Labels.IFPUG_ObjectType);
            headers.Append(Labels.Status);
            headers.Append(Labels.AssociatedValue);
            headers.Append(Labels.FilePath);
            headers.Append(Labels.StartLine);
            headers.Append(Labels.EndLine);

            List<string> qualityRules = MetricsUtility.BuildRulesList(reportData, metrics, critical, omg);
            if (qualityRules.Count > 0)
            {
                const string bcId = "60017";
                int nbLimitTop = options.GetIntOption("COUNT", 5);

                List<string> ruleIds = qualityRules.Where(_ => int.TryParse(_, out int _)).ToList();
                List<List<Violation>> violationsLists = reportData.SnapshotExplorer.GetViolationsListsIDbyBC(reportData.CurrentSnapshot.Href, ruleIds, bcId, nbLimitTop, "$all");

                // load the data of the violations of all the rules at once: many rules have only a few violations
                reportData.SnapshotExplorer.PrefetchViolationsData(reportData.CurrentSnapshot.DomainId, reportData.CurrentSnapshot.GetId(), reportData.CurrentSnapshot.Id.ToString(),
                    violationsLists.SelectMany((violations, i) => (violations ?? new List<Violation>()).Select(v => Tuple.Create(v.Component.GetComponentId(), ruleIds[i]))));

                for (int i = 0; i < ruleIds.Count; i++)
                {
                    List<Violation> results = violationsLists[i];
                    if (results == null || results.Count < 1) continue;
                    rowData.AddRange(MetricsUtility.PopulateViolationsBookmarksRow(reportData, results, headers, ruleIds[i]));
                }

                if (rowData.Count <= 1)
                {
                    return emptyTable(Labels.NoViolation, displayHeader);
                }
            }
            else
            {
                return emptyTable(Labels.NoItem, displayHeader);
            }

            if (displayHeader) rowData.InsertRange(0, headers.Labels);
            var table = new TableDefinition
            {
                HasRowHeaders = false,
                HasColumnHeaders = displayHeader,
                NbColumns = headers.Count,
                NbRows = rowData.Count / headers.Count,
                Data = rowData,
            };

            return table;
        }

        private static TableDefinition emptyTable(string reason, bool displayHeader)
        {
            var emptyHeaders = new HeaderDefinition();
            emptyHeaders.Append(Labels.Violations);
            var _row = emptyHeaders.CreateDataRow();
            _row.Set(Labels.Violations, reason);
            var _data = new List<string>();
            _data.AddRange(_row);
            if (displayHeader) _data.InsertRange(0, emptyHeaders.Labels);
            return new TableDefinition
            {
                HasRowHeaders = false,
                HasColumnHeaders = displayHeader,
                NbRows = displayHeader ? 2 : 1,
                NbColumns = 1,
                Data = _data
            };
        }
    }
}
