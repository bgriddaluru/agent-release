namespace AgentRelease.Models;

public enum PipelineOutcome
{
    Succeeded,
    Failed,
    Canceled,
    TimedOut,
    InProgress,
}

public record SourceRevision(string Branch = "", string Commit = "");
    
public record class PipelineRunStatus
{
    public int RunId { get; init; }
    public string State { get; init; } = string.Empty;
    public string? Result { get; init; }
    public SourceRevision Source { get; init; } = new SourceRevision();

    public bool Completed()
    {
        return string.Equals(State, "completed", StringComparison.OrdinalIgnoreCase);
    }
    public bool Succeeded()
    {
        return string.Equals(Result, "succeeded", StringComparison.OrdinalIgnoreCase) || string.Equals(Result, "partiallySucceeded", StringComparison.OrdinalIgnoreCase);
    }
    public bool Failed()
    {
        return string.Equals(Result, "failed", StringComparison.OrdinalIgnoreCase);
    }
    public bool Canceled()
    {
        return string.Equals(Result, "canceled", StringComparison.OrdinalIgnoreCase);
    }
}

public record PipelineRunReference(
    PipelineDefinition Pipeline,
    int RunId,
    string RunName,
    Uri WebUrl);


public record PipelineTaskResult(PipelineOutcome Outcome);
