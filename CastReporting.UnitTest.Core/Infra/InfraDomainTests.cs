using CastReporting.Domain;
using CastReporting.Domain.Core.WSObjects;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Xml.Serialization;

namespace CastReporting.UnitTest.Infra
{
    [TestClass]
    public class InfraDomainTests
    {
        #region property bags

        private static bool TryBuildValue(Type t, out object value)
        {
            Type u = Nullable.GetUnderlyingType(t) ?? t;
            if (u == typeof(string)) { value = "sample"; return true; }
            if (u == typeof(int)) { value = 7; return true; }
            if (u == typeof(long)) { value = 7L; return true; }
            if (u == typeof(double)) { value = 7.5; return true; }
            if (u == typeof(bool)) { value = true; return true; }
            if (u == typeof(DateTime)) { value = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc); return true; }
            if (u.IsEnum) { value = Enum.GetValues(u).GetValue(0); return true; }
            if (u.IsArray) { value = Array.CreateInstance(u.GetElementType(), 0); return true; }
            if (u.IsGenericType && u.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            {
                value = Array.CreateInstance(u.GetGenericArguments()[0], 0);
                return true;
            }
            if (u.IsGenericType && u.GetGenericTypeDefinition() == typeof(List<>))
            {
                value = Activator.CreateInstance(u);
                return true;
            }
            if (u.IsClass && !u.IsAbstract && u.GetConstructor(Type.EmptyTypes) != null)
            {
                value = Activator.CreateInstance(u);
                return true;
            }
            value = null;
            return false;
        }

        [TestMethod]
        public void AllDomainPropertyBagsRoundTripValues()
        {
            // WSConnection / Setting / ReportingParameter have their own dedicated tests (validation, URI parsing).
            var excluded = new HashSet<string> { "WSConnection", "Setting" };
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

            var types = typeof(Application).Assembly.GetTypes()
                .Where(t => t.IsClass && t.IsPublic && !t.IsAbstract && !t.IsGenericTypeDefinition
                            && !excluded.Contains(t.Name) && t.GetConstructor(Type.EmptyTypes) != null)
                .ToList();
            Assert.IsTrue(types.Count > 30, "expected the domain assembly to expose many DTOs, got " + types.Count);

            int touched = 0;
            foreach (Type type in types)
            {
                object instance = Activator.CreateInstance(type);
                foreach (PropertyInfo prop in type.GetProperties(flags))
                {
                    if (prop.GetIndexParameters().Length > 0) continue;
                    MethodInfo setter = prop.GetSetMethod(true);
                    MethodInfo getter = prop.GetGetMethod(true);
                    object value = null;
                    bool canSet = setter != null && TryBuildValue(prop.PropertyType, out value);
                    if (canSet)
                    {
                        setter.Invoke(instance, new[] { value });
                        touched++;
                    }
                    if (getter == null) continue;
                    object read;
                    try { read = getter.Invoke(instance, null); }
                    catch (TargetInvocationException ex) when (ex.InnerException is NullReferenceException) { continue; /* getter derived from a member that is still null (e.g. Id from Href) */ }
                    catch (TargetInvocationException ex) { throw new AssertFailedException("getter " + type.Name + "." + prop.Name + " failed: " + ex.InnerException); }
                    Type pt = prop.PropertyType;
                    bool simple = pt == typeof(string) || pt == typeof(int) || pt == typeof(int?)
                                  || pt == typeof(double) || pt == typeof(double?) || pt == typeof(bool);
                    if (canSet && simple)
                        Assert.AreEqual(value, read, type.Name + "." + prop.Name);
                }
            }
            Assert.IsTrue(touched > 100, "touched " + touched);
        }

        #endregion

        #region Constants

        [TestMethod]
        public void ConstantsInstanceIsSingleton()
        {
            Constants a = Constants.Instance;
            Constants b = Constants.Instance;
            Assert.IsNotNull(a);
            Assert.AreSame(a, b);
            Assert.AreEqual("n/a", Constants.No_Value);
            Assert.AreEqual("-", Constants.No_Data);
            Assert.AreEqual("0", Constants.Zero);
        }

