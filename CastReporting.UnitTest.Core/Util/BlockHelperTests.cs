using CastReporting.Reporting.Block.Graph;
using CastReporting.Reporting.Block.Table;
using CastReporting.Reporting.Block.Text;
using CastReporting.Reporting.Helper;
using CastReporting.Reporting.Builder.BlockProcessing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CastReporting.UnitTest.Util
{
    [TestClass]
    public class BlockHelperTests
    {
        [TestMethod]
        public void TestFindsTableBlock()
        {
            var block = BlockHelper.GetAssociatedBlockInstance<TableBlock>("GENERIC_TABLE");
            Assert.IsNotNull(block);
            Assert.IsInstanceOfType(block, typeof(GenericTable));
        }

        [TestMethod]
        public void TestFindsGraphBlock()
        {
            var block = BlockHelper.GetAssociatedBlockInstance<GraphBlock>("GENERIC_GRAPH");
            Assert.IsNotNull(block);
            Assert.IsInstanceOfType(block, typeof(GenericGraph));
        }

        [TestMethod]
        public void TestFindsTextBlock()
        {
            var block = BlockHelper.GetAssociatedBlockInstance<TextBlock>("CUSTOM_EXPRESSION");
            Assert.IsNotNull(block);
            Assert.IsInstanceOfType(block, typeof(CustomExpression));
        }

        [TestMethod]
        public void TestBlockTypeMustMatch()
        {
            Assert.IsNull(BlockHelper.GetAssociatedBlockInstance<TextBlock>("GENERIC_TABLE"), "a table block is not a text block");
            Assert.IsNull(BlockHelper.GetAssociatedBlockInstance<TableBlock>("GENERIC_GRAPH"));
        }

        [TestMethod]
        public void TestUnknownBlock()
        {
            Assert.IsNull(BlockHelper.GetAssociatedBlockInstance<TableBlock>("DOES_NOT_EXIST"));
            Assert.IsNull(BlockHelper.GetAssociatedBlockInstance<TableBlock>("generic_table"), "names are case sensitive");
        }

        [TestMethod]
        public void TestNewInstanceForEachCall()
        {
            var a = BlockHelper.GetAssociatedBlockInstance<TableBlock>("GENERIC_TABLE");
            var b = BlockHelper.GetAssociatedBlockInstance<TableBlock>("GENERIC_TABLE");
            Assert.AreNotSame(a, b, "a new instance is created for each call");
            Assert.AreEqual(a.GetType(), b.GetType());
        }
    }
}
