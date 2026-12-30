using Cast.Util.Log;
using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Repository.Hierarchy;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;

namespace CastReporting.UnitTest.Util
{
    [TestClass]
    public class LogHelperTests
    {
        private MemoryAppender _appender;
        private Hierarchy _repository;
        private Level _previousLevel;

        [TestInitialize]
        public void Init()
        {
            _repository = (Hierarchy)LogManager.GetRepository(typeof(LogHelper).Assembly);
            _appender = new MemoryAppender();
            _previousLevel = _repository.Root.Level;
            _repository.Root.AddAppender(_appender);
            _repository.Root.Level = Level.All;
            _repository.Configured = true;
        }

        [TestCleanup]
        public void Cleanup()
        {
            _repository.Root.RemoveAppender(_appender);
            _repository.Root.Level = _previousLevel;
        }

        private LoggingEvent[] Events()
        {
            return _appender.GetEvents();
        }

        [TestMethod]
        public void TestEachLevelIsLogged()
        {
            LogHelper.LogDebug("d");
            LogHelper.LogInfo("i");
            LogHelper.LogWarn("w");
            LogHelper.LogError("e");
            LogHelper.LogFatal("f");

            var events = Events();
            CollectionAssert.AreEqual(new[] { "d", "i", "w", "e", "f" }, events.Select(_ => _.RenderedMessage).ToArray());
            CollectionAssert.AreEqual(new[] { Level.Debug, Level.Info, Level.Warn, Level.Error, Level.Fatal }, events.Select(_ => _.Level).ToArray());
            Assert.IsTrue(events.All(_ => _.LoggerName == typeof(LogHelper).FullName));
        }

        [TestMethod]
        public void TestExceptionIsAttached()
        {
            var ex = new InvalidOperationException("boom");
            LogHelper.LogDebug("d", ex);
            LogHelper.LogInfo("i", ex);
            LogHelper.LogWarn("w", ex);
            LogHelper.LogError("e", ex);

            var events = Events();
            Assert.AreEqual(4, events.Length);
            Assert.IsTrue(events.All(_ => ReferenceEquals(_.ExceptionObject, ex)));
        }

        [TestMethod]
        public void TestFormatOverloads()
        {
            LogHelper.LogDebugFormat("d {0}", 1);
            LogHelper.LogDebugFormat("d {0} {1}", 1, 2);
            LogHelper.LogDebugFormat("d {0} {1} {2}", 1, 2, 3);
            LogHelper.LogDebugFormat("d {0} {1} {2} {3}", 1, 2, 3, 4);
            LogHelper.LogInfoFormat("i {0}", "a");
            LogHelper.LogInfoFormat("i {0} {1}", "a", "b");
            LogHelper.LogInfoFormat("i {0} {1} {2}", "a", "b", "c");
            LogHelper.LogInfoFormat("i {0} {1} {2} {3}", "a", "b", "c", "d");
            LogHelper.LogWarnFormat("w {0}", "a");
            LogHelper.LogWarnFormat("w {0} {1}", "a", "b");
            LogHelper.LogWarnFormat("w {0} {1} {2}", "a", "b", "c");
            LogHelper.LogWarnFormat("w {0} {1} {2} {3}", "a", "b", "c", "d");
            LogHelper.LogErrorFormat("e {0}", "a");
            LogHelper.LogErrorFormat("e {0} {1}", "a", "b");
            LogHelper.LogErrorFormat("e {0} {1} {2}", "a", "b", "c");
            LogHelper.LogErrorFormat("e {0} {1} {2} {3}", "a", "b", "c", "d");

            var messages = Events().Select(_ => _.RenderedMessage).ToArray();
            CollectionAssert.AreEqual(new[]
            {
                "d 1", "d 1 2", "d 1 2 3", "d 1 2 3 4",
                "i a", "i a b", "i a b c", "i a b c d",
                "w a", "w a b", "w a b c", "w a b c d",
                "e a", "e a b", "e a b c", "e a b c d"
            }, messages);
        }

        [TestMethod]
        public void TestFatalOverloads()
        {
            var ex = new InvalidOperationException("boom");
            LogHelper.LogFatal("f", ex);
            LogHelper.LogFatalFormat("f {0}", 1);
            LogHelper.LogFatalFormat("f {0} {1}", 1, 2);
            LogHelper.LogFatalFormat("f {0} {1} {2}", 1, 2, 3);
            LogHelper.LogFatalFormat("f {0} {1} {2} {3}", 1, 2, 3, 4);

            var events = Events();
            CollectionAssert.AreEqual(new[] { "f", "f 1", "f 1 2", "f 1 2 3", "f 1 2 3 4" }, events.Select(_ => _.RenderedMessage).ToArray());
            Assert.IsTrue(events.All(_ => _.Level == Level.Fatal));
            Assert.AreSame(ex, events[0].ExceptionObject);
        }

        [TestMethod]
        public void TestFlushLogFlushesBufferedAppenders()
        {
            var buffered = new BufferingForwardingAppender { BufferSize = 10, Lossy = false };
            var target = new MemoryAppender();
            buffered.AddAppender(target);
            buffered.ActivateOptions();
            var logger = (Logger)LogManager.GetLogger(typeof(LogHelper)).Logger; // FlushLog only looks at the appenders of the LogHelper logger itself
            logger.AddAppender(buffered);
            try
            {
                LogHelper.LogInfo("buffered");
                LogHelper.FlushLog();
                Assert.AreEqual(1, target.GetEvents().Length, "the event reaches the target after the flush");
            }
            finally
            {
                logger.RemoveAppender(buffered);
            }
        }

        [TestMethod]
        public void TestClassCannotBeInstantiatedFromOutside()
        {
            Assert.AreEqual(0, typeof(LogHelper).GetConstructors().Length);
            Assert.IsNotNull(Activator.CreateInstance(typeof(LogHelper), true));
        }

        [TestMethod]
        public void TestSetPathLogSetsTheGlobalProperties()
        {
            var path = System.IO.Path.GetTempPath();
            LogHelper.SetPathLog(path);
            Assert.AreEqual("ReportGenerator", GlobalContext.Properties["APPNAME"]);
            Assert.AreEqual(path, GlobalContext.Properties["LOGPATH"]);
            Assert.AreEqual(DateTime.Today.ToString("yyyyMMdd"), GlobalContext.Properties["DATE"]);
        }

        [TestMethod]
        public void TestLevelFiltering()
        {
            _repository.Root.Level = Level.Warn;
            LogHelper.LogDebug("hidden");
            LogHelper.LogInfo("hidden");
            LogHelper.LogWarn("shown");
            var events = Events();
            Assert.AreEqual(1, events.Length);
            Assert.AreEqual("shown", events[0].RenderedMessage);
        }
    }
}
