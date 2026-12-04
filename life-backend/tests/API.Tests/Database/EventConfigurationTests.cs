using Life.Domain.Agenda;
using Life.Domain.Tasks;
using Life.Domain.Users;
using Life.Domain.Workspaces;
using Life.Persistence;
using Life.Persistence.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Life.API.Tests.Database;

public class EventConfigurationTests
{
    private static IEntityType GetEntityType<TEntity>(LifeDbContext context)
    {
        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(TEntity))!;
    }

    [Fact]
    public void Model_WhenEventsAreMapped_RequiresAWorkspaceAndAnAuthorAndRestrictsTheirDeletion()
    {
        using var context = SampleDbContext.Create();

        var entityType = GetEntityType<Event>(context);
        var required = entityType.GetForeignKeys()
            .Where(foreignKey => foreignKey.IsRequired)
            .Select(foreignKey => (foreignKey.PrincipalEntityType.ClrType, foreignKey.DeleteBehavior))
            .ToList();

        Assert.Equal(
            [(typeof(User), DeleteBehavior.Restrict), (typeof(Workspace), DeleteBehavior.Restrict)],
            required.OrderBy(item => item.ClrType.Name));
    }

    [Fact]
    public void Model_WhenAgendaEntitiesAreMapped_RestrictsTheDeletionOfEveryRelation()
    {
        using var context = SampleDbContext.Create();

        var relations = new[] { typeof(Event), typeof(EventRecurrence), typeof(EventTaskLink) }
            .SelectMany(entityType => context.Model.FindEntityType(entityType)!.GetForeignKeys())
            .ToList();

        Assert.All(relations, relation => Assert.Equal(DeleteBehavior.Restrict, relation.DeleteBehavior));
    }

    [Fact]
    public void Model_WhenAgendaEntitiesAreMapped_LimitsEveryEnumAndRangeToItsValidValues()
    {
        using var context = SampleDbContext.Create();

        var constraints = new[]
            {
                GetEntityType<Event>(context),
                GetEntityType<EventRecurrence>(context),
                GetEntityType<EventTaskLink>(context),
            }
            .SelectMany(entry => entry.GetCheckConstraints())
            .ToDictionary(constraint => constraint.Name!, constraint => constraint.Sql);

        Assert.Equal(
            new Dictionary<string, string>
            {
                [EventConfiguration.DatesCheckConstraintName] = "\"EndAt\" >= \"StartAt\"",
                [EventRecurrenceConfiguration.FrequencyCheckConstraintName] = "\"Frequency\" IN (0, 1, 2, 3)",
                [EventRecurrenceConfiguration.IntervalCheckConstraintName] = "\"Interval\" >= 1",
            },
            constraints);
    }

    [Fact]
    public void Model_WhenEventsAreMapped_IndexesTheWorkspaceByTheStartAndByTheEndOfTheEvent()
    {
        using var context = SampleDbContext.Create();

        var entityType = GetEntityType<Event>(context);
        var indexes = entityType.GetIndexes()
            .ToDictionary(
                index => index.GetDatabaseName()!,
                index => string.Join(",", index.Properties.Select(property => property.Name)));

        Assert.Equal(
            (
                $"{nameof(Event.WorkspaceId)},{nameof(Event.StartAt)}",
                $"{nameof(Event.WorkspaceId)},{nameof(Event.EndAt)}"),
            (
                indexes[EventConfiguration.WorkspaceStartAtIndexName],
                indexes[EventConfiguration.WorkspaceEndAtIndexName]));
    }

    [Fact]
    public void Model_WhenRecurrencesAndLinksAreMapped_KeepsOneActiveRecurrenceAndNoRepeatedTaskPerEvent()
    {
        using var context = SampleDbContext.Create();

        var recurrenceUnique = GetEntityType<EventRecurrence>(context).GetIndexes()
            .Single(index => index.Properties.Single().Name == nameof(EventRecurrence.EventId));
        var linkUnique = GetEntityType<EventTaskLink>(context).GetIndexes().Single(index => index.IsUnique);

        Assert.Equal(
            (true, "\"IsDeleted\" = false", 2, "\"IsDeleted\" = false"),
            (recurrenceUnique.IsUnique, recurrenceUnique.GetFilter(), linkUnique.Properties.Count, linkUnique.GetFilter()));
    }

    [Fact]
    public void Model_WhenAnEventIsLinkedToATask_RequiresBothSidesOfTheLink()
    {
        using var context = SampleDbContext.Create();

        var entityType = GetEntityType<EventTaskLink>(context);
        var principals = entityType.GetForeignKeys()
            .Where(foreignKey => foreignKey.IsRequired)
            .Select(foreignKey => foreignKey.PrincipalEntityType.ClrType)
            .OrderBy(type => type.Name);

        Assert.Equal([typeof(Event), typeof(TaskItem)], principals);
    }
}
