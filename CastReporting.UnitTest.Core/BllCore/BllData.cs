using CastReporting.Domain;
using System.Linq;

namespace CastReporting.UnitTest.BllCore
{
    internal static class BllData
    {
        public static Snapshot Snap(string href, string adgVersion = "8.3.40")
        {
            return new Snapshot { Href = href, Name = "snap " + href, AdgVersion = adgVersion };
        }

        public static Application App(string href, string name, string version = null)
        {
            return new Application { Href = href, Name = name, Version = version };
        }

        public static ApplicationResult AppRes(string type, int key)
        {
            return new ApplicationResult { Type = type, Reference = new ResultReference { Key = key, Name = type + key } };
        }

        public static Result Res(Snapshot snapshot, params ApplicationResult[] results)
        {
            return new Result { Snapshot = snapshot, ApplicationResults = results };
        }

        public static CastDomain Domain(string href, string dbType, string version = "8.3.0")
        {
            return new CastDomain { Href = href, Name = href, DBType = dbType, Version = version };
        }

        public static CodeFragment Fragment(string name, string href, int start, int end)
        {
            return new CodeFragment { CodeFile = new CodeFile { Name = name, Href = href }, StartLine = start, EndLine = end };
        }
    }
}
