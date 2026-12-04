namespace Life.Application.Tasks;

public sealed record CreateTaskResult(CreateTaskOutcome Outcome, CreateTaskResponse? Task);
