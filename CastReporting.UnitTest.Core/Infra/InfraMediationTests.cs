using CastReporting.Mediation;
using CastReporting.Mediation.Core;
using CastReporting.Mediation.Interfaces;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;

namespace CastReporting.UnitTest.Infra
{
    [TestClass]
    public class InfraMediationTests
    {
        private static T GetField<T>(object target, string name)
        {
            FieldInfo f = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(f, name);
            return (T)f.GetValue(target);
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo f = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(f, name);
            f.SetValue(target, value);
        }

        private static string FakeBasic(string login, string password)
        {
            return "Basic " + Convert.ToBase64String(Encoding.ASCII.GetBytes(login + ":" + password));
        }

        #region CastProxy authentication

        [TestMethod]
        public void BasicAuthenticationHeaderIsSent()
        {
            using (var server = new InfraHttpServer(ctx => InfraHttpServer.Write(ctx, 200, "{\"ok\":true}")))
            using (var proxy = new CastProxy("john", "pwd", false, true))
            {
                string body = proxy.DownloadString(server.BaseUrl + "/rest/ping", RequestComplexity.Standard);

                Assert.AreEqual("{\"ok\":true}", body);
                var req = server.Requests.Single();
                Assert.AreEqual("GET", req.Method);
                Assert.AreEqual("/rest/ping", req.PathAndQuery);
                Assert.AreEqual(FakeBasic("john", "pwd"), req.Headers["Authorization"]);
                Assert.IsNull(req.Headers["X-API-KEY"]);
                Assert.AreEqual("application/json", req.Headers["Accept"]);
                Assert.AreEqual("CAST-ReportGenerator", req.Headers["X-Client"]);
            }
        }

        [TestMethod]
        public void ApiKeyHeadersAreSentInsteadOfBasicAuth()
        {
            using (var server = new InfraHttpServer(ctx => InfraHttpServer.Write(ctx, 200, "\"pong\"")))
            using (var proxy = new CastProxy("user", "the-key", true, true))
            {
                proxy.DownloadString(new Uri(server.BaseUrl + "/rest/x"), RequestComplexity.Soft);

                var req = server.Requests.Single();
                Assert.AreEqual("the-key", req.Headers["X-API-KEY"]);
                Assert.AreEqual("user", req.Headers["X-API-USER"]);
                Assert.IsNull(req.Headers["Authorization"]);
            }
        }

        [TestMethod]
        public void ExistingCookiesDisableBasicAuthentication()
        {
            var cookies = new CookieContainer();
            cookies.Add(new Uri("http://127.0.0.1/"), new Cookie("JSESSIONID", "abc"));

            using (var server = new InfraHttpServer(ctx => InfraHttpServer.Write(ctx, 200, "{}")))
            using (var proxy = new CastProxy("u", "p", false, true, cookies))
            {
                Assert.AreSame(cookies, proxy.GetCookieContainer());
                proxy.DownloadString(server.BaseUrl + "/", RequestComplexity.Standard);
                var req = server.Requests.Single();
                Assert.IsNull(req.Headers["Authorization"]);
                Assert.AreEqual("JSESSIONID=abc", req.Headers["Cookie"]);
            }
        }

        [TestMethod]
        public void EmptyCookieContainerKeepsBasicAuthentication()
        {
            using (var server = new InfraHttpServer(ctx => InfraHttpServer.Write(ctx, 200, "{}")))
            using (var proxy = new CastProxy("u", "p", false, true, new CookieContainer()))
            {
                proxy.DownloadString(server.BaseUrl + "/", RequestComplexity.Standard);
                Assert.AreEqual(FakeBasic("u", "p"), server.Requests.Single().Headers["Authorization"]);
            }
        }

        [TestMethod]
        public void RemoveAuthenticationHeadersForBasicAndApiKey()
        {
            using (var server = new InfraHttpServer(ctx => InfraHttpServer.Write(ctx, 200, "{}")))
            {
                using (var basic = new CastProxy("u", "p", false, true))
                {
                    basic.RemoveAuthenticationHeaders();
                    basic.DownloadString(server.BaseUrl + "/a", RequestComplexity.Standard);
                }
                using (var key = new CastProxy("u", "k", true, true))
                {
                    key.RemoveAuthenticationHeaders();
                    key.DownloadString(server.BaseUrl + "/b", RequestComplexity.Standard);
                }
                foreach (var r in server.Requests)
                {
                    Assert.IsNull(r.Headers["Authorization"], r.PathAndQuery);
                    Assert.IsNull(r.Headers["X-API-KEY"], r.PathAndQuery);
                    Assert.IsNull(r.Headers["X-API-USER"], r.PathAndQuery);
                }
            }
        }

