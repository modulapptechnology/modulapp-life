using Life.Application.Agenda;
using Life.Domain.Agenda;

namespace Life.API.Tests.Support;

public sealed class InMemoryEventRepository : IEventRepository
{
    private readonly List<Event> _events = [];

    public IReadOnlyList<Event> Events => _events;

    public void Add(Event calendarEvent)
    {
        calendarEvent.Id = Guid.NewGuid();
        _events.Add(calendarEvent);
    }
}
