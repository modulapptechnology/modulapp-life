using Life.Domain.Tasks;

namespace Life.Application.Tasks;

public interface ITaskRepository
{
    void Add(TaskItem task);
}
