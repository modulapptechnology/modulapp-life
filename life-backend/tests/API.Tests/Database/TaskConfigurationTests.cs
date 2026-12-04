using Life.Domain.Tasks;
using Life.Domain.Users;
using Life.Domain.Workspaces;
using Life.Persistence;
using Life.Persistence.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Life.API.Tests.Database;

public class TaskConfigurationTests
{
    private static IEntityType GetEntityType<TEntity>(LifeDbContext context)
    {
        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(TEntity))!;
    }

    [Fact]
    public void Model_WhenTasksAreMapped_RequiresAWorkspaceAndAnAuthorAndRestrictsTheirDeletion()
    {
        using var context = SampleDbContext.Create();

        var entityType = GetEntityType<TaskItem>(context);
        var required = entityType.GetForeignKeys()
            .Where(foreignKey => foreignKey.IsRequired)
            .Select(foreignKey => (foreignKey.PrincipalEntityType.ClrType, foreignKey.DeleteBehavior))
            .ToList();

        Assert.Equal(
            [(typeof(User), DeleteBehavior.Restrict), (typeof(Workspace), DeleteBehavior.Restrict)],
            required.OrderBy(item => item.ClrType.Name));
    }

    [Fact]
    public void Model_WhenTasksAreMapped_LeavesTheAssigneeAndTheParentTaskOptional()
    {
        using var context = SampleDbContext.Create();

        var entityType = GetEntityType<TaskItem>(context);
        var optional = (
            entityType.FindProperty(nameof(TaskItem.AssigneeId))!.IsNullable,
            entityType.FindProperty(nameof(TaskItem.ParentTaskId))!.IsNullable,
            entityType.FindProperty(nameof(TaskItem.WorkspaceId))!.IsNullable);

        Assert.Equal((true, true, false), optional);
    }

    [Fact]
    public void Model_WhenTaskEntitiesAreMapped_RestrictsTheDeletionOfEveryRelation()
    {
        using var context = SampleDbContext.Create();

        var relations = new[] { typeof(TaskItem), typeof(TaskRecurrence), typeof(TaskLink) }
            .SelectMany(entityType => context.Model.FindEntityType(entityType)!.GetForeignKeys())
            .ToList();

        Assert.All(relations, relation => Assert.Equal(DeleteBehavior.Restrict, relation.DeleteBehavior));
    }

    [Fact]
    public void Model_WhenTaskEntitiesAreMapped_LimitsEveryEnumAndRangeToItsValidValues()
    {
        using var context = SampleDbContext.Create();

        var constraints = new[]
            {
                GetEntityType<TaskItem>(context),
                GetEntityType<TaskRecurrence>(context),
                GetEntityType<TaskLink>(context),
            }
            .SelectMany(entry => entry.GetCheckConstraints())
            .ToDictionary(constraint => constraint.Name!, constraint => constraint.Sql);

        Assert.Equal(
            new Dictionary<string, string>
            {
                [TaskItemConfiguration.StatusCheckConstraintName] = "\"Status\" IN (0, 1, 2, 3)",
                [TaskItemConfiguration.PriorityCheckConstraintName] = "\"Priority\" IN (0, 1, 2, 3)",
                [TaskItemConfiguration.DatesCheckConstraintName] =
                    "\"PlannedAt\" IS NULL OR \"DueAt\" IS NULL OR \"DueAt\" >= \"PlannedAt\"",
                [TaskItemConfiguration.ParentCheckConstraintName] =
                    "\"ParentTaskId\" IS NULL OR \"ParentTaskId\" <> \"Id\"",
                [TaskRecurrenceConfiguration.FrequencyCheckConstraintName] = "\"Frequency\" IN (0, 1, 2, 3)",
                [TaskRecurrenceConfiguration.IntervalCheckConstraintName] = "\"Interval\" >= 1",
                [TaskLinkConfiguration.TargetTypeCheckConstraintName] = "\"TargetType\" IN (0, 1, 2)",
            },
            constraints);
    }

    [Fact]
    public void Model_WhenTasksAreMapped_IndexesTheWorkspaceByStatusAndByBothDates()
    {
        using var context = SampleDbContext.Create();

        var entityType = GetEntityType<TaskItem>(context);
        var indexes = entityType.GetIndexes()
            .ToDictionary(
                index => index.GetDatabaseName()!,
                index => string.Join(",", index.Properties.Select(property => property.Name)));

        Assert.Equal(
            (
                $"{nameof(TaskItem.WorkspaceId)},{nameof(TaskItem.Status)}",
                $"{nameof(TaskItem.WorkspaceId)},{nameof(TaskItem.DueAt)}",
                $"{nameof(TaskItem.WorkspaceId)},{nameof(TaskItem.PlannedAt)}"),
            (
                indexes[TaskItemConfiguration.WorkspaceStatusIndexName],
                indexes[TaskItemConfiguration.WorkspaceDueAtIndexName],
                indexes[TaskItemConfiguration.WorkspacePlannedAtIndexName]));
    }

    [Fact]
    public void Model_WhenRecurrencesAndLinksAreMapped_KeepsOneActiveRecurrenceAndNoRepeatedLinkPerTask()
    {
        using var context = SampleDbContext.Create();

        var recurrenceUnique = GetEntityType<TaskRecurrence>(context).GetIndexes()
            .Single(index => index.Properties.Single().Name == nameof(TaskRecurrence.TaskId));
        var linkUnique = GetEntityType<TaskLink>(context).GetIndexes().Single(index => index.IsUnique);

        Assert.Equal(
            (true, "\"IsDeleted\" = false", 3, "\"IsDeleted\" = false"),
            (recurrenceUnique.IsUnique, recurrenceUnique.GetFilter(), linkUnique.Properties.Count, linkUnique.GetFilter()));
    }
}
