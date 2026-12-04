using Life.Application.Tasks;
using Life.Domain.Tasks;

namespace Life.Persistence;

public sealed class TaskRepository(LifeDbContext context) : ITaskRepository
{
    public void Add(TaskItem task)
    {
        ArgumentNullException.ThrowIfNull(task);

        context.Tasks.Add(task);
    }
}
