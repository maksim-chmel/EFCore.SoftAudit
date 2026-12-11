#if NET10_0_OR_GREATER
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace EFCore.SoftAudit.Tests.Sqlite;

/// <summary>EF Core 10: the soft-delete filter is a named filter that can be ignored on its own.</summary>
public sealed class NamedFilterTests : IDisposable
{
    private readonly SqliteDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public void SoftDeleteFilter_ShouldBeNamed_WhenEntityHasNoOtherFilter()
    {
        using var db = _db.Auditable();
        var filters = db.Model.FindEntityType(typeof(Customer))!.GetDeclaredQueryFilters();
        filters.Should().ContainSingle().Which.Key.Should().Be(SoftAuditDefaults.SoftDeleteFilterName);
    }

    [Fact]
    public void SoftDeleteFilter_ShouldBeNamed_ForPlainContextWithConvention()
    {
        using var db = _db.Plain();
        var filters = db.Model.FindEntityType(typeof(Customer))!.GetDeclaredQueryFilters();
        filters.Should().ContainSingle().Which.Key.Should().Be(SoftAuditDefaults.SoftDeleteFilterName);
    }

    [Fact]
    public void SoftDeleteFilter_ShouldBeCombinedIntoUnnamed_WhenUserAddedUnnamedFilter()
    {
        using var db = _db.Auditable();
        var filters = db.Model.FindEntityType(typeof(TenantDocument))!.GetDeclaredQueryFilters();
        filters.Should().ContainSingle().Which.IsAnonymous.Should().BeTrue();
    }

    [Fact]
    public void IgnoringOnlyTheNamedFilter_ShouldIncludeDeletedEntities()
    {
        using (var db = _db.Auditable())
        {
            db.Customers.AddRange(new Customer { Name = "kept" }, new Customer { Name = "gone" });
            db.SaveChanges();
            db.Customers.Remove(db.Customers.Single(c => c.Name == "gone"));
            db.SaveChanges();
        }

        using var check = _db.Auditable();
        check.Customers.Should().HaveCount(1);
        check.Customers.IgnoreQueryFilters([SoftAuditDefaults.SoftDeleteFilterName]).Should().HaveCount(2);
    }
}
#endif
