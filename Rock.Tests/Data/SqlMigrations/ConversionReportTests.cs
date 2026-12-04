using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using Rock.Data.Database.PostgreSql;

namespace Rock.Tests.Data.SqlMigrations
{
    [TestClass]
    public class ConversionReportTests
    {
        [TestMethod]
        public void ReportCountsTypesAndReviewItems()
        {
            var tables = JArray.Parse(@"[{""schema"":""dbo"",""table"":""Probe"",""requiresStorageQueryReview"":true,""columns"":[
                {""name"":""Id"",""candidatePostgreSqlType"":""integer"",""reviewReasons"":[]},
                {""name"":""OtherId"",""candidatePostgreSqlType"":""integer"",""reviewReasons"":[]},
                {""name"":""Special"",""candidatePostgreSqlType"":null,""reviewReasons"":[""Unsupported"",""Concurrency""]}
            ]}]");
            var report = PostgreSqlRockContextInventory.BuildReviewReport(tables);
            Assert.AreEqual(1, (int)report["tableCount"]);
            Assert.AreEqual(3, (int)report["columnCount"]);
            Assert.AreEqual(2, (int)report["candidateTypeDistribution"]["integer"]);
            Assert.AreEqual(1, (int)report["candidateTypeDistribution"]["(unsupported)"]);
            Assert.AreEqual(2, (int)report["reviewItemCount"]);
            Assert.AreEqual(2, ((JArray)report["reviewItems"][1]["reasons"]).Count);
            Assert.AreEqual("PendingReview", (string)report["reviewItems"][0]["status"]);
            Assert.IsFalse((bool)report["baselineCertified"]);
        }

        [TestMethod]
        public void EmptyModelIsRejected()
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => PostgreSqlRockContextInventory.BuildReviewReport(new JArray()));
        }
    }
}
