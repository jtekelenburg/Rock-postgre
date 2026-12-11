using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Rock.Data.Database.PostgreSql;

namespace Rock.PostgreSql.Spatial
{
    [TestClass]
    public class WkbTests
    {
        private static byte[] Point(bool little)
        {
            var bytes = new byte[21];
            bytes[0] = little ? (byte)1 : (byte)0;
            bytes[little ? 1 : 4] = 1;
            return bytes;
        }

        [TestMethod]
        public void AcceptsBothByteOrders()
        {
            PostgreSqlWkbValidator.Validate(Point(true));
            PostgreSqlWkbValidator.Validate(Point(false));
        }

        [TestMethod]
        public void RejectsTruncatedAndTrailingPayloads()
        {
            var bytes = Point(true);
            Array.Resize(ref bytes, 20);
            Assert.ThrowsException<FormatException>(() => PostgreSqlWkbValidator.Validate(bytes));
            bytes = Point(true);
            Array.Resize(ref bytes, 22);
            Assert.ThrowsException<FormatException>(() => PostgreSqlWkbValidator.Validate(bytes));
        }

        [TestMethod]
        public void RejectsInvalidTypeAndByteOrder()
        {
            var bytes = Point(true);
            bytes[1] = 8;
            Assert.ThrowsException<FormatException>(() => PostgreSqlWkbValidator.Validate(bytes));
            bytes = Point(true);
            bytes[0] = 2;
            Assert.ThrowsException<FormatException>(() => PostgreSqlWkbValidator.Validate(bytes));
        }

        [TestMethod]
        public void SpatialValueOwnsValidatedBytes()
        {
            var bytes = Point(true);
            var value = new PostgreSqlSpatialValue(bytes, 4326, true);
            bytes[0] = 2;
            var copy = value.GetWkb();
            copy[0] = 2;
            Assert.AreEqual((byte)1, value.GetWkb()[0]);
            Assert.AreEqual(4326, value.Srid);
            Assert.IsTrue(value.IsGeography);
        }
    }
}
