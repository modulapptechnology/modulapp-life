using Life.Application.Audit;
using Life.Application.Common;
using Life.Application.Tasks;
using Life.Application.Workspaces;
using Life.Domain.Agenda;
using Life.Domain.Audit;
using Life.Domain.Workspaces;

namespace Life.Application.Agenda;

public sealed class CreateEvent(
    IWorkspaceRepository workspaces,
    IEventRepository events,
    IUnitOfWork unitOfWork,
    IAuditLog audit)
{
    private const string _defaultTimeZone = "UTC";

    public async Task<CreateEventResult> ExecuteAsync(
        Guid authorId,
        Guid workspaceId,
        CreateEventRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                var workspace = await workspaces.FindAsync(workspaceId, token);

                if (workspace is null)
                {
                    return new CreateEventResult(CreateEventOutcome.WorkspaceNotFound, null);
                }

                if (workspace.Status == WorkspaceStatus.Archived)
                {
                    return new CreateEventResult(CreateEventOutcome.WorkspaceArchived, null);
                }

                var calendarEvent = new Event
                {
                    Title = request.Title.Trim(),
                    Description = string.IsNullOrWhiteSpace(request.Description)
                        ? null
                        : request.Description.Trim(),
                    StartAt = TaskDates.ToUtc(request.StartAt)!.Value,
                    EndAt = TaskDates.ToUtc(request.EndAt)!.Value,
                    IsAllDay = false,
                    TimeZone = string.IsNullOrWhiteSpace(request.TimeZone)
                        ? _defaultTimeZone
                        : request.TimeZone.Trim(),
                    WorkspaceId = workspaceId,
                    AuthorId = authorId,
                };

                events.Add(calendarEvent);
                audit.Record(new AuditEntry(
                    AuditAction.EventCreated,
                    AuditResourceType.Event,
                    calendarEvent.Id,
                    authorId,
                    workspaceId,
                    AuditOutcome.Succeeded));

                return new CreateEventResult(CreateEventOutcome.Created, new CreateEventResponse(calendarEvent.Id));
            },
            cancellationToken);
    }
}
