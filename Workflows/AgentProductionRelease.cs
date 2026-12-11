using AgentRelease.Models;
using AgentRelease.Utils;

namespace AgentRelease.Workflows;

public static class AgentProductionRelease
{
    public static Workflow Create(string minor) => new()
    {
        Name = "Agent-Production-Release",
        Pipelines =
        [
            new Pipeline
            {
                Definition = new(Name: Constants.UnitTestsPipelineName, Id: Constants.UnitTestsPipelineId),
                MonitoringConfiguration = new(MonitorTimeout: TimeSpan.FromHours(6), PollInterval: TimeSpan.FromMinutes(10))
            },
            new Pipeline
            {
                Definition = new(Name: Constants.AgentBuildPipelineName, Id: Constants.AgentBuildPipelineId),
                MonitoringConfiguration = new(MonitorTimeout: TimeSpan.FromHours(6), PollInterval: TimeSpan.FromMinutes(15)),
                Inputs = new PipelineInputs
                {
                    Parameters = {
                        ["MINOR"] = minor
                    }
                }
            },
            new Pipeline
            {
                Definition = new(Name: Constants.Ev2ArtifactsBuildPipelineName, Id: Constants.Ev2ArtifactsBuildPipelineId),
                MonitoringConfiguration = new(MonitorTimeout: TimeSpan.FromHours(2), PollInterval: TimeSpan.FromMinutes(5))
            },
            new Pipeline
            {
                Definition = new(Name: Constants.AgentPreviewReleasePipelineName, Id: Constants.AgentReleasePipelineId),
                Inputs = new PipelineInputs
                {
                    Parameters = {
                        ["releaseTrain"] = "Preview"
                    },
                    PipelineResourceBindings = {
                        [Constants.Ev2ArtifactsBuildPipelineName] = "ev2-artifacts",
                        [Constants.AgentBuildPipelineName] = "official-artifacts"
                    }
                },
                MonitoringConfiguration = new(MonitorTimeout: TimeSpan.FromDays(4), PollInterval: TimeSpan.FromHours(1)),
            },
            new Pipeline
            {
                Definition = new(Name: Constants.AgentPreviewReleasePipelineName, Id: Constants.AgentReleasePipelineId),
                Inputs = new PipelineInputs
                {
                    Parameters = {
                        ["releaseTrain"] = "Stable"
                    },
                    PipelineResourceBindings = {
                        [Constants.Ev2ArtifactsBuildPipelineName] = "ev2-artifacts",
                        [Constants.AgentBuildPipelineName] = "official-artifacts"
                    }
                },
                MonitoringConfiguration = new(MonitorTimeout: TimeSpan.FromDays(9), PollInterval: TimeSpan.FromHours(1)),
            },
        ]
    };
}
