using Life.Application.Audit;
using Life.Domain.Audit;

namespace Life.Application.Tests.Audit;

public class ListAuditEventsRequestValidatorTests
{
    private static readonly DateTime _day = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    private readonly ListAuditEventsRequestValidator _validator = new();

    private static ListAuditEventsRequest Request(
        AuditAction? action = null,
        AuditOutcome? outcome = null,
        DateTime? from = null,
        DateTime? to = null,
        int? page = null,
        int? pageSize = null)
    {
        return new ListAuditEventsRequest(action, outcome, null, from, to, page, pageSize);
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
    [InlineData(3, ListAuditEventsRequestValidator.MaxPageSize)]
    public void Validate_WithPageAndPageSizeWithinLimits_IsValid(int page, int pageSize)
    {
        var request = Request(page: page, pageSize: pageSize);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(0, 10, nameof(ListAuditEventsRequest.Page))]
    [InlineData(1, 0, nameof(ListAuditEventsRequest.PageSize))]
    [InlineData(1, ListAuditEventsRequestValidator.MaxPageSize + 1, nameof(ListAuditEventsRequest.PageSize))]
    public void Validate_WithPageOrPageSizeOutOfRange_FailsOnThatField(int page, int pageSize, string field)
    {
        var request = Request(page: page, pageSize: pageSize);

        var result = _validator.Validate(request);

        Assert.Equal([field], result.Errors.Select(error => error.PropertyName).Distinct());
    }

    [Fact]
    public void Validate_WithAnUnknownAction_FailsOnTheAction()
    {
        var request = Request(action: (AuditAction)999);

        var result = _validator.Validate(request);

        Assert.Equal([nameof(ListAuditEventsRequest.Action)], result.Errors.Select(error => error.PropertyName));
    }

    [Fact]
    public void Validate_WithAnUnknownOutcome_FailsOnTheOutcome()
    {
        var request = Request(outcome: (AuditOutcome)999);

        var result = _validator.Validate(request);

        Assert.Equal([nameof(ListAuditEventsRequest.Outcome)], result.Errors.Select(error => error.PropertyName));
    }

    [Fact]
    public void Validate_WhenTheRangeEndsBeforeItStarts_FailsOnTheEnd()
    {
        var request = Request(from: _day, to: _day.AddDays(-1));

        var result = _validator.Validate(request);

        Assert.Equal([nameof(ListAuditEventsRequest.To)], result.Errors.Select(error => error.PropertyName));
    }

    [Fact]
    public void Validate_WhenTheRangeEndsOnTheSameInstantItStarts_IsValid()
    {
        var request = Request(from: _day, to: _day);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }
}
