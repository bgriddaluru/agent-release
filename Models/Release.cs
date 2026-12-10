

namespace AgentRelease.Models;

public record ReleaseRequest (
    string ReleaseBranch,
    string CommitID,
    string WorkflowName
);

public record ReleaseResult(
    string State,
    IReadOnlyList<PipelineTaskResult> Stages
);