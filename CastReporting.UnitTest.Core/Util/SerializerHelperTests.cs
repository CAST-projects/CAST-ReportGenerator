using CastReporting.Repositories.Util;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Xml.Serialization;

namespace CastReporting.UnitTest.Util
{
    [TestClass]
    public class SerializerHelperTests
    {
        public class Sample
        {
            public string Name { get; set; }
            public int Value { get; set; }
        }

        [TestMethod]
        public void TestStringRoundTrip()
        {
            var xml = SerializerHelper.SerializeToString(new Sample { Name = "abc", Value = 42 });
            StringAssert.Contains(xml, "<Name>abc</Name>");
            var back = SerializerHelper.DeserializeFromString<Sample>(xml);
            Assert.AreEqual("abc", back.Name);
            Assert.AreEqual(42, back.Value);
        }

        [TestMethod]
        public void TestFileRoundTrip()
        {
            var path = Path.Combine(Path.GetTempPath(), "ser-" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                SerializerHelper.SerializeToFile(new Sample { Name = "file", Value = 7 }, path);
                Assert.IsTrue(File.Exists(path));
                var back = SerializerHelper.DeserializeFromFile<Sample>(path);
                Assert.AreEqual("file", back.Name);
                Assert.AreEqual(7, back.Value);

                // an existing file is overwritten
                SerializerHelper.SerializeToFile(new Sample { Name = "second", Value = 8 }, path);
                Assert.AreEqual("second", SerializerHelper.DeserializeFromFile<Sample>(path).Name);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void TestDeserializeFromFileWithRootOverride()
        {
            var path = Path.Combine(Path.GetTempPath(), "ser-" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(path, "<Custom><Name>root</Name><Value>3</Value></Custom>");
                var back = SerializerHelper.DeserializeFromFile<Sample>(path, new XmlRootAttribute("Custom"));
                Assert.AreEqual("root", back.Name);
                Assert.AreEqual(3, back.Value);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void TestInvalidInputs()
        {
            Assert.ThrowsException<InvalidOperationException>(() => SerializerHelper.DeserializeFromString<Sample>("<not-xml"));
            Assert.ThrowsException<FileNotFoundException>(() => SerializerHelper.DeserializeFromFile<Sample>(Path.Combine(Path.GetTempPath(), "missing-" + Guid.NewGuid().ToString("N") + ".xml")));
        }
    }
}
