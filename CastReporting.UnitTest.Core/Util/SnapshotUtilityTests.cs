using CastReporting.BLL.Computing;
using CastReporting.Domain;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;

namespace CastReporting.UnitTest.Util
{
    [TestClass]
    public class SnapshotUtilityTests
    {
        private static Snapshot Snap(string href, string name, string version, double? time)
        {
            return new Snapshot
            {
                Href = href,
                Annotation = new Annotation { Name = name, Version = version, Date = new CastDate { Time = time } }
            };
        }

        [TestMethod]
        public void TestVersionNameAndDate()
        {
            var s = Snap("a", "Snap 1", "1.0", 1500000000000d);
            Assert.AreEqual("1.0", SnapshotUtility.GetSnapshotVersionNumber(s));
            Assert.AreEqual("Snap 1 - 1.0", SnapshotUtility.GetSnapshotNameVersion(s));
            Assert.IsNotNull(SnapshotUtility.GetSnapshotDate(s));
            Assert.AreEqual(2017, SnapshotUtility.GetSnapshotDate(s).Value.ToUniversalTime().Year);
        }

        [TestMethod]
        public void TestNullSnapshot()
        {
            Assert.IsNull(SnapshotUtility.GetSnapshotVersionNumber(null));
            Assert.IsNull(SnapshotUtility.GetSnapshotDate(null));
            Assert.IsNull(SnapshotUtility.GetSnapshotVersionNumber(new Snapshot()));
            Assert.IsNull(SnapshotUtility.GetSnapshotDate(new Snapshot { Annotation = new Annotation() }));
        }

        [TestMethod]
        public void TestIsLatestSnapshot()
        {
            var old = Snap("old", "o", "1", 1500000000000d);
            var recent = Snap("recent", "r", "2", 1600000000000d);
            var app = new Application { Snapshots = new List<Snapshot> { old, recent } };
            Assert.IsTrue(SnapshotUtility.IsLatestSnapshot(app, recent));
            Assert.IsFalse(SnapshotUtility.IsLatestSnapshot(app, old));

            var single = new Application { Snapshots = new List<Snapshot> { old } };
            Assert.IsTrue(SnapshotUtility.IsLatestSnapshot(single, old));

            var empty = new Application { Snapshots = new List<Snapshot>() };
            Assert.IsFalse(SnapshotUtility.IsLatestSnapshot(empty, old));
        }
    }
}
