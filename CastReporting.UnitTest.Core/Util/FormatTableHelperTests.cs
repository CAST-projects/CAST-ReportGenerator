using CastReporting.Reporting.Helper;
using CastReporting.Reporting.ReportingModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Drawing;

namespace CastReporting.UnitTest.Util
{
    [TestClass]
    public class FormatTableHelperTests
    {
        [TestMethod]
        public void TestFormatColor()
        {
            Assert.AreEqual(Color.Gainsboro, FormatTableHelper.FormatColor("Gainsboro"));
            Assert.AreEqual(Color.Lavender, FormatTableHelper.FormatColor("Lavender"));
            Assert.AreEqual(Color.LightYellow, FormatTableHelper.FormatColor("LightYellow"));
            Assert.AreEqual(Color.Beige, FormatTableHelper.FormatColor("Beige"));
            Assert.AreEqual(Color.Gray, FormatTableHelper.FormatColor("Gray"));
            Assert.AreEqual(Color.LightGray, FormatTableHelper.FormatColor("LightGrey"));
            Assert.AreEqual(Color.MintCream, FormatTableHelper.FormatColor("MintCream"));
            Assert.AreEqual(Color.BlanchedAlmond, FormatTableHelper.FormatColor("BlanchedAlmond"));
        }

        [TestMethod]
        public void TestFormatColorUnknownIsWhite()
        {
            Assert.AreEqual(Color.White, FormatTableHelper.FormatColor("White"));
            Assert.AreEqual(Color.White, FormatTableHelper.FormatColor("Unknown"));
            Assert.AreEqual(Color.White, FormatTableHelper.FormatColor(null));
        }

        [TestMethod]
        public void TestAddGrayOrBoldDetail()
        {
            var props = new List<CellAttributes>();
            FormatTableHelper.AddGrayOrBold(true, props, 3, 0);
            Assert.AreEqual(1, props.Count);
            Assert.AreEqual(3, props[0].Index);
            Assert.AreEqual("LightGrey", props[0].BackgroundColor);
            Assert.AreEqual("bold", props[0].Effect);
        }

        [TestMethod]
        public void TestAddGrayOrBoldWithViolations()
        {
            var props = new List<CellAttributes>();
            FormatTableHelper.AddGrayOrBold(false, props, 4, 2);
            Assert.AreEqual(1, props.Count);
            Assert.AreEqual(4, props[0].Index);
            Assert.AreEqual("Beige", props[0].BackgroundColor);
            Assert.AreEqual(string.Empty, props[0].Effect);
        }

        [TestMethod]
        public void TestAddGrayOrBoldNothing()
        {
            var props = new List<CellAttributes>();
            FormatTableHelper.AddGrayOrBold(false, props, 4, 0);
            FormatTableHelper.AddGrayOrBold(false, props, 4, null);
            Assert.AreEqual(0, props.Count);
        }

        [TestMethod]
        public void TestAddGrayAndBold()
        {
            var props = new List<CellAttributes>();
            FormatTableHelper.AddGrayAndBold(props, 7);
            Assert.AreEqual(1, props.Count);
            Assert.AreEqual(7, props[0].Index);
            Assert.AreEqual("LightGrey", props[0].BackgroundColor);
            Assert.AreEqual("bold", props[0].Effect);
        }

        [TestMethod]
        public void TestAddColorsIfCondition()
        {
            var props = new List<CellAttributes>();
            FormatTableHelper.AddColorsIfCondition(true, props, 1, "Beige", "Gray");
            FormatTableHelper.AddColorsIfCondition(false, props, 2, "Beige", "Gray");
            Assert.AreEqual(2, props.Count);
            Assert.AreEqual("Beige", props[0].BackgroundColor);
            Assert.AreEqual(1, props[0].Index);
            Assert.AreEqual("Gray", props[1].BackgroundColor);
            Assert.AreEqual(2, props[1].Index);
        }

        [TestMethod]
        public void TestLimitReached()
        {
            Assert.IsFalse(FormatTableHelper.limitReached(8, 4, -1), "no limit");
            Assert.IsFalse(FormatTableHelper.limitReached(4, 4, 2));
            Assert.IsTrue(FormatTableHelper.limitReached(8, 4, 2));
            Assert.IsTrue(FormatTableHelper.limitReached(12, 4, 2));
            Assert.IsTrue(FormatTableHelper.limitReached(0, 4, 0));
        }
    }
}
