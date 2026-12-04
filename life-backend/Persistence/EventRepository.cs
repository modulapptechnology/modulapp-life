using Life.Application.Agenda;
using Life.Domain.Agenda;

namespace Life.Persistence;

public sealed class EventRepository(LifeDbContext context) : IEventRepository
{
    public void Add(Event calendarEvent)
    {
        ArgumentNullException.ThrowIfNull(calendarEvent);

        context.Events.Add(calendarEvent);
    }
}
