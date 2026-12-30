using CastReporting.Reporting.Helper;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;

namespace CastReporting.UnitTest.Util
{
    [TestClass]
    public class StreamHelperTests
    {
        [TestMethod]
        public void TestCopyStreamSmall()
        {
            var data = new byte[] { 1, 2, 3, 4, 5 };
            using (var input = new MemoryStream(data))
            using (var output = new MemoryStream())
            {
                StreamHelper.CopyStream(input, output);
                CollectionAssert.AreEqual(data, output.ToArray());
            }
        }

        [TestMethod]
        public void TestCopyStreamLargerThanBuffer()
        {
            var data = new byte[0x2000 * 3 + 17];
            for (var i = 0; i < data.Length; i++) data[i] = (byte)(i % 251);
            using (var input = new MemoryStream(data))
            using (var output = new MemoryStream())
            {
                StreamHelper.CopyStream(input, output);
                CollectionAssert.AreEqual(data, output.ToArray());
            }
        }

        [TestMethod]
        public void TestCopyStreamEmptyAndNull()
        {
            using (var input = new MemoryStream())
            using (var output = new MemoryStream())
            {
                StreamHelper.CopyStream(input, output);
                Assert.AreEqual(0, output.Length);
                StreamHelper.CopyStream(null, output);
                StreamHelper.CopyStream(input, null);
                Assert.AreEqual(0, output.Length);
            }
        }

        [TestMethod]
        public void TestClassCannotBeInstantiatedFromOutside()
        {
            Assert.AreEqual(0, typeof(StreamHelper).GetConstructors().Length, "no public constructor");
            Assert.IsNotNull(Activator.CreateInstance(typeof(StreamHelper), true));
        }
    }
}