        [TestMethod]
        public void ConstantsInstanceIsSingletonUnderConcurrency()
        {
            var results = new Constants[8];
            System.Threading.Tasks.Parallel.For(0, results.Length, i => results[i] = Constants.Instance);
            Assert.IsTrue(results.All(r => ReferenceEquals(r, results[0])));
        }

        #endregion

        #region ReportingParameter

        [TestMethod]
        public void ReportingParameterDefaults()
        {
            var p = new ReportingParameter();
            Assert.AreEqual(200000, p.ApplicationSizeLimitSupSmall);
            Assert.AreEqual(500000, p.ApplicationSizeLimitSupMedium);
            Assert.AreEqual(1000000, p.ApplicationSizeLimitSupLarge);
            Assert.AreEqual(2.0, p.ApplicationQualityVeryLow);
            Assert.AreEqual(2.8, p.ApplicationQualityLow);
            Assert.AreEqual(3.2, p.ApplicationQualityMedium);
            Assert.AreEqual(3.5, p.ApplicationQualityGood);
            Assert.AreEqual(5, p.NbResultDefault);
            Assert.AreEqual("\\Portfolio", p.PortfolioFolderNamePath);
            Assert.AreEqual("\\Application", p.ApplicationFolderNamePath);
            Assert.AreEqual("https://extend.castsoftware.com", p.ExtendUrl);
            Assert.IsNull(p.GeneratedFilePath);
            Assert.IsNull(p.TemplatePath);
            Assert.IsNull(p.AADURL);
            Assert.IsNull(p.CultureName);
            Assert.IsNull(p.ServerCertificateValidation);
        }

        private static readonly Dictionary<string, Action<ReportingParameter>> Mutations =
            new Dictionary<string, Action<ReportingParameter>>
            {
                ["ApplicationSizeLimitSupSmall"] = p => p.ApplicationSizeLimitSupSmall++,
                ["ApplicationSizeLimitSupMedium"] = p => p.ApplicationSizeLimitSupMedium++,
                ["ApplicationSizeLimitSupLarge"] = p => p.ApplicationSizeLimitSupLarge++,
                ["ApplicationQualityVeryLow"] = p => p.ApplicationQualityVeryLow += 0.1,
                ["ApplicationQualityLow"] = p => p.ApplicationQualityLow += 0.1,
                ["ApplicationQualityMedium"] = p => p.ApplicationQualityMedium += 0.1,
                ["ApplicationQualityGood"] = p => p.ApplicationQualityGood += 0.1,
                ["NbResultDefault"] = p => p.NbResultDefault++,
                ["GeneratedFilePath"] = p => p.GeneratedFilePath = "x",
                ["TemplatePath"] = p => p.TemplatePath = "x",
                ["PortfolioFolderNamePath"] = p => p.PortfolioFolderNamePath = "x",
                ["ApplicationFolderNamePath"] = p => p.ApplicationFolderNamePath = "x",
                ["AADURL"] = p => p.AADURL = "x",
                ["CultureName"] = p => p.CultureName = "x",
                ["ServerCertificateValidation"] = p => p.ServerCertificateValidation = "x",
                ["NbParallelRequests"] = p => p.NbParallelRequests = 3,
                ["ExtendUrl"] = p => p.ExtendUrl = "x",
            };

        [TestMethod]
        public void ReportingParameterEqualsAndHashCode()
        {
            var a = new ReportingParameter();
            var b = new ReportingParameter();
            Assert.IsTrue(a.Equals(b));
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
            Assert.IsFalse(a.Equals(null));
            Assert.IsFalse(a.Equals("not a parameter"));
            Assert.IsTrue(a.Equals(a));

            foreach (var mutation in Mutations)
            {
                var changed = new ReportingParameter();
                mutation.Value(changed);
                Assert.IsFalse(a.Equals(changed), "Equals should detect a change of " + mutation.Key);
                Assert.AreNotEqual(a.GetHashCode(), changed.GetHashCode(), "hash should change with " + mutation.Key);
            }
        }

