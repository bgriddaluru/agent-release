namespace AgentRelease.Models;

public record class Workflow
{
    public string Name { get; init; } = string.Empty;

    public Pipeline[] Pipelines { get; init; } = [];
}