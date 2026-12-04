using Life.Application.Agenda;

namespace Life.Application.Tests.Agenda;

public class CreateEventRequestValidatorTests
{
    private static readonly DateTime _start = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    private readonly CreateEventRequestValidator _validator = new();

    private static CreateEventRequest Request(
        string title = "Planning",
        string? description = null,
        DateTime? startAt = null,
        DateTime? endAt = null,
        string? timeZone = null)
    {
        return new CreateEventRequest(title, description, startAt ?? _start, endAt ?? _start.AddHours(1), timeZone);
    }

    private static IEnumerable<string> FailedFields(FluentValidation.Results.ValidationResult result)
    {
        return result.Errors.Select(error => error.PropertyName).Distinct();
    }

    [Fact]
    public void Validate_WithAllTheFields_IsValid()
    {
        var request = Request("Planning", "Quarterly review", timeZone: "America/Bogota");

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_WithOnlyTheRequiredFields_IsValid()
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

        Assert.Equal([nameof(CreateEventRequest.Title)], FailedFields(result));
    }

    [Fact]
    public void Validate_WithTitleOfTheMaximumLength_IsValid()
    {
        var request = Request(new string('a', CreateEventRequestValidator.TitleMaxLength));

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_WithTitleLongerThanTheLimit_ReportsTheTitleField()
    {
        var request = Request(new string('a', CreateEventRequestValidator.TitleMaxLength + 1));

        var result = _validator.Validate(request);

        Assert.Equal([nameof(CreateEventRequest.Title)], FailedFields(result));
    }

    [Fact]
    public void Validate_WithDescriptionLongerThanTheLimit_ReportsTheDescriptionField()
    {
        var request = Request(description: new string('a', CreateEventRequestValidator.DescriptionMaxLength + 1));

        var result = _validator.Validate(request);

        Assert.Equal([nameof(CreateEventRequest.Description)], FailedFields(result));
    }

    [Fact]
    public void Validate_WithoutStartDate_ReportsTheStartAtField()
    {
        var request = new CreateEventRequest("Planning", null, null, _start, null);

        var result = _validator.Validate(request);

        Assert.Equal([nameof(CreateEventRequest.StartAt)], FailedFields(result));
    }

    [Fact]
    public void Validate_WithoutEndDate_ReportsTheEndAtField()
    {
        var request = new CreateEventRequest("Planning", null, _start, null, null);

        var result = _validator.Validate(request);

        Assert.Equal([nameof(CreateEventRequest.EndAt)], FailedFields(result));
    }

    [Fact]
    public void Validate_WithEndBeforeTheStart_ReportsTheEndAtField()
    {
        var request = Request(startAt: _start, endAt: _start.AddSeconds(-1));

        var result = _validator.Validate(request);

        Assert.Equal([nameof(CreateEventRequest.EndAt)], FailedFields(result));
    }

    [Fact]
    public void Validate_WithEndEqualToTheStart_IsValid()
    {
        var request = Request(startAt: _start, endAt: _start);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_WithDatesOfDifferentKinds_ComparesThemInUtc()
    {
        var start = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2026, 12, 1, 8, 30, 0, DateTimeKind.Unspecified);
        var request = Request(startAt: start, endAt: end);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("UTC")]
    [InlineData("America/Bogota")]
    [InlineData("Europe/Madrid")]
    public void Validate_WithAKnownTimeZone_IsValid(string timeZone)
    {
        var request = Request(timeZone: timeZone);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("Mars/Olympus")]
    [InlineData("not a zone")]
    public void Validate_WithAnUnknownTimeZone_ReportsTheTimeZoneField(string timeZone)
    {
        var request = Request(timeZone: timeZone);

        var result = _validator.Validate(request);

        Assert.Equal([nameof(CreateEventRequest.TimeZone)], FailedFields(result));
    }

    [Fact]
    public void Validate_WithTimeZoneLongerThanTheLimit_ReportsTheTimeZoneField()
    {
        var request = Request(timeZone: new string('a', CreateEventRequestValidator.TimeZoneMaxLength + 1));

        var result = _validator.Validate(request);

        Assert.Equal([nameof(CreateEventRequest.TimeZone)], FailedFields(result));
    }
}
