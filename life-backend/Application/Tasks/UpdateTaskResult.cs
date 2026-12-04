namespace Life.Application.Tasks;

public sealed record UpdateTaskResult(TaskChangeOutcome Outcome, TaskResponse? Task);
