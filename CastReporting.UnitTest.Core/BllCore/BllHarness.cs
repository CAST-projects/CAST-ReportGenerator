using CastReporting.BLL;
using CastReporting.Domain;
using CastReporting.Repositories;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;

namespace CastReporting.UnitTest.BllCore
{
    /// <summary>Installs fake repositories in the static BaseBLL repository cache.</summary>
    internal static class BllHarness
    {
        private static readonly FieldInfo CacheField = typeof(BaseBLL).GetField("_repoCache", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo KeyMethod = typeof(BaseBLL).GetMethod("GetCacheKey", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly FieldInfo ClientField = typeof(BaseBLL).GetField("Client", BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.FlattenHierarchy);

        public static WSConnection NewConnection(string url = "http://bll-fake.local:8080/CAST-RESTAPI", string login = "user", string pwd = "pwd")
        {
            return new WSConnection(url, login, pwd, "fake");
        }

        private static IDictionary Cache { get { return (IDictionary)CacheField.GetValue(null); } }

        public static BllFakeRepository Install(WSConnection connection)
        {
            var repo = new BllFakeRepository(connection);
            Cache[(string)KeyMethod.Invoke(null, new object[] { connection })] = repo;
            return repo;
        }

        public static void Reset()
        {
            Cache.Clear();
            if (ClientField != null) ClientField.SetValue(null, null);
        }
    }

    /// <summary>Backs up / restores the real settings file around tests that write it.</summary>
    internal sealed class BllSettingsGuard : IDisposable
    {
        private readonly string _path;
        private readonly byte[] _backup;
        private readonly Mutex _mutex;

        public BllSettingsGuard()
        {
            _mutex = new Mutex(false, "Global\\BllCoreSettingsGuard");
            _mutex.WaitOne();
            _path = Path.Combine(SettingsBLL.GetApplicationPath(), "CastReportingSetting.xml");
            _backup = File.Exists(_path) ? File.ReadAllBytes(_path) : null;
        }

        public void Dispose()
        {
            if (_backup != null) File.WriteAllBytes(_path, _backup);
            else if (File.Exists(_path)) File.Delete(_path);
            _mutex.ReleaseMutex();
            _mutex.Dispose();
        }
    }

    /// <summary>Tiny loopback HTTP server returning canned bodies by path.</summary>
    internal sealed class BllLoopbackServer : IDisposable
    {
        private readonly HttpListener _listener = new HttpListener();
        private readonly Thread _thread;
        public readonly Dictionary<string, string> Routes = new Dictionary<string, string>();
        public readonly string BaseUrl;

        public BllLoopbackServer()
        {
            int port = 0;
            for (int i = 0; i < 20; i++)
            {
                port = new Random(Guid.NewGuid().GetHashCode()).Next(20000, 60000);
                try
                {
                    _listener.Prefixes.Clear();
                    _listener.Prefixes.Add("http://127.0.0.1:" + port + "/");
                    _listener.Start();
                    break;
                }
                catch (HttpListenerException) { }
            }
            BaseUrl = "http://127.0.0.1:" + port;
            _thread = new Thread(Loop) { IsBackground = true };
            _thread.Start();
        }

        private void Loop()
        {
            while (_listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = _listener.GetContext(); }
                catch (Exception) { return; }
                string body;
                string path = ctx.Request.Url.AbsolutePath;
                if (Routes.TryGetValue(path, out body))
                {
                    var bytes = Encoding.UTF8.GetBytes(body);
                    ctx.Response.ContentType = "application/json";
                    ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                }
                else ctx.Response.StatusCode = 404;
                ctx.Response.Close();
            }
        }

        public void Dispose()
        {
            try { _listener.Stop(); _listener.Close(); } catch (Exception) { }
        }
    }
}
