using Life.Application.Tasks;
using Life.Domain.Tasks;
using NSubstitute;

namespace Life.Application.Tests.Tasks;

public class GetAndListTasksTests
{
    private static readonly Guid _workspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly Guid _taskId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private readonly ITaskRepository _tasks = Substitute.For<ITaskRepository>();

    [Fact]
    public async Task GetTask_WhenTheTaskIsNotInTheWorkspace_ReturnsNull()
    {
        _tasks.GetAsync(_workspaceId, _taskId, Arg.Any<CancellationToken>()).Returns((TaskResponse?)null);
        var sut = new GetTask(_tasks);

        var task = await sut.ExecuteAsync(_workspaceId, _taskId);

        Assert.Null(task);
    }

    [Fact]
    public async Task ListTasks_WithFilters_ReturnsThePageOfTheWorkspace()
    {
        var request = new ListTasksRequest(TaskItemStatus.Done, null, null, null, null, null, null, 2, 10);
        var page = new TaskPage([], 2, 10, 11);
        _tasks.ListAsync(_workspaceId, request, Arg.Any<CancellationToken>()).Returns(page);
        var sut = new ListTasks(_tasks);

        var result = await sut.ExecuteAsync(_workspaceId, request);

        Assert.Same(page, result);
    }
}
