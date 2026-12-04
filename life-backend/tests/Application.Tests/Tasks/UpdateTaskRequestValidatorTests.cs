using Life.Application.Tasks;
using Life.Domain.Tasks;

namespace Life.Application.Tests.Tasks;

public class UpdateTaskRequestValidatorTests
{
    private static readonly DateTime _planned = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    private readonly UpdateTaskRequestValidator _validator = new();

    private static UpdateTaskRequest Request(
        string title = "Buy milk",
        string? description = null,
        TaskItemPriority priority = TaskItemPriority.Medium,
        DateTime? plannedAt = null,
        DateTime? dueAt = null,
        string rowVersion = "AAAAKQ==")
    {
        return new UpdateTaskRequest(title, description, priority, plannedAt, dueAt, rowVersion);
    }

    private static string[] FailedFields(FluentValidation.Results.ValidationResult result)
    {
        return result.Errors.Select(error => error.PropertyName).Distinct().ToArray();
    }

    [Fact]
    public void Validate_WithAllTheFields_IsValid()
    {
        var request = Request("Buy milk", "Two liters", TaskItemPriority.Urgent, _planned, _planned.AddDays(1));

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WithoutTitle_FailsOnTheTitle(string title)
    {
        var request = Request(title);

        var result = _validator.Validate(request);

        Assert.Equal(["Title"], FailedFields(result));
    }

    [Fact]
    public void Validate_WithTextsOverTheLimit_FailsOnTitleAndDescription()
    {
        var request = Request(
            new string('a', CreateTaskRequestValidator.TitleMaxLength + 1),
            new string('a', CreateTaskRequestValidator.DescriptionMaxLength + 1));

        var result = _validator.Validate(request);

        Assert.Equal(["Title", "Description"], FailedFields(result));
    }

    [Fact]
    public void Validate_WithTextsAtTheLimit_IsValid()
    {
        var request = Request(
            new string('a', CreateTaskRequestValidator.TitleMaxLength),
            new string('a', CreateTaskRequestValidator.DescriptionMaxLength));

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_WithAnUnknownPriority_FailsOnThePriority()
    {
        var request = Request(priority: (TaskItemPriority)99);

        var result = _validator.Validate(request);

        Assert.Equal(["Priority"], FailedFields(result));
    }

    [Fact]
    public void Validate_WithDueDateBeforeThePlannedDate_FailsOnTheDueDate()
    {
        var request = Request(plannedAt: _planned, dueAt: _planned.AddMinutes(-1));

        var result = _validator.Validate(request);

        Assert.Equal(["DueAt"], FailedFields(result));
    }

    [Fact]
    public void Validate_WithoutRowVersion_FailsOnTheRowVersion()
    {
        var request = Request(rowVersion: "");

        var result = _validator.Validate(request);

        Assert.Equal(["RowVersion"], FailedFields(result));
    }
}
