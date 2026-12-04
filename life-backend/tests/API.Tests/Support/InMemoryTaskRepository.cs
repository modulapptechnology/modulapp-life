using Life.Application.Tasks;
using Life.Domain.Tasks;

namespace Life.API.Tests.Support;

public sealed class InMemoryTaskRepository : ITaskRepository
{
    private readonly List<TaskItem> _tasks = [];

    public IReadOnlyList<TaskItem> Tasks => _tasks;

    public void Add(TaskItem task)
    {
        task.Id = Guid.NewGuid();
        _tasks.Add(task);
    }
}