        [TestMethod]
        public void ReportingParameterMutationsCoverEveryProperty()
        {
            var names = typeof(ReportingParameter).GetProperties().Select(p => p.Name).OrderBy(n => n).ToList();
            CollectionAssert.AreEqual(names, Mutations.Keys.OrderBy(n => n).ToList());
        }

        #endregion

        #region Setting

        [TestMethod]
        public void SettingLazilyCreatesMembers()
        {
            var s = new Setting();
            Assert.IsNotNull(s.ReportingParameter);
            Assert.AreSame(s.ReportingParameter, s.ReportingParameter);
            Assert.IsNotNull(s.WSConnections);
            Assert.AreEqual(0, s.WSConnections.Count);
            Assert.IsNull(s.GetActiveConnection());

            var rp = new ReportingParameter { NbResultDefault = 12 };
            s.ReportingParameter = rp;
            Assert.AreSame(rp, s.ReportingParameter);
            var list = new List<WSConnection>();
            s.WSConnections = list;
            Assert.AreSame(list, s.WSConnections);
        }

        [TestMethod]
        public void SettingActiveConnectionHandling()
        {
            var c1 = new WSConnection("http://one", "u", "p", "one") { IsActive = true };
            var c2 = new WSConnection("http://two", "u", "p", "two");
            var s = new Setting { WSConnections = new List<WSConnection> { c1, c2 } };

            Assert.AreSame(c1, s.GetActiveConnection());

            s.ChangeActiveConnection(c2.Url);
            Assert.IsFalse(c1.IsActive);
            Assert.IsTrue(c2.IsActive);
            Assert.AreSame(c2, s.GetActiveConnection());

            // unknown url: previous active one is deactivated, nothing becomes active
            s.ChangeActiveConnection("http://unknown/rest");
            Assert.IsNull(s.GetActiveConnection());

            // no previously active connection
            s.ChangeActiveConnection(c1.Url);
            Assert.AreSame(c1, s.GetActiveConnection());
        }

        [TestMethod]
        public void SettingEqualsAndHashCode()
        {
            var a = new Setting();
            var b = new Setting();
            // both members still null => equal
            Assert.IsTrue(a.Equals(b));
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
            Assert.IsFalse(a.Equals(null));
            Assert.IsFalse(a.Equals(new object()));

            var c = new Setting { ReportingParameter = new ReportingParameter { NbResultDefault = 9 } };
            Assert.IsFalse(a.Equals(c));
            var d = new Setting { ReportingParameter = new ReportingParameter { NbResultDefault = 9 } };
            Assert.IsTrue(c.Equals(d));
        }

        #endregion

        #region WSConnection

        [TestMethod]
        public void WSConnectionConstructorSetsDefaults()
        {
            var c = new WSConnection("  http://host:8080  ", "login", "pwd", "name");
            Assert.AreEqual("http://host:8080/rest", c.Url);
            Assert.AreEqual("name", c.Name);
            Assert.AreEqual("login", c.Login);
            Assert.AreEqual("pwd", c.Password);
            Assert.IsFalse(c.ApiKey);
            Assert.IsTrue(c.ServerCertificateValidation);
            Assert.AreEqual(new Uri("http://host:8080/rest"), c.Uri);
            Assert.AreEqual("http://host:8080/rest", c.ToString());
        }

        [TestMethod]
        public void WSConnectionUrlValidation()
        {
            var c = new WSConnection();
            c.Url = "http://h";
            Assert.AreEqual("http://h/rest", c.Url);
            c.Url = "http://h/";
            Assert.AreEqual("http://h/rest", c.Url);
            c.Url = "http://h/rest";
            Assert.AreEqual("http://h/rest", c.Url);
            c.Url = "http://h/rest/";
            Assert.AreEqual("http://h/rest/", c.Url);
            Assert.IsNotNull(c.Uri);
        }

