using Life.Application.Tasks;
using Life.Domain.Tasks;

namespace Life.Application.Tests.Tasks;

public class CreateTaskRequestValidatorTests
{
    private static readonly DateTime _planned = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    private readonly CreateTaskRequestValidator _validator = new();

    private static CreateTaskRequest Request(
        string title = "Buy milk",
        string? description = null,
        TaskItemPriority? priority = null,
        DateTime? plannedAt = null,
        DateTime? dueAt = null)
    {
        return new CreateTaskRequest(title, description, priority, plannedAt, dueAt);
    }

    private static IEnumerable<string> FailedFields(FluentValidation.Results.ValidationResult result)
    {
        return result.Errors.Select(error => error.PropertyName).Distinct();
    }

    [Fact]
    public void Validate_WithAllTheFields_IsValid()
    {
        var request = Request("Buy milk", "Two liters", TaskItemPriority.Urgent, _planned, _planned.AddDays(1));

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_WithOnlyTheTitle_IsValid()
    {
        var request = Request();

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WithBlankTitle_ReportsTheTitleField(string title)
    {
        var request = Request(title);

        var result = _validator.Validate(request);

        Assert.Equal([nameof(CreateTaskRequest.Title)], FailedFields(result));
    }

    [Fact]
    public void Validate_WithTitleOfTheMaximumLength_IsValid()
    {
        var request = Request(new string('a', CreateTaskRequestValidator.TitleMaxLength));

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_WithTitleLongerThanTheLimit_ReportsTheTitleField()
    {
        var request = Request(new string('a', CreateTaskRequestValidator.TitleMaxLength + 1));

        var result = _validator.Validate(request);

        Assert.Equal([nameof(CreateTaskRequest.Title)], FailedFields(result));
    }

    [Fact]
    public void Validate_WithDescriptionOfTheMaximumLength_IsValid()
    {
        var request = Request(description: new string('a', CreateTaskRequestValidator.DescriptionMaxLength));

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_WithDescriptionLongerThanTheLimit_ReportsTheDescriptionField()
    {
        var request = Request(description: new string('a', CreateTaskRequestValidator.DescriptionMaxLength + 1));

        var result = _validator.Validate(request);

        Assert.Equal([nameof(CreateTaskRequest.Description)], FailedFields(result));
    }

    [Fact]
    public void Validate_WithUnknownPriority_ReportsThePriorityField()
    {
        var request = Request(priority: (TaskItemPriority)99);

        var result = _validator.Validate(request);

        Assert.Equal([nameof(CreateTaskRequest.Priority)], FailedFields(result));
    }

    [Fact]
    public void Validate_WithDueDateBeforeThePlannedDate_ReportsTheDueDateField()
    {
        var request = Request(plannedAt: _planned, dueAt: _planned.AddSeconds(-1));

        var result = _validator.Validate(request);

        Assert.Equal([nameof(CreateTaskRequest.DueAt)], FailedFields(result));
    }

    [Fact]
    public void Validate_WithDueDateEqualToThePlannedDate_IsValid()
    {
        var request = Request(plannedAt: _planned, dueAt: _planned);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_WithOnlyTheDueDate_IsValid()
    {
        var request = Request(dueAt: _planned);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }
}
