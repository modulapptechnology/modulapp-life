using Life.Application.Tasks;
using Life.Domain.Tasks;

namespace Life.Application.Tests.Tasks;

public class ListTasksRequestValidatorTests
{
    private static readonly DateTime _day = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    private readonly ListTasksRequestValidator _validator = new();

    private static ListTasksRequest Request(
        int? page = null,
        int? pageSize = null,
        DateTime? plannedFrom = null,
        DateTime? plannedTo = null,
        DateTime? dueFrom = null,
        DateTime? dueTo = null,
        TaskItemStatus? status = null)
    {
        return new ListTasksRequest(status, null, null, plannedFrom, plannedTo, dueFrom, dueTo, page, pageSize);
    }

    private static string[] FailedFields(FluentValidation.Results.ValidationResult result)
    {
        return result.Errors.Select(error => error.PropertyName).Distinct().ToArray();
    }

    [Fact]
    public void Validate_WithoutFilters_IsValid()
    {
        var request = Request();

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, ListTasksRequestValidator.MaxPageSize)]
    public void Validate_WithPageAndSizeAtTheLimits_IsValid(int page, int pageSize)
    {
        var request = Request(page, pageSize);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_WithAPageBelowOne_FailsOnThePage(int page)
    {
        var request = Request(page: page);

        var result = _validator.Validate(request);

        Assert.Equal(["Page"], FailedFields(result));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(ListTasksRequestValidator.MaxPageSize + 1)]
    public void Validate_WithAPageSizeOutOfRange_FailsOnThePageSize(int pageSize)
    {
        var request = Request(pageSize: pageSize);

        var result = _validator.Validate(request);

        Assert.Equal(["PageSize"], FailedFields(result));
    }

    [Fact]
    public void Validate_WithAnUnknownStatus_FailsOnTheStatus()
    {
        var request = Request(status: (TaskItemStatus)99);

        var result = _validator.Validate(request);

        Assert.Equal(["Status"], FailedFields(result));
    }

    [Fact]
    public void Validate_WithRangesEndingBeforeTheyStart_FailsOnBothRanges()
    {
        var request = Request(plannedFrom: _day, plannedTo: _day.AddDays(-1), dueFrom: _day, dueTo: _day.AddDays(-1));

        var result = _validator.Validate(request);

        Assert.Equal(["PlannedTo", "DueTo"], FailedFields(result));
    }

    [Fact]
    public void Validate_WithEqualRangeLimits_IsValid()
    {
        var request = Request(plannedFrom: _day, plannedTo: _day, dueFrom: _day, dueTo: _day);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }
}
