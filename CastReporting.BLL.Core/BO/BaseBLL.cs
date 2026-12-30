/*
 *   Copyright (c) 2019 CAST
 *
 * Licensed under a custom license, Version 1.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License, accessible in the main project
 * source code: Empowerment.
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 *
 */
using Cast.Util.Log;
using CastReporting.Domain;
using CastReporting.Mediation;
using CastReporting.Mediation.Interfaces;
using CastReporting.Repositories;
using CastReporting.Repositories.Core.Repository;
using CastReporting.Repositories.Interfaces;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;

namespace CastReporting.BLL
{
    public abstract class BaseBLL : IDisposable
    {
        // <summary>
        //
        // </summary>
        protected WSConnection Connection { get; set; }
        private static readonly Dictionary<string, CastRepository> _repoCache = new Dictionary<string, CastRepository>();

        protected static ICastProxy Client;

        /// <summary>
        /// Number of requests sent at the same time to the REST API, set from the reporting parameters.
        /// The limit is enforced by RequestThrottle; the loops calling the API use as many threads.
        /// </summary>
        public static int ParallelRequests
        {
            get => RequestThrottle.Limit;
            set => RequestThrottle.Limit = value;
        }

        /// <summary>
        /// Runs the action for each item, ParallelRequests at a time. The repository must have been created before.
        /// </summary>
        protected static void RunInParallel<T>(IEnumerable<T> items, Action<T> action)
        {
            try
            {
                Parallel.ForEach(items.ToList(), new ParallelOptions { MaxDegreeOfParallelism = ParallelRequests }, action);
            }
            catch (AggregateException ex)
            {
                // callers expect the same exception as with a sequential loop
                ExceptionDispatchInfo.Capture(ex.InnerExceptions[0]).Throw();
            }
        }

        /// <summary>
        /// Runs the action for each item in parallel. An item failing with a WebException does not stop the others:
        /// the keys of the failed items are returned, in the order of the items.
        /// The repository must have been created before.
        /// </summary>
        protected static List<string> RunForEach<T>(IList<T> items, Func<T, string> key, Action<T> action)
        {
            bool[] failed = new bool[items.Count];
            RunInParallel(Enumerable.Range(0, items.Count), i =>
            {
                try
                {
                    action(items[i]);
                }
                catch (WebException ex)
                {
                    LogHelper.LogInfo(ex.Message);
                    failed[i] = true;
                }
            });
            return items.Where((item, i) => failed[i]).Select(key).Distinct().ToList();
        }

        /// <summary>
        /// Cache key of a repository. WSConnection.GetHashCode() only relies on the url, so the
        /// credentials must be part of the key: otherwise changing the user, the password or the
        /// api key for the same url would silently keep using the previous (cached) repository.
        /// </summary>
        private static string GetCacheKey(WSConnection connection)
        {
            if (connection == null) return "default";
            return string.Join("|",
                connection.Uri?.ToString(),
                connection.Login,
                connection.Password?.GetHashCode().ToString(),
                connection.ApiKey.ToString(),
                connection.ServerCertificateValidation.ToString());
        }

        /// <summary>
        /// Returns the cached value, or fetches it. A null value (e.g. the request failed) is not cached.
        /// </summary>
        protected static T GetCached<T>(ConcurrentDictionary<string, T> cache, string key, Func<T> fetch) where T : class
        {
            if (cache.TryGetValue(key, out T value)) return value;
            value = fetch();
            if (value != null) cache.TryAdd(key, value);
            return value;
        }

        protected ICastRepsitory GetRepository()
        {
            var key = GetCacheKey(Connection);
            if (!_repoCache.TryGetValue(key, out CastRepository repo))
            {
                repo = new CastRepository(Connection, null);
                _repoCache[key] = repo;
                Client = repo.GetClient();
            }
            return repo;
        }

        protected static ICastRepsitory GetRepository(WSConnection connection, bool dropCookie = false)
        {
            var key = GetCacheKey(connection);
            if (!_repoCache.TryGetValue(key, out CastRepository repo))
            {
                if (dropCookie)
                {
                    repo = new CastRepository(connection, null);
                } else
                {
                    repo = new CastRepository(connection, Client);
                }
                _repoCache[key] = repo;
                Client = repo.GetClient();
            }
            return repo;
        }

        protected static IExtendRepository GetExtendRepository(string url, string nugetKey)
        {
            if (string.IsNullOrEmpty(url))
            {
                url = "https://extend.castsoftware.com";
            }
            ExtendRepository extendRepo = new ExtendRepository(url, nugetKey);
            return extendRepo;
        }


        /// <summary>
        /// 
        /// </summary>
        protected BaseBLL()
        {
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="connection"></param>
        protected BaseBLL(WSConnection connection)
        {
            Connection = connection;
        }


        /// <summary>
        /// 
        /// </summary>
        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }
    }
}
