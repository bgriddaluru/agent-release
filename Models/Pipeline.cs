using AgentRelease.Utils;

namespace AgentRelease.Models;

public enum PipelineFailureAction
{
    StopRelease,
    WaitForOperator,
    Continue
}

public enum PipelineTimeoutAction
{
    StopRelease,
    LeaveRunning, //TODO: What does this mean ?
    RequestCancellation,
}


/*-------------------------------------------------------------------------------------------*/
public record QueuePipelineInput(
    PipelineTaskRequest Task,
    string OperationId);

public record PipelineRunInfo(PipelineDefinition Pipeline, int RunId);

/*-------------------------------------------------------------------------------------------*/
public record class PipelineDefinition
{
    public string Organization { get; init; }
    public string Project { get; init; }
    public string Name { get; init; }
    public int Id { get; init; }

    public PipelineDefinition(
        string Name = Constants.UnitTestsPipelineName,
        int Id = Constants.UnitTestsPipelineId,
        string Organization = Constants.AgentOrganization,
        string Project = Constants.AgentProject
       )
    {
        this.Name = Name;
        this.Organization = Organization;
        this.Project = Project;
        this.Id = Id;
    }
}

public record class PipelineInputs
{
    public Dictionary<string, string> Parameters { get; init; } = [];
    public Dictionary<string, string> Variables { get; init; } = [];
    public Dictionary<string, string> PipelineResourceBindings { get; init; } = [];
}

public record class PipelineMonitoringConfiguration
{
    public TimeSpan MonitorTimeout { get; init; }
    public TimeSpan PollInterval { get; init; }
    public PipelineFailureAction OnFailure { get; init; }
    public PipelineTimeoutAction OnTimeout { get; init; }
    public int MaxRetries { get; init; }
    public bool RetryOnFailure { get; init; }

    public PipelineMonitoringConfiguration(
        TimeSpan MonitorTimeout,
        TimeSpan PollInterval,
        PipelineFailureAction OnFailure = PipelineFailureAction.StopRelease,
        PipelineTimeoutAction OnTimeout = PipelineTimeoutAction.StopRelease,
        int MaxRetries = 3,
        bool RetryOnFailure = true)
    {
        this.MonitorTimeout = MonitorTimeout;
        this.PollInterval = PollInterval;
        this.OnFailure = OnFailure;
        this.OnTimeout = OnTimeout;
        this.MaxRetries = MaxRetries;
        this.RetryOnFailure = RetryOnFailure;
    }
}

public record class Pipeline
{
    public PipelineDefinition Definition { get; init; } = new PipelineDefinition();
    public PipelineInputs Inputs { get; init; } = new PipelineInputs();
    public PipelineMonitoringConfiguration MonitoringConfiguration { get; init; } = new(TimeSpan.FromDays(7), TimeSpan.FromHours(1));

    public string GetName() => Definition.Name;
    public PipelineTimeoutAction GetTimeoutAction() => MonitoringConfiguration.OnTimeout;
    public PipelineFailureAction GetFailureAction() => MonitoringConfiguration.OnFailure;

    public bool CanRetryOnFailure() => MonitoringConfiguration.RetryOnFailure;
    public int GetMaxRetries() => MonitoringConfiguration.MaxRetries;

    public TimeSpan GetPollInterval() => MonitoringConfiguration.PollInterval;

    public TimeSpan GetMonitorTimeout() => MonitoringConfiguration.MonitorTimeout;
}


/*-------------------------------------------------------------------------------------------*/

public enum PipelineOutcome
{
    Succeeded,
    Failed,
    Canceled,
    TimedOut,
    InProgress,
}

public record SourceRevision(string Branch = "", string Commit = "");

public record class PipelineQueueResult
{
    public int RunId { get; init; }
    public string WebURL { get; init; } = string.Empty;
}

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

public record class PipelineTaskRequest
{
    public ReleaseRequest ReleaseRequest { get; init; }
    public Pipeline Pipeline { get; init; } = new Pipeline();

    public Dictionary<string, int> PipelineToRunIdMap { get; init; } = [];

    public PipelineTaskRequest(ReleaseRequest ReleaseRequest, Pipeline Pipeline, Dictionary<string, int> PipelineToRunIdMap)
    {
        this.ReleaseRequest = ReleaseRequest;
        this.Pipeline = Pipeline;
        this.PipelineToRunIdMap = new Dictionary<string, int>(PipelineToRunIdMap, PipelineToRunIdMap.Comparer);
    }
}
public record PipelineTaskResult(int RunId, string WebURL, PipelineOutcome Outcome);