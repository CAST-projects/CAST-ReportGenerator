using CastReporting.Repositories;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;
using System.Runtime.Serialization;

namespace CastReporting.UnitTest.Infra
{
    [TestClass]
    public class InfraCsvSerializerTests
    {
        public class InfraCsvItem
        {
            public string Alpha { get; set; }
            public string Beta { get; set; }
            [DataMember(Name = " Full Name ")]
            public string Full { get; set; }
            [DataMember]
            public string Unnamed { get; set; }
            public int Number { get; set; }
            public string ReadOnly { get { return "ro"; } }
            public string WriteOnly { set { } }
        }

        public class InfraThrowingItem
        {
            public InfraThrowingItem()
            {
                throw new InvalidOperationException("cannot build");
            }
            public string Alpha { get; set; }
        }

        private static InfraCsvItem[] Read(string csv, int count = -1, params string[] mapping)
        {
            return new CsvSerializer<InfraCsvItem>().ReadObjects(csv, count, mapping).ToArray();
        }

        [TestMethod]
        public void HeaderMapsColumnsByPropertyNameAndDataMemberName()
        {
            var items = Read("alpha;BETA;full name;Unnamed;Unknown\n1;2;3;4;5\nx;y;z;w;v");
            Assert.AreEqual(2, items.Length);
            Assert.AreEqual("1", items[0].Alpha);
            Assert.AreEqual("2", items[0].Beta);
            Assert.AreEqual("3", items[0].Full);
            Assert.AreEqual("4", items[0].Unnamed);
            Assert.AreEqual("z", items[1].Full);
        }

        [TestMethod]
        public void EmptyHeaderColumnsAndMissingValuesAreHandled()
        {
            // empty first column name: ignored; empty value => null
            var items = Read(";Alpha;;Beta\nskipped;;ignored;kept\n;;");
            Assert.AreEqual(2, items.Length);
            Assert.IsNull(items[0].Alpha);
            Assert.AreEqual("kept", items[0].Beta);
            Assert.IsNull(items[1].Alpha);
        }

        [TestMethod]
        public void ForcedMappingIgnoresHeader()
        {
            var items = Read("whatever;header\na;b\nc;d", -1, "Beta", "Alpha");
            Assert.AreEqual(2, items.Length);
            Assert.AreEqual("a", items[0].Beta);
            Assert.AreEqual("b", items[0].Alpha);
            Assert.AreEqual("c", items[1].Beta);
        }

        [TestMethod]
        public void CountLimitsNumberOfObjects()
        {
            string csv = "Alpha\n1\n2\n3\n4";
            Assert.AreEqual(0, Read(csv, 0).Length);
            Assert.AreEqual(2, Read(csv, 2).Length);
            Assert.AreEqual(4, Read(csv, -1).Length);
            Assert.AreEqual(4, Read(csv, 100).Length);
        }

        [TestMethod]
        public void QuotedValuesAreUnescaped()
        {
            var items = Read("Alpha;Beta;Full\n\"a;b\";\"say \"\"hi\"\"\";plain\n\"closing\"junk;x;y");
            Assert.AreEqual(2, items.Length);
            Assert.AreEqual("a;b", items[0].Alpha);
            Assert.AreEqual("say \"hi\"", items[0].Beta);
            Assert.AreEqual("plain", items[0].Full);
            Assert.AreEqual("closing", items[1].Alpha);
            Assert.AreEqual("x", items[1].Beta);
        }

        [TestMethod]
        public void QuotedValueAtEndOfLineAndUnterminatedQuote()
        {
            var items = Read("Alpha;Beta\nfirst;\"tail\"\nfirst;\"say \"\"x\"\"\"\nfirst;\"unterminated");
            Assert.AreEqual(3, items.Length);
            Assert.AreEqual("tail", items[0].Beta);
            Assert.AreEqual("say \"x\"", items[1].Beta);
            Assert.AreEqual("unterminated", items[2].Beta);
        }

        [TestMethod]
        public void ExtraValuesBeyondHeaderAreIgnored()
        {
            var items = Read("Alpha\n1;2;3");
            Assert.AreEqual("1", items.Single().Alpha);
        }

        [TestMethod]
        public void ValuesThatCannotBeAssignedAreIgnored()
        {
            // Number is an int: assigning a string raises inside SetValue and is swallowed
            var items = Read("Alpha;Number;Beta\na;12;b");
            Assert.AreEqual("a", items.Single().Alpha);
            Assert.AreEqual(0, items.Single().Number);
            Assert.AreEqual("b", items.Single().Beta);
        }

        [TestMethod]
        public void ReadOnlyAndWriteOnlyPropertiesAreNotMapped()
        {
            var items = Read("ReadOnly;WriteOnly;Alpha\nx;y;z");
            Assert.AreEqual("z", items.Single().Alpha);
            Assert.AreEqual("ro", items.Single().ReadOnly);
        }

        [TestMethod]
        public void EmptyInputGivesEmptyResult()
        {
            Assert.AreEqual(0, Read(string.Empty).Length);
            // no header, with forced mapping: nothing to read either
            Assert.AreEqual(0, Read(string.Empty, -1, "Alpha").Length);
            // header only
            Assert.AreEqual(0, Read("Alpha;Beta").Length);
        }

        [TestMethod]
        public void NullInputIsRejected()
        {
            Assert.ThrowsException<ArgumentNullException>(() => new CsvSerializer<InfraCsvItem>().ReadObjects(null, -1));
        }

        [TestMethod]
        public void ObjectCreationFailureStopsReadingButKeepsResultList()
        {
            var result = new CsvSerializer<InfraThrowingItem>().ReadObjects("Alpha\n1\n2", -1);
            Assert.IsNotNull(result);
            Assert.AreEqual(0, result.Count());
        }

        [TestMethod]
        public void SerializerCanBeReusedWithDifferentHeaders()
        {
            var serializer = new CsvSerializer<InfraCsvItem>();
            var first = serializer.ReadObjects("Alpha\n1", -1).Single();
            var second = serializer.ReadObjects("Beta\n2", -1).Single();
            Assert.AreEqual("1", first.Alpha);
            Assert.IsNull(second.Alpha);
            Assert.AreEqual("2", second.Beta);
        }
    }
}