        [TestMethod]
        public void CertificateValidationCallbackFollowsConstructorFlag()
        {
            using (var strict = new CastProxy("u", "p", false, true))
            using (var lax = new CastProxy("u", "p", false, false))
            {
                var strictHandler = GetField<HttpClientHandler>(strict, "_httpClientHandler");
                var laxHandler = GetField<HttpClientHandler>(lax, "_httpClientHandler");
                Assert.IsNull(strictHandler.ServerCertificateCustomValidationCallback);
                Assert.IsNotNull(laxHandler.ServerCertificateCustomValidationCallback);
                Assert.IsTrue(laxHandler.ServerCertificateCustomValidationCallback(null, null, null, System.Net.Security.SslPolicyErrors.RemoteCertificateNameMismatch));
                Assert.IsTrue(strictHandler.AllowAutoRedirect);
                Assert.AreEqual(DecompressionMethods.GZip | DecompressionMethods.Deflate, strictHandler.AutomaticDecompression);
            }
        }

        [TestMethod]
        public void CookieContainerAccessors()
        {
            using (var proxy = new CastProxy("u", "p", false, true))
            {
                Assert.IsNotNull(proxy.GetCookieContainer());
                var other = new CookieContainer();
                proxy.SetCookieContainer(other);
                Assert.AreSame(other, proxy.GetCookieContainer());
            }
        }

        [TestMethod]
        public void SimplePropertiesCanBeSet()
        {
            using (var proxy = new CastProxy("u", "p", false, true))
            {
                Assert.IsFalse(proxy.HeadOnly);
                proxy.HeadOnly = true;
                Assert.IsTrue(proxy.HeadOnly);
                Assert.IsFalse(proxy.AutoRedirect);
                proxy.AutoRedirect = true;
                Assert.IsTrue(proxy.AutoRedirect);
                Assert.IsNull(proxy.Setup);
                Action<HttpRequestMessage> setup = r => { };
                proxy.Setup = setup;
                Assert.AreSame(setup, proxy.Setup);
            }
        }

        #endregion

        #region CastProxy timeouts

        [TestMethod]
        public void TimeoutDependsOnRequestComplexity()
        {
            using (var proxy = new CastProxy("u", "p", false, true))
            {
                Assert.AreEqual(3600000, proxy.Timeout, "standard");
                SetField(proxy, "_currentComplexity", RequestComplexity.Long);
                Assert.AreEqual(10800000, proxy.Timeout, "long");
                SetField(proxy, "_currentComplexity", RequestComplexity.Soft);
                Assert.AreEqual(1800000, proxy.Timeout, "soft");
                SetField(proxy, "_currentComplexity", RequestComplexity.None);
                Assert.AreEqual(3600000, proxy.Timeout, "none falls back to standard");
            }
        }

        [TestMethod]
        public void SlowServerEndsInTimeout()
        {
            using (var server = new InfraHttpServer(ctx => { Thread.Sleep(3000); InfraHttpServer.Write(ctx, 200, "late"); }))
            using (var proxy = new CastProxy("u", "p", false, true))
            {
                GetField<HttpClient>(proxy, "_httpClient").Timeout = TimeSpan.FromMilliseconds(300);
                Assert.ThrowsException<System.Threading.Tasks.TaskCanceledException>(
                    () => proxy.DownloadString(server.BaseUrl + "/slow", RequestComplexity.Standard));
            }
        }

        #endregion

        #region CastProxy downloads

        [TestMethod]
        public void NotFoundRaisesHttpRequestExceptionForJson()
        {
            using (var server = new InfraHttpServer(ctx => InfraHttpServer.Write(ctx, 404, "nope")))
            using (var proxy = new CastProxy("u", "p", false, true))
            {
                Assert.ThrowsException<HttpRequestException>(
                    () => proxy.DownloadString(server.BaseUrl + "/missing", RequestComplexity.Long));
            }
        }

