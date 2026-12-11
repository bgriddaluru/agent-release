using AgentRelease.Models;
using AgentRelease.Utils;

namespace AgentRelease.Workflows;

public static class AgentInternalTest
{
    public static Workflow Create() => new()
    {
        Name = "Agent-Internal-Test",
        Pipelines =
        [
            new Pipeline
            {
                Definition = new(Name: Constants.UnitTestsPipelineName, Id: Constants.UnitTestsPipelineId),
                MonitoringConfiguration = new(MonitorTimeout: TimeSpan.FromHours(6), PollInterval: TimeSpan.FromMinutes(10))
            },
            new Pipeline
            {
                Definition = new(Name: Constants.AgentBuildPipelineName, Id: Constants.Internal_AgentBuildPipelineId),
                MonitoringConfiguration = new(MonitorTimeout: TimeSpan.FromHours(6), PollInterval: TimeSpan.FromMinutes(15))
            },
            new Pipeline
            {
                Definition = new(Name: Constants.Ev2ArtifactsBuildPipelineName, Id: Constants.Internal_Ev2ArtifactsBuildPipelineId),
                MonitoringConfiguration = new(MonitorTimeout: TimeSpan.FromHours(2), PollInterval: TimeSpan.FromMinutes(5))
            },
            new Pipeline
            {
                Definition = new(Name: Constants.AgentPreviewReleasePipelineName, Id: Constants.Internal_AgentReleasePipelineId),
                Inputs = new PipelineInputs
                {
                    PipelineResourceBindings = {
                        [Constants.Ev2ArtifactsBuildPipelineName] = "ev2-artifacts",
                        [Constants.AgentBuildPipelineName] = "merge-artifacts"
                    }
                },
                MonitoringConfiguration = new(MonitorTimeout: TimeSpan.FromDays(4), PollInterval: TimeSpan.FromHours(1)),
            },
        ]
    };
}
