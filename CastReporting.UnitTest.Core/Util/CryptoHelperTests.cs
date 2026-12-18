using Cast.Util.Security;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;

namespace CastReporting.UnitTest.Util
{
    [TestClass]
    public class CryptoHelperTests
    {
        [TestMethod]
        public void TestEncryptDecryptRoundTrip()
        {
            foreach (var text in new[] { "a", "password", "nZRLl9nc.test-key", "accentué €", new string('x', 1000) })
            {
                var encrypted = CryptoHelper.EncryptStringToBytes_Aes(text);
                Assert.AreEqual(text, CryptoHelper.DecryptStringFromBytes_Aes(encrypted));
            }
        }

        [TestMethod]
        public void TestEncryptedBytesDifferFromPlainText()
        {
            var encrypted = CryptoHelper.EncryptStringToBytes_Aes("password");
            Assert.AreEqual(0, encrypted.Length % 16, "AES block size");
            Assert.IsFalse(encrypted.SequenceEqual(System.Text.Encoding.UTF8.GetBytes("password")));
        }

        [TestMethod]
        public void TestEncryptionIsDeterministic()
        {
            CollectionAssert.AreEqual(CryptoHelper.EncryptStringToBytes_Aes("abc"), CryptoHelper.EncryptStringToBytes_Aes("abc"));
            CollectionAssert.AreNotEqual(CryptoHelper.EncryptStringToBytes_Aes("abc"), CryptoHelper.EncryptStringToBytes_Aes("abd"));
        }

        [TestMethod]
        public void TestInvalidArguments()
        {
            Assert.ThrowsException<ArgumentNullException>(() => CryptoHelper.EncryptStringToBytes_Aes(null));
            Assert.ThrowsException<ArgumentNullException>(() => CryptoHelper.EncryptStringToBytes_Aes(""));
            Assert.ThrowsException<ArgumentNullException>(() => CryptoHelper.DecryptStringFromBytes_Aes(null));
            Assert.ThrowsException<ArgumentNullException>(() => CryptoHelper.DecryptStringFromBytes_Aes(new byte[0]));
        }
    }
}