        [TestMethod]
        public void ServerErrorRaisesHttpRequestException()
        {
            using (var server = new InfraHttpServer(ctx => InfraHttpServer.Write(ctx, 500, "kaboom")))
            using (var proxy = new CastProxy("u", "p", false, true))
            {
                Assert.ThrowsException<HttpRequestException>(
                    () => proxy.DownloadString(server.BaseUrl + "/err", RequestComplexity.Standard));
            }
        }

        [TestMethod]
        public void InvalidRelativeUrlIsRejected()
        {
            using (var proxy = new CastProxy("u", "p", false, true))
            {
                // relative URL without base address => InvalidOperationException (handled and rethrown by the proxy)
                Assert.ThrowsException<InvalidOperationException>(
                    () => proxy.DownloadString("relative/path", RequestComplexity.Standard));
            }
        }

        [TestMethod]
        public void DownloadTextReturnsBodyOrNull()
        {
            using (var server = new InfraHttpServer(ctx =>
            {
                if (ctx.Request.Url.AbsolutePath == "/text")
                    InfraHttpServer.Write(ctx, 200, "plain\nlines", "text/plain");
                else
                    InfraHttpServer.Write(ctx, 404, "no");
            }))
            using (var proxy = new CastProxy("u", "p", false, true))
            {
                Assert.AreEqual("plain\nlines", proxy.DownloadText(server.BaseUrl + "/text", RequestComplexity.Standard));
                Assert.AreEqual("text/plain", server.Requests.Last().Headers["Accept"]);
                Assert.IsNull(proxy.DownloadText(server.BaseUrl + "/absent", RequestComplexity.Standard));
            }
        }

        [TestMethod]
        public void DownloadCsvFallsBackToExcelMimeType()
        {
            using (var server = new InfraHttpServer(ctx =>
            {
                string accept = ctx.Request.Headers["Accept"];
                if (accept == "text/csv") InfraHttpServer.Write(ctx, 406, "unsupported");
                else if (accept == "application/vnd.ms-excel") InfraHttpServer.Write(ctx, 200, "a;b\n1;2", "application/vnd.ms-excel");
                else InfraHttpServer.Write(ctx, 400, "bad");
            }))
            using (var proxy = new CastProxy("u", "p", false, true))
            {
                Assert.AreEqual("a;b\n1;2", proxy.DownloadCsvString(server.BaseUrl + "/csv", RequestComplexity.Long));
                Assert.AreEqual(2, server.Requests.Count);
                Assert.AreEqual("text/csv", server.Requests[0].Headers["Accept"]);
                Assert.AreEqual("application/vnd.ms-excel", server.Requests[1].Headers["Accept"]);

                Assert.AreEqual("a;b\n1;2", proxy.DownloadCsvString(new Uri(server.BaseUrl + "/csv2"), RequestComplexity.Long));
            }
        }

        [TestMethod]
        public void DownloadCsvDirectSuccessAndDoubleFailure()
        {
            using (var ok = new InfraHttpServer(ctx => InfraHttpServer.Write(ctx, 200, "h\nv", "text/csv")))
            using (var proxy = new CastProxy("u", "p", false, true))
            {
                Assert.AreEqual("h\nv", proxy.DownloadCsvString(ok.BaseUrl + "/", RequestComplexity.Standard));
                Assert.AreEqual(1, ok.Requests.Count);
            }
            using (var ko = new InfraHttpServer(ctx => InfraHttpServer.Write(ctx, 404, "x")))
            using (var proxy = new CastProxy("u", "p", false, true))
            {
                Assert.ThrowsException<HttpRequestException>(
                    () => proxy.DownloadCsvString(ko.BaseUrl + "/", RequestComplexity.Standard));
                Assert.AreEqual(2, ko.Requests.Count, "both mime types are tried");
            }
        }

