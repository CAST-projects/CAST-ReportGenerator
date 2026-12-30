using CastReporting.Domain;
using CastReporting.Reporting.Builder;
using CastReporting.Reporting.ReportingModel;
using System;
using System.Linq;
using System.Reflection;

namespace CastReporting.UnitTest.Documents
{
    internal static class DocData
    {
        /// <summary>
        /// Report data holding only an application name (enough for the APPLICATION_NAME text block).
        /// </summary>
        public static ReportData WithApplication(string fileName, string appName)
        {
            return new ReportData
            {
                FileName = fileName,
                Parameter = new ReportingParameter(),
                Application = new Application { Name = appName }
            };
        }

        /// <summary>
        /// Report data with one snapshot (sample json Data/Sample1Current.json must be deployed by the test)
        /// </summary>
        public static ReportData WithSnapshot(string fileName)
        {
            ReportData reportData = CastReporting.UnitTest.Reporting.TestUtility.PrepaReportData("ReportGenerator",
                null, @"Data/Sample1Current.json", "AED/applications/3/snapshots/6", "PreVersion 1.5.0 sprint 2 shot 2", "V-1.5.0_Sprint 2_2",
                null, null, null, null, null);
            reportData.FileName = fileName;
            reportData.Application = new Application { Name = "MyApp" };
            return reportData;
        }

        public const string GenericTableAlias = "TABLE;GENERIC_TABLE;COL1=METRICS,ROW1=SNAPSHOTS,METRICS=60014|60017|60013,SNAPSHOTS=CURRENT";
        public const string GenericGraphAlias = "GRAPH;GENERIC_GRAPH;COL1=METRICS,ROW1=SNAPSHOTS,METRICS=60014|60017|60013,SNAPSHOTS=CURRENT";

        public static readonly string[] GenericTableValues =
        {
            "Snapshots", "Efficiency", "Total Quality Index", "Robustness",
            "PreVersion 1.5.0 sprint 2 shot 2 - V-1.5.0_Sprint 2_2", "2.59", "2.78", "3.19"
        };

        public static void Build(ReportData data)
        {
            using (IDocumentBuilder builder = BuilderFactory.CreateBuilder(data, null))
            {
                builder.BuildDocument();
            }
        }

        /// <summary>
        /// Invokes a non public static method of the given type of the reporting assembly, unwrapping exceptions.
        /// </summary>
        public static object InvokeStatic(Type type, string method, params object[] args)
        {
            MethodInfo mi = type.GetMethods(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)
                                .First(m => m.Name == method && m.GetParameters().Length == args.Length);
            try
            {
                return mi.Invoke(null, args);
            }
            catch (TargetInvocationException e)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                throw;
            }
        }

        public static Type ReportingType(string name)
        {
            return typeof(BuilderFactory).Assembly.GetType(name, true);
        }
    }
}
