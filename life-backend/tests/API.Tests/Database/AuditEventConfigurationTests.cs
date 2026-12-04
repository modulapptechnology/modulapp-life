using Life.Domain.Audit;
using Life.Domain.Common;
using Life.Domain.Users;
using Life.Domain.Workspaces;
using Life.Persistence;
using Life.Persistence.Auditing;
using Life.Persistence.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Life.API.Tests.Database;

public class AuditEventConfigurationTests
{
    private static readonly DateTime _now = new(2026, 12, 4, 15, 0, 0, DateTimeKind.Utc);

    private static IEntityType GetAuditEventType(LifeDbContext context)
    {
        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(AuditEvent))!;
    }

    private static AuditEvent NewStoredEvent()
    {
        return new AuditEvent
        {
            Id = Guid.NewGuid(),
            OccurredAt = _now,
            Action = AuditAction.LoginSucceeded,
            ResourceType = AuditResourceType.User,
            Outcome = AuditOutcome.Succeeded,
        };
    }

    [Fact]
    public void Model_WhenAuditEventsAreMapped_DoesNotUseSoftDeletionNorTheBaseEntity()
    {
        using var context = SampleDbContext.Create();

        var entityType = GetAuditEventType(context);

        Assert.Equal(
            (false, 0),
            (typeof(BaseEntity).IsAssignableFrom(entityType.ClrType), entityType.GetDeclaredQueryFilters().Count));
    }

    [Fact]
    public void Model_WhenAuditEventsAreMapped_RestrictsTheDeletionOfTheActorAndTheWorkspace()
    {
        using var context = SampleDbContext.Create();

        var entityType = GetAuditEventType(context);
        var relations = entityType.GetForeignKeys()
            .Select(foreignKey => (foreignKey.PrincipalEntityType.ClrType, foreignKey.IsRequired, foreignKey.DeleteBehavior))
            .OrderBy(item => item.ClrType.Name);

        Assert.Equal(
            [(typeof(User), false, DeleteBehavior.Restrict), (typeof(Workspace), false, DeleteBehavior.Restrict)],
            relations);
    }

    [Fact]
    public void Model_WhenAuditEventsAreMapped_LimitsTheCorrelationIdAndChecksEveryEnum()
    {
        using var context = SampleDbContext.Create();

        var entityType = GetAuditEventType(context);
        var checks = string.Join(",", entityType.GetCheckConstraints().Select(check => check.Name).Order());

        Assert.Equal(
            (AuditEvent.CorrelationIdMaxLength, "CK_AuditEvents_Action,CK_AuditEvents_Outcome,CK_AuditEvents_ResourceType"),
            (entityType.FindProperty(nameof(AuditEvent.CorrelationId))!.GetMaxLength(), checks));
    }

    [Fact]
    public void Apply_WhenAnAuditEventIsAdded_AllowsIt()
    {
        using var context = SampleDbContext.Create();
        context.Add(NewStoredEvent());

        var apply = () => EntityAuditing.Apply(context.ChangeTracker, _now);

        Assert.Null(Record.Exception(apply));
    }

    [Fact]
    public void Apply_WhenAnAuditEventIsDeleted_RejectsIt()
    {
        using var context = SampleDbContext.Create();
        context.Attach(NewStoredEvent()).State = EntityState.Deleted;

        var apply = () => EntityAuditing.Apply(context.ChangeTracker, _now);

        Assert.Throws<InvalidOperationException>(apply);
    }

    [Fact]
    public void Apply_WhenAnAuditEventIsModified_RejectsIt()
    {
        using var context = SampleDbContext.Create();
        context.Attach(NewStoredEvent()).State = EntityState.Modified;

        var apply = () => EntityAuditing.Apply(context.ChangeTracker, _now);

        Assert.Throws<InvalidOperationException>(apply);
    }
}
