using System;
using System.Threading;

namespace CastReporting.Mediation
{
    /// <summary>
    /// Limits the number of requests sent at the same time to the REST API, whatever the number of threads asking.
    /// </summary>
    public static class RequestThrottle
    {
        public const int DefaultLimit = 5;
        public const int MaxLimit = 10;

        private static int _limit = DefaultLimit;
        private static SemaphoreSlim _slots = new SemaphoreSlim(DefaultLimit);

        /// <summary>
        /// Maximum number of simultaneous requests, between 1 and MaxLimit. A value lower than 1 restores the default.
        /// To be set before the requests are sent.
        /// </summary>
        public static int Limit
        {
            get => _limit;
            set
            {
                int limit = value < 1 ? DefaultLimit : Math.Min(value, MaxLimit);
                if (limit == _limit) return;
                _limit = limit;
                _slots = new SemaphoreSlim(limit);
            }
        }

        /// <summary>
        /// Executes the request as soon as less than Limit requests are running.
        /// </summary>
        public static T Run<T>(Func<T> request)
        {
            SemaphoreSlim slots = _slots;
            slots.Wait();
            try
            {
                return request();
            }
            finally
            {
                slots.Release();
            }
        }
    }
}
