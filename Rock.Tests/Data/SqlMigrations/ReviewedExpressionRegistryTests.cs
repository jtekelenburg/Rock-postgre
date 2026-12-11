using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using Rock.Data.Database.PostgreSql;

namespace Rock.Tests.Data.SqlMigrations;

[TestClass]
public class ReviewedExpressionRegistryTests
{
    private static JObject Entry() => new JObject
    {
        ["schema"] = "dbo", ["table"] = "Probe", ["column"] = "Amount",
        ["status"] = "Approved", ["reviewer"] = "Test reviewer",
        ["evidence"] = "Test fixture", ["defaultExpression"] = "0"
    };

    private static PostgreSqlRockContextInventory.ReviewedExpressionRegistry Load(params JObject[] entries)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, new JObject
            {
                ["formatVersion"] = 1, ["rockVersion"] = "21.0.3",
                ["entries"] = new JArray(entries)
            }.ToString());
            return PostgreSqlRockContextInventory.LoadReviewedExpressions(path, new Version("21.0.3"));
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void ApprovedEntryResolvesAndIsConsumed()
    {
        var registry = Load(Entry());
        Assert.IsNull(registry.Resolve("dbo", "Probe", "amount"));
        Assert.AreEqual("0", registry.Resolve("dbo", "Probe", "Amount").Item1);
        registry.EnsureConsumed();
    }

    [TestMethod]
    public void UnmatchedEntryIsRejected()
    {
        var registry = Load(Entry());
        var exception = Assert.ThrowsExactly<InvalidDataException>(() => registry.EnsureConsumed());
        StringAssert.Contains(exception.Message, "dbo.Probe.Amount");
    }

    [TestMethod]
    public void DuplicateEntriesAreRejected()
    {
        Assert.ThrowsExactly<ArgumentException>(() => Load(Entry(), Entry()));
    }

    [TestMethod]
    public void UnapprovedEntryIsRejected()
    {
        var entry = Entry();
        entry["status"] = "PendingReview";
        Assert.ThrowsExactly<InvalidDataException>(() => Load(entry));
    }

    [TestMethod]
    public void MissingEvidenceIsRejected()
    {
        var entry = Entry();
        entry.Remove("evidence");
        Assert.ThrowsExactly<InvalidDataException>(() => Load(entry));
    }

    [TestMethod]
    public void ConflictingExpressionsAreRejected()
    {
        var entry = Entry();
        entry["generatedExpression"] = "1";
        Assert.ThrowsExactly<ArgumentException>(() => Load(entry));
    }
}
