using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace CastReporting.UnitTest.Infra
{
    /// <summary>
    /// Captured request seen by the in-process <see cref="InfraHttpServer"/>.
    /// </summary>
    internal sealed class InfraRecordedRequest
    {
        public string Method;
        public string PathAndQuery;
        public System.Collections.Specialized.NameValueCollection Headers;
    }

    /// <summary>
    /// Minimal in-process HTTP server bound to 127.0.0.1 on a random free port.
    /// Tests give it a handler that fills the response; every request is recorded.
    /// </summary>
    internal sealed class InfraHttpServer : IDisposable
    {
        private readonly HttpListener _listener = new HttpListener();
        private readonly Thread _thread;
        private readonly Action<HttpListenerContext> _handler;
        private readonly object _lock = new object();
        private readonly List<InfraRecordedRequest> _requests = new List<InfraRecordedRequest>();
        private volatile bool _stopping;

        public string BaseUrl { get; private set; }

        public InfraHttpServer(Action<HttpListenerContext> handler)
        {
            _handler = handler;
            Exception last = null;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                int port = GetFreePort();
                try
                {
                    _listener.Prefixes.Clear();
                    _listener.Prefixes.Add("http://127.0.0.1:" + port + "/");
                    _listener.Start();
                    BaseUrl = "http://127.0.0.1:" + port;
                    last = null;
                    break;
                }
                catch (HttpListenerException ex)
                {
                    last = ex;
                }
            }
            if (last != null) throw last;

            _thread = new Thread(Loop) { IsBackground = true, Name = "InfraHttpServer" };
            _thread.Start();
        }

        private static int GetFreePort()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            try { return ((IPEndPoint)l.LocalEndpoint).Port; }
            finally { l.Stop(); }
        }

        public IList<InfraRecordedRequest> Requests
        {
            get { lock (_lock) return new List<InfraRecordedRequest>(_requests); }
        }

        private void Loop()
        {
            while (!_stopping)
            {
                HttpListenerContext ctx;
                try { ctx = _listener.GetContext(); }
                catch (Exception) { return; }

                // handle each request on its own thread so that a slow handler (timeout tests) does not block the loop
                ThreadPool.QueueUserWorkItem(_ => Handle(ctx));
            }
        }

        private void Handle(HttpListenerContext ctx)
        {
            lock (_lock)
            {
                _requests.Add(new InfraRecordedRequest
                {
                    Method = ctx.Request.HttpMethod,
                    PathAndQuery = ctx.Request.Url.PathAndQuery,
                    Headers = ctx.Request.Headers
                });
            }
            try
            {
                _handler(ctx);
            }
            catch (Exception)
            {
                try { ctx.Response.StatusCode = 500; } catch (Exception) { /* response already sent */ }
            }
            finally
            {
                try { ctx.Response.Close(); } catch (Exception) { /* client went away */ }
            }
        }

        public static void Write(HttpListenerContext ctx, int status, string body, string contentType = "application/json")
        {
            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = contentType;
            byte[] bytes = Encoding.UTF8.GetBytes(body ?? string.Empty);
            ctx.Response.ContentLength64 = bytes.Length;
            ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
        }

        public void Dispose()
        {
            _stopping = true;
            try { _listener.Close(); } catch (Exception) { /* already closed */ }
        }
    }
}