        [TestMethod]
        public void WSConnectionCredentialsAreEncryptedAndDecrypted()
        {
            var c = new WSConnection();
            Assert.IsNull(c.Login);
            Assert.IsNull(c.Password);

            c.Login = "   ";
            c.Password = null;
            Assert.IsNull(c.CryptedLogin);
            Assert.IsNull(c.CryptedPassword);

            c.Login = "john";
            c.Password = "s3cret";
            Assert.IsNotNull(c.CryptedLogin);
            Assert.IsNotNull(c.CryptedPassword);
            CollectionAssert.AreNotEqual(System.Text.Encoding.UTF8.GetBytes("john"), c.CryptedLogin);

            // another instance rebuilt from the crypted bytes (as the XML deserialisation does)
            var copy = new WSConnection { CryptedLogin = c.CryptedLogin, CryptedPassword = c.CryptedPassword };
            Assert.AreEqual("john", copy.Login);
            Assert.AreEqual("s3cret", copy.Password);
            // second read uses the cached value
            Assert.AreEqual("john", copy.Login);
            Assert.AreEqual("s3cret", copy.Password);
        }

        [TestMethod]
        public void WSConnectionEqualsAndHashCodeRelyOnUri()
        {
            var a = new WSConnection("http://same", "a", "b", "n1");
            var b = new WSConnection("http://same/", "c", "d", "n2");
            var c = new WSConnection("http://other", "a", "b", "n1");
            Assert.IsTrue(a.Equals(b));
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
            Assert.IsFalse(a.Equals(c));
            Assert.IsFalse(a.Equals(null));
            Assert.IsFalse(a.Equals("http://same/rest"));
        }

        [TestMethod]
        public void WSConnectionXmlRoundTripKeepsPublicFieldsOnly()
        {
            var c = new WSConnection("http://xml", "l", "p", "xml") { IsActive = true, ApiKey = true };
            string xml = CastReporting.Repositories.Util.SerializerHelper.SerializeToString(c);
            Assert.IsFalse(xml.Contains("<Login>"));
            Assert.IsFalse(xml.Contains("<Password>"));
            var back = CastReporting.Repositories.Util.SerializerHelper.DeserializeFromString<WSConnection>(xml);
            Assert.AreEqual("http://xml/rest", back.Url);
            Assert.AreEqual("xml", back.Name);
            Assert.IsTrue(back.IsActive);
            Assert.IsFalse(back.ApiKey, "ApiKey is XmlIgnore");
        }

        #endregion

        #region ComponentWithProperties

        private static readonly string[] ComponentProps =
        {
            "codeLines", "commentedCodeLines", "commentLines", "coupling", "fanIn", "fanOut",
            "cyclomaticComplexity", "ratioCommentLinesCodeLines", "halsteadProgramLength",
            "halsteadProgramVocabulary", "halsteadVolume", "distinctOperators", "distinctOperands",
            "integrationComplexity", "essentialComplexity"
        };

        private static ComponentWithProperties FullComponent()
        {
            return new ComponentWithProperties
            {
                Name = "n", Href = "h", ShortName = "s", PropagationRiskIndex = 3,
                CodeLines = 1, CommentedCodeLines = 2, CommentLines = 3, Coupling = 4, FanIn = 5, FanOut = 6,
                CyclomaticComplexity = 7, RatioCommentLinesCodeLines = 8.256, HalsteadProgramLength = 9,
                HalsteadProgramVocabulary = 10, HalsteadVolume = 11.5, DistinctOperators = 12, DistinctOperands = 13,
                IntegrationComplexity = 14, EssentialComplexity = 15
            };
        }

