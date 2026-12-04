using Life.Domain.Agenda;

namespace Life.Application.Agenda;

public interface IEventRepository
{
    void Add(Event calendarEvent);
}
