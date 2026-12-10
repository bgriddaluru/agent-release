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

public record class PipelineInputs {
    public Dictionary<string, string> Parameters { get; init; } = [];
    public Dictionary<string, string> Variables { get; init; } = [];
    public Dictionary<string, string> PipelineResourceRunIds { get; init; } = [];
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
        TimeSpan? MonitorTimeout = null,
        TimeSpan? PollInterval = null,
        PipelineFailureAction OnFailure = PipelineFailureAction.StopRelease,
        PipelineTimeoutAction OnTimeout = PipelineTimeoutAction.StopRelease,
        int MaxRetries = 3,
        bool RetryOnFailure = true)
    {
        this.MonitorTimeout = MonitorTimeout ?? TimeSpan.FromDays(7);
        this.PollInterval = PollInterval ?? TimeSpan.FromHours(1);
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
    public PipelineMonitoringConfiguration MonitoringConfiguration { get; init; } = new PipelineMonitoringConfiguration();

    public string GetName() => Definition.Name;
    public PipelineTimeoutAction GetTimeoutAction() => MonitoringConfiguration.OnTimeout;
    public PipelineFailureAction GetFailureAction() => MonitoringConfiguration.OnFailure;

    public bool CanRetryOnFailure() => MonitoringConfiguration.RetryOnFailure;
    public int GetMaxRetries() => MonitoringConfiguration.MaxRetries;

    public TimeSpan GetPollInterval() => MonitoringConfiguration.PollInterval;
}

public record class PipelineTaskRequest
{
    public ReleaseRequest ReleaseRequest { get; init; }
    public Pipeline Pipeline { get; init; } = new Pipeline();

    public PipelineTaskRequest(ReleaseRequest ReleaseRequest, Pipeline Pipeline)
    {
        this.ReleaseRequest = ReleaseRequest;
        this.Pipeline = Pipeline;
    }
}

/*-------------------------------------------------------------------------------------------*/