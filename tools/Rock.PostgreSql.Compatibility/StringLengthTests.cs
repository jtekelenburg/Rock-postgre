using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Rock.Data.Database.PostgreSql;

namespace Rock.PostgreSql.Compatibility
{
    [TestClass]
    public class StringLengthTests
    {
        [TestMethod]
        public void MaxFacetsMapToText()
        {
            foreach (int? length in new int?[] { null, -1, 1073741823, int.MaxValue })
                Assert.AreEqual("text", PostgreSqlSchemaTypeMapper.Map(typeof(string), length));
        }

        [TestMethod]
        public void BoundedLengthsRemainBounded()
        {
            Assert.AreEqual("varchar(100)", PostgreSqlSchemaTypeMapper.Map(typeof(string), 100));
            Assert.AreEqual("varchar(10485760)", PostgreSqlSchemaTypeMapper.Map(typeof(string), 10485760));
        }

        [TestMethod]
        public void OversizedLengthsRequireReview()
        {
            Assert.ThrowsException<NotSupportedException>(() => PostgreSqlSchemaTypeMapper.Map(typeof(string), 10485761));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => PostgreSqlSchemaTypeMapper.Map(typeof(string), 0));
        }
    }
}