        [TestMethod]
        public void ChineseCultureSendsChineseAcceptLanguage()
        {
            var original = Thread.CurrentThread.CurrentCulture;
            try
            {
                using (var server = new InfraHttpServer(ctx => InfraHttpServer.Write(ctx, 200, "{}")))
                using (var proxy = new CastProxy("u", "p", false, true))
                {
                    Thread.CurrentThread.CurrentCulture = new CultureInfo("zh-Hans");
                    Assert.AreEqual("zh-Hans", Thread.CurrentThread.CurrentCulture.Name);
                    proxy.DownloadString(server.BaseUrl + "/", RequestComplexity.Standard);
                    Thread.CurrentThread.CurrentCulture = new CultureInfo("fr-FR");
                    proxy.DownloadString(server.BaseUrl + "/", RequestComplexity.Standard);

                    Assert.AreEqual("zh", server.Requests[0].Headers["Accept-Language"]);
                    Assert.AreEqual("en", server.Requests[1].Headers["Accept-Language"]);
                }
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = original;
            }
        }

        [TestMethod]
        public void GzipResponsesAreDecompressed()
        {
            using (var server = new InfraHttpServer(ctx =>
            {
                byte[] raw = Encoding.UTF8.GetBytes("{\"compressed\":true}");
                using (var ms = new MemoryStream())
                {
                    using (var gz = new GZipStream(ms, CompressionMode.Compress, true)) gz.Write(raw, 0, raw.Length);
                    byte[] zipped = ms.ToArray();
                    ctx.Response.StatusCode = 200;
                    ctx.Response.AddHeader("Content-Encoding", "gzip");
                    ctx.Response.ContentLength64 = zipped.Length;
                    ctx.Response.OutputStream.Write(zipped, 0, zipped.Length);
                }
            }))
            using (var proxy = new CastProxy("u", "p", false, true))
            {
                Assert.AreEqual("{\"compressed\":true}", proxy.DownloadString(server.BaseUrl + "/gz", RequestComplexity.Standard));
            }
        }

        [TestMethod]
        public void RedirectsAreFollowedByDefault()
        {
            using (var server = new InfraHttpServer(ctx =>
            {
                if (ctx.Request.Url.AbsolutePath == "/start")
                {
                    ctx.Response.StatusCode = 302;
                    ctx.Response.RedirectLocation = "/final";
                }
                else InfraHttpServer.Write(ctx, 200, "\"arrived\"");
            }))
            using (var proxy = new CastProxy("u", "p", false, true))
            {
                Assert.AreEqual("\"arrived\"", proxy.DownloadString(server.BaseUrl + "/start", RequestComplexity.Standard));
            }
        }

        [TestMethod]
        public void RedirectsCanBeDisabled()
        {
            using (var server = new InfraHttpServer(ctx =>
            {
                ctx.Response.StatusCode = 302;
                ctx.Response.RedirectLocation = "/final";
            }))
            using (var proxy = new CastProxy("u", "p", false, true, null, false))
            {
                // a 302 is not a success status => EnsureSuccessStatusCode fails
                Assert.ThrowsException<HttpRequestException>(
                    () => proxy.DownloadString(server.BaseUrl + "/start", RequestComplexity.Standard));
            }
        }

        #endregion

        #region CastProxy last-request information

        [TestMethod]
        public void LastRequestInformationWithoutRequest()
        {
            using (var proxy = new CastProxy("u", "p", false, true))
            {
                Assert.AreEqual(HttpStatusCode.Gone, proxy.StatusCode);
                Assert.IsNull(proxy.GetHeaderValue("Anything"));
                Assert.IsNull(proxy.Cookies);
                Assert.IsNull(proxy.Location);
            }
        }

        [TestMethod]
        public void LastRequestInformationWithPendingRequest()
        {
            using (var server = new InfraHttpServer(ctx =>
            {
                ctx.Response.StatusCode = 302;
                ctx.Response.RedirectLocation = "/elsewhere";
                ctx.Response.AddHeader("Set-Cookie", "SESSION=xyz; Path=/");
            }))
            using (var proxy = new CastProxy("u", "p", false, true, null, false))
            {
                // the proxy stores the last successful request; inject a fresh one
                SetField(proxy, "_request", new HttpRequestMessage(HttpMethod.Get, server.BaseUrl + "/probe"));
                Assert.AreEqual(HttpStatusCode.Redirect, proxy.StatusCode);
            }
            using (var server = new InfraHttpServer(ctx =>
            {
                ctx.Response.StatusCode = 302;
                ctx.Response.RedirectLocation = "/elsewhere";
                ctx.Response.AddHeader("Set-Cookie", "SESSION=xyz; Path=/");
            }))
            using (var proxy = new CastProxy("u", "p", false, true, null, false))
            {
                SetField(proxy, "_request", new HttpRequestMessage(HttpMethod.Get, server.BaseUrl + "/probe"));
                StringAssert.StartsWith(proxy.Cookies, "SESSION=xyz");
            }
            using (var server = new InfraHttpServer(ctx =>
            {
                ctx.Response.StatusCode = 302;
                ctx.Response.RedirectLocation = "/elsewhere";
            }))
            using (var proxy = new CastProxy("u", "p", false, true, null, false))
            {
                SetField(proxy, "_request", new HttpRequestMessage(HttpMethod.Get, server.BaseUrl + "/probe"));
                StringAssert.EndsWith(proxy.Location, "/elsewhere");
                SetField(proxy, "_request", new HttpRequestMessage(HttpMethod.Get, server.BaseUrl + "/probe"));
                Assert.IsNull(proxy.GetHeaderValue("X-Not-There"));
            }
        }

