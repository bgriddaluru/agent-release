

namespace AgentRelease.Models;

public record ReleaseRequest(
    string ReleaseBranch,
    string CommitID,
    string WorkflowName,
    string MinorVersion
);

public record ReleaseResult(
    string State,
    IReadOnlyList<PipelineTaskResult> Stages
);