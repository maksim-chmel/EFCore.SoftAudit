using System.Linq.Expressions;
using EFCore.SoftAudit.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Query;

namespace EFCore.SoftAudit;

/// <summary>
/// Builds and applies the global query filter that hides soft-deleted entities.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Filters are applied to the root of each inheritance hierarchy, as EF Core requires. When only derived
/// types implement <see cref="ISoftDeletable"/>, the root filter checks the type first.</item>
/// <item>A query filter that is already configured on the entity is kept and combined with the soft-delete filter.</item>
/// <item>On EF Core 10, once the model is complete, the filter is named <see cref="SoftAuditDefaults.SoftDeleteFilterName"/>
/// unless the entity has another unnamed filter, in which case both are combined into the unnamed one.</item>
/// <item>Applying the filters more than once is safe.</item>
/// </list>
/// </remarks>
internal static class SoftDeleteQueryFilters
{
    /// <summary>Applies the filters while the model is being configured (from <c>OnModelCreating</c>).</summary>
    public static void Apply(IMutableModel model)
    {
        foreach (var entityType in model.GetEntityTypes().Where(IsHierarchyRoot).ToList())
        {
            var filter = BuildFilter(entityType);
            if (filter is not null)
                ApplyWhileConfiguring(new MutableTarget(entityType), filter);
        }
    }

    /// <summary>Applies the filters once the model is complete (from the finalizing convention).</summary>
    public static void Apply(IConventionModel model)
    {
        foreach (var entityType in model.GetEntityTypes().Where(IsHierarchyRoot).ToList())
        {
            var filter = BuildFilter(entityType);
            if (filter is not null)
                ApplyWhenFinalizing(new ConventionTarget(entityType), filter);
        }
    }

    private static bool IsHierarchyRoot(IReadOnlyEntityType entityType)
        => entityType.BaseType is null && !entityType.IsOwned();

    /// <summary>
    /// <c>x =&gt; x.IsDeleted == false</c> when the root implements <see cref="ISoftDeletable"/>; otherwise
    /// <c>x =&gt; !(x is T1) || ((T1)x).IsDeleted == false</c> for each topmost derived type that does.
    /// </summary>
    internal static LambdaExpression? BuildFilter(IReadOnlyEntityType root)
    {
        var parameter = Expression.Parameter(root.ClrType, "x");

        if (IsSoftDeletable(root.ClrType))
            return Expression.Lambda(IsNotDeleted(parameter), parameter);

        var topmostSoftDeletable = root.GetDerivedTypes()
            .Where(t => IsSoftDeletable(t.ClrType) && !IsSoftDeletable(t.BaseType!.ClrType))
            .Select(t => t.ClrType)
            .Distinct()
            .ToList();

        if (topmostSoftDeletable.Count == 0)
            return null;

        Expression? body = null;
        foreach (var type in topmostSoftDeletable)
        {
            var condition = Expression.OrElse(
                Expression.Not(Expression.TypeIs(parameter, type)),
                IsNotDeleted(Expression.Convert(parameter, type)));
            body = body is null ? condition : Expression.AndAlso(body, condition);
        }

        return Expression.Lambda(body!, parameter);
    }

    private static bool IsSoftDeletable(Type type) => typeof(ISoftDeletable).IsAssignableFrom(type);

    private static Expression IsNotDeleted(Expression instance)
        => Expression.Equal(
            Expression.Property(instance, nameof(ISoftDeletable.IsDeleted)),
            Expression.Constant(false));

    /// <summary>
    /// While the model is being configured, more filters may still follow. EF Core 10 throws when an unnamed and a
    /// named filter meet on one entity, and existing code commonly adds an unnamed filter after
    /// <c>base.OnModelCreating</c>. So use an unnamed filter here, as 1.2.x did, unless the entity already uses
    /// named filters.
    /// </summary>
    private static void ApplyWhileConfiguring(IFilterTarget target, LambdaExpression softDeleteFilter)
    {
#if NET10_0_OR_GREATER
        if (target.HasNamedFilters)
        {
            target.SetFilter(SoftAuditDefaults.SoftDeleteFilterName, softDeleteFilter);
            return;
        }
#endif
        AddToUnnamedFilter(target, softDeleteFilter);
    }

    /// <summary>
    /// Once the model is complete, nothing else changes the filters: combine with a filter the application set
    /// (it may have replaced ours), and on EF Core 10 turn a lone soft-delete filter into the named one.
    /// </summary>
    private static void ApplyWhenFinalizing(IFilterTarget target, LambdaExpression softDeleteFilter)
    {
#if NET10_0_OR_GREATER
        var unnamed = target.GetFilter(null);
        if (unnamed is null)
        {
            if (target.GetFilter(SoftAuditDefaults.SoftDeleteFilterName) is null)
                target.SetFilter(SoftAuditDefaults.SoftDeleteFilterName, softDeleteFilter);
            return;
        }

        if (IsExactly(unnamed, softDeleteFilter))
        {
            target.SetFilter(null, null);
            target.SetFilter(SoftAuditDefaults.SoftDeleteFilterName, softDeleteFilter);
            return;
        }
#endif
        AddToUnnamedFilter(target, softDeleteFilter);
    }

    private static void AddToUnnamedFilter(IFilterTarget target, LambdaExpression softDeleteFilter)
    {
        var existing = target.GetFilter(null);
        if (existing is null)
            target.SetFilter(null, softDeleteFilter);
        else if (!Contains(existing, softDeleteFilter))
            target.SetFilter(null, Combine(existing, softDeleteFilter));
    }

    private static LambdaExpression Combine(LambdaExpression existing, LambdaExpression addition)
    {
        var additionBody = ReplacingExpressionVisitor.Replace(
            addition.Parameters[0], existing.Parameters[0], addition.Body);
        return Expression.Lambda(Expression.AndAlso(existing.Body, additionBody), existing.Parameters);
    }

    /// <summary>Whether <paramref name="filter"/> already is, or already contains, <paramref name="softDeleteFilter"/>.</summary>
    private static bool Contains(LambdaExpression filter, LambdaExpression softDeleteFilter)
    {
        var expected = ReplacingExpressionVisitor.Replace(
            softDeleteFilter.Parameters[0], filter.Parameters[0], softDeleteFilter.Body);
        return ContainsCondition(filter.Body, expected);
    }

    private static bool IsExactly(LambdaExpression filter, LambdaExpression softDeleteFilter)
        => ExpressionEqualityComparer.Instance.Equals(
            filter.Body,
            ReplacingExpressionVisitor.Replace(softDeleteFilter.Parameters[0], filter.Parameters[0], softDeleteFilter.Body));

    private static bool ContainsCondition(Expression body, Expression expected)
        => ExpressionEqualityComparer.Instance.Equals(body, expected)
           || body is BinaryExpression { NodeType: ExpressionType.AndAlso } and
               && (ContainsCondition(and.Left, expected) || ContainsCondition(and.Right, expected));

    private interface IFilterTarget
    {
        LambdaExpression? GetFilter(string? name);
        void SetFilter(string? name, LambdaExpression? filter);
        bool HasNamedFilters { get; }
    }

#pragma warning disable CS0618 // The single-filter API is obsolete on EF Core 10, where it is not used.
    private sealed class MutableTarget(IMutableEntityType entityType) : IFilterTarget
    {
#if NET10_0_OR_GREATER
        public LambdaExpression? GetFilter(string? name) => entityType.FindDeclaredQueryFilter(name)?.Expression;
        public bool HasNamedFilters => entityType.GetDeclaredQueryFilters().Any(f => !f.IsAnonymous);
        public void SetFilter(string? name, LambdaExpression? filter)
        {
            if (name is null)
                entityType.SetQueryFilter(filter);
            else
                entityType.SetQueryFilter(name, filter);
        }
#else
        public LambdaExpression? GetFilter(string? name) => entityType.GetQueryFilter();
        public bool HasNamedFilters => false;
        public void SetFilter(string? name, LambdaExpression? filter) => entityType.SetQueryFilter(filter);
#endif
    }

    private sealed class ConventionTarget(IConventionEntityType entityType) : IFilterTarget
    {
#if NET10_0_OR_GREATER
        public LambdaExpression? GetFilter(string? name) => entityType.FindDeclaredQueryFilter(name)?.Expression;
        public bool HasNamedFilters => entityType.GetDeclaredQueryFilters().Any(f => !f.IsAnonymous);
        public void SetFilter(string? name, LambdaExpression? filter)
        {
            if (name is null)
                entityType.SetQueryFilter(filter);
            else
                entityType.SetQueryFilter(name, filter);
        }
#else
        public LambdaExpression? GetFilter(string? name) => entityType.GetQueryFilter();
        public bool HasNamedFilters => false;
        public void SetFilter(string? name, LambdaExpression? filter) => entityType.SetQueryFilter(filter);
#endif
    }
#pragma warning restore CS0618
}

/// <summary>
/// Model convention that applies the soft-delete query filters after <c>OnModelCreating</c> has run,
/// so filters configured by the application are combined with it rather than replacing it.
/// </summary>
internal sealed class SoftDeleteQueryFilterConvention : IModelFinalizingConvention
{
    public void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context)
        => SoftDeleteQueryFilters.Apply(modelBuilder.Metadata);
}

/// <summary>
/// Configures the global query filter that hides <see cref="ISoftDeletable"/> entities, for contexts that do not
/// derive from <c>AuditableDbContext</c>.
/// </summary>
public static class SoftDeleteModelBuilderExtensions
{
    /// <summary>
    /// Adds the soft-delete query filter to every <see cref="ISoftDeletable"/> entity in the model.
    /// Call it at the end of <c>OnModelCreating</c>.
    /// </summary>
    /// <remarks>
    /// Prefer <see cref="AddSoftDeleteQueryFilters"/> in <c>ConfigureConventions</c>: it runs after
    /// <c>OnModelCreating</c>, so the order of calls does not matter.
    /// </remarks>
    public static ModelBuilder ApplySoftDeleteQueryFilters(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        SoftDeleteQueryFilters.Apply(modelBuilder.Model);
        return modelBuilder;
    }

    /// <summary>
    /// Adds a convention that applies the soft-delete query filter to every <see cref="ISoftDeletable"/> entity
    /// once the model is built, combining it with any filter configured in <c>OnModelCreating</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    ///     => configurationBuilder.AddSoftDeleteQueryFilters();
    /// </code>
    /// </example>
    public static ModelConfigurationBuilder AddSoftDeleteQueryFilters(this ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);
        configurationBuilder.Conventions.Add(_ => new SoftDeleteQueryFilterConvention());
        return configurationBuilder;
    }
}