        [TestMethod]
        public void ComponentWithPropertiesGetPropertyValue()
        {
            var full = FullComponent();
            var empty = new ComponentWithProperties();
            double expected = 1;
            foreach (string prop in ComponentProps)
            {
                double? v = full.GetPropertyValue(prop);
                Assert.IsNotNull(v, prop);
                if (prop == "ratioCommentLinesCodeLines") Assert.AreEqual(8.256, v.Value, 1e-9);
                else if (prop == "halsteadVolume") Assert.AreEqual(11.5, v.Value, 1e-9);
                else Assert.AreEqual(expected, v.Value, 1e-9, prop);
                Assert.IsNull(empty.GetPropertyValue(prop), prop);
                expected++;
            }
            Assert.IsNull(full.GetPropertyValue("unknown"));
            Assert.IsNull(full.GetPropertyValue(null));
        }

        [TestMethod]
        public void ComponentWithPropertiesGetPropertyValueString()
        {
            var saved = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
                var full = FullComponent();
                full.CodeLines = 1234567;
                var empty = new ComponentWithProperties();

                Assert.AreEqual("1,234,567", full.GetPropertyValueString("codeLines"));
                Assert.AreEqual("8.26", full.GetPropertyValueString("ratioCommentLinesCodeLines"));
                Assert.AreEqual("11.50", full.GetPropertyValueString("halsteadVolume"));
                Assert.AreEqual("15", full.GetPropertyValueString("essentialComplexity"));
                foreach (string prop in ComponentProps)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(full.GetPropertyValueString(prop)), prop);
                    Assert.AreEqual(string.Empty, empty.GetPropertyValueString(prop), prop);
                }
                Assert.AreEqual(string.Empty, full.GetPropertyValueString("unknown"));
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = saved;
            }
        }

        #endregion

        #region small DTO behaviours

        [TestMethod]
        public void RuleDetailsEqualityAndToString()
        {
            var a = new RuleDetails { Href = "h1", Key = 1, Name = "n" };
            var b = new RuleDetails { Href = "h1", Key = 2, Name = "other" };
            var noHref = new RuleDetails();
            Assert.AreEqual("1-n-h1", a.ToString());
            Assert.IsTrue(a.Equals(b));
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
            Assert.IsFalse(a.Equals(new RuleDetails { Href = "h2" }));
            Assert.IsFalse(a.Equals(noHref));
            Assert.IsFalse(noHref.Equals(a));
            Assert.IsFalse(a.Equals("h1"));
            Assert.AreEqual(string.Empty.GetHashCode(), noHref.GetHashCode());
        }

        [TestMethod]
        public void ResultReferenceEqualityUsesKey()
        {
            var a = new ResultReference { Key = 5, Name = "a" };
            var b = new ResultReference { Key = 5, Name = "b" };
            Assert.IsTrue(a.Equals(b));
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
            Assert.IsFalse(a.Equals(new ResultReference { Key = 6 }));
            Assert.IsFalse(a.Equals(5));
        }

        [TestMethod]
        public void CodeFileAndDeltaComponentParseHref()
        {
            var f = new CodeFile { Href = "x/local-sites/SITE1/file-contents/FILE9" };
            Assert.AreEqual("SITE1", f.GetSiteId());
            Assert.AreEqual("FILE9", f.GetFileId());
            var d = new DeltaComponent { Href = "AED/components/12345" };
            Assert.AreEqual("12345", d.GetComponentId());
        }

        [TestMethod]
        public void CastDateTimeSetterComputesLocalDate()
        {
            var d = new CastDate();
            d.Time = 0;
            Assert.AreEqual(0d, d.Time);
            Assert.IsNotNull(d.DateSnapShot);
            Assert.AreEqual(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).ToLocalTime(), d.DateSnapShot.Value);
            d.Time = null;
            Assert.IsNull(d.Time);
            Assert.IsNull(d.DateSnapShot);
        }

        [TestMethod]
        public void ExtendPackageProperties()
        {
            var p = new ExtendPackage { Id = "i", Description = "d", Version = "1.2.3" };
            Assert.AreEqual("i", p.Id);
            Assert.AreEqual("d", p.Description);
            Assert.AreEqual("1.2.3", p.Version);
        }

        #endregion
    }
}