        #endregion

        #region ExtendProxy

        [TestMethod]
        public void ExtendProxyDownloadsPackageInformationWithApiKey()
        {
            using (var server = new InfraHttpServer(ctx => InfraHttpServer.Write(ctx, 200, "{\"version\":\"1.2.3\"}")))
            using (var proxy = new ExtendProxy("nuget-key"))
            {
                string json = proxy.DownloadPackageInformation(server.BaseUrl + "/api/package/x/latest");
                Assert.AreEqual("{\"version\":\"1.2.3\"}", json);
                Assert.AreEqual("nuget-key", server.Requests.Single().Headers["x-nuget-apikey"]);
            }
        }

        [TestMethod]
        public void ExtendProxyPackageInformationErrorsPropagate()
        {
            using (var server = new InfraHttpServer(ctx => InfraHttpServer.Write(ctx, 404, "no")))
            using (var proxy = new ExtendProxy("k"))
            {
                Assert.ThrowsException<HttpRequestException>(
                    () => proxy.DownloadPackageInformation(server.BaseUrl + "/nothing"));
            }
        }

        [TestMethod]
        public void ExtendProxyDownloadsExtensionToFile()
        {
            byte[] payload = Enumerable.Range(0, 5000).Select(i => (byte)(i % 251)).ToArray();
            string target = Path.Combine(Path.GetTempPath(), "infra_ext_" + Guid.NewGuid().ToString("N") + ".nupkg");
            try
            {
                using (var server = new InfraHttpServer(ctx =>
                {
                    ctx.Response.StatusCode = 200;
                    ctx.Response.ContentType = "application/octet-stream";
                    ctx.Response.ContentLength64 = payload.Length;
                    ctx.Response.OutputStream.Write(payload, 0, payload.Length);
                }))
                using (var proxy = new ExtendProxy("k"))
                {
                    // pre-existing content must be replaced (FileMode.Create)
                    File.WriteAllText(target, "old content that is longer than nothing");
                    proxy.DownloadExtension(server.BaseUrl + "/api/package/download/x/1.0", target);
                    CollectionAssert.AreEqual(payload, File.ReadAllBytes(target));
                }
            }
            finally
            {
                if (File.Exists(target)) File.Delete(target);
            }
        }

        [TestMethod]
        public void ExtendProxyDownloadExtensionFailureLeavesNoFile()
        {
            string target = Path.Combine(Path.GetTempPath(), "infra_ext_" + Guid.NewGuid().ToString("N") + ".nupkg");
            try
            {
                using (var server = new InfraHttpServer(ctx => InfraHttpServer.Write(ctx, 500, "err")))
                using (var proxy = new ExtendProxy("k"))
                {
                    Assert.ThrowsException<HttpRequestException>(
                        () => proxy.DownloadExtension(server.BaseUrl + "/boom", target));
                    Assert.IsFalse(File.Exists(target));
                }
            }
            finally
            {
                if (File.Exists(target)) File.Delete(target);
            }
        }

        [TestMethod]
        public void ExtendProxyDisposeIsIdempotentlyUsable()
        {
            var proxy = new ExtendProxy("k");
            proxy.Dispose();
            Assert.ThrowsException<ObjectDisposedException>(() => proxy.DownloadPackageInformation("http://127.0.0.1:1/x"));
        }

        #endregion
    }
}
