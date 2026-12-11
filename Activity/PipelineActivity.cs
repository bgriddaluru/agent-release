using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using AgentRelease.Models;
using AgentRelease.Utils;
using Azure.Core;
using Microsoft.Azure.Functions.Worker;

namespace AgentRelease.Activity;

public class AgentActivity(HttpClient httpClient, TokenCredential credential)
{
    [Function(nameof(QueuePipeline))]
    public async Task<PipelineQueueResult> QueuePipeline(
        [ActivityTrigger] PipelineTaskRequest input,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(input.Pipeline.Definition.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.ReleaseRequest.ReleaseBranch);

        var selfRepository = new Dictionary<string, string>
        {
            ["refName"] = input.ReleaseRequest.ReleaseBranch
        };
        if (!string.IsNullOrWhiteSpace(input.ReleaseRequest.CommitID))
        {
            selfRepository["version"] = input.ReleaseRequest.CommitID;
        }

        var (organization, project) = GetOrganizationAndProject(input.Pipeline.Definition);
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://dev.azure.com/{organization}/{project}/_apis/pipelines/{input.Pipeline.Definition.Id}/runs?api-version=7.1");
        request.Content = JsonContent.Create(new
        {
            resources = new
            {
                repositories = new
                {
                    self = selfRepository
                },
                pipelines = input.Pipeline.Inputs.PipelineResourceBindings.ToDictionary(
                    entry => entry.Value,
                    entry => new
                    {
                        version = input.PipelineToRunIdMap[entry.Key].ToString(CultureInfo.InvariantCulture)
                    })
            },
            templateParameters = input.Pipeline.Inputs.Parameters,
            variables = input.Pipeline.Inputs.Variables.ToDictionary(
                entry => entry.Key, entry => new { value = entry.Value })
        });
        request.Headers.Authorization =
            await AzureDevOpsAuthentication.GetAuthorizationHeaderAsync(credential, cancellationToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var run = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var status = ParseResponseJson(run);
        return new PipelineQueueResult
        {
            RunId = status.RunId,
            WebURL = GetPipelineWebUrl(input.Pipeline.Definition, status.RunId)
        };
    }

    [Function(nameof(RetryPipeline))]
    public Task RetryPipeline(
        [ActivityTrigger] PipelineRunInfo input,
        CancellationToken cancellationToken) =>
        UpdatePipelineRun(input, retry: true, cancellationToken);

    [Function(nameof(CancelPipeline))]
    public Task CancelPipeline(
        [ActivityTrigger] PipelineRunInfo input,
        CancellationToken cancellationToken) =>
        UpdatePipelineRun(input, retry: false, cancellationToken);

    private async Task UpdatePipelineRun(
        PipelineRunInfo input, bool retry, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(input.RunId);

        var (organization, project) = GetOrganizationAndProject(input.Pipeline);
        var url = $"https://dev.azure.com/{organization}/{project}/_apis/build/builds/{input.RunId}?api-version=7.1";
        if (retry)
        {
            url += "&retry=true";
        }

        using var request = new HttpRequestMessage(HttpMethod.Patch, url);
        request.Content = JsonContent.Create(new { status = retry ? "inProgress" : "cancelling" });
        request.Headers.Authorization =
            await AzureDevOpsAuthentication.GetAuthorizationHeaderAsync(credential, cancellationToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    [Function(nameof(GetPipelineStatus))]
    public async Task<PipelineRunStatus> GetPipelineStatus(
        [ActivityTrigger] PipelineRunInfo input,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(input.RunId);

        using var request = new HttpRequestMessage(HttpMethod.Get, GetPipelineUrl(input.Pipeline, input.RunId));

        request.Headers.Authorization =
            await AzureDevOpsAuthentication.GetAuthorizationHeaderAsync(credential, cancellationToken);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var build = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        return ParseResponseJson(build);
    }

    public static string GetPipelineUrl(PipelineDefinition pipeline, int runId)
    {
        var (organization, project) = GetOrganizationAndProject(pipeline);
        return $"https://dev.azure.com/{organization}/{project}/_apis/pipelines/{pipeline.Id}/runs/{runId}?api-version=7.1";
    }

    public static string GetPipelineWebUrl(PipelineDefinition pipeline, int runId)
    {
        var (organization, project) = GetOrganizationAndProject(pipeline);
        return $"https://dev.azure.com/{organization}/{project}/_build/results?buildId={runId}&view=results";
    }

    public static (string, string) GetOrganizationAndProject(PipelineDefinition pipeline)
    {
        return (Uri.EscapeDataString(pipeline.Organization), Uri.EscapeDataString(pipeline.Project));
    }

    public static PipelineRunStatus ParseResponseJson(JsonElement build)
    {
        var source = build.GetProperty("resources").GetProperty("repositories").GetProperty("self");

        return new PipelineRunStatus
        {
            RunId = build.GetProperty("id").GetInt32(),
            State = build.GetProperty("state").GetString()
                ?? throw new JsonException("Run state is required."),
            Result = build.TryGetProperty("result", out var result) ? result.GetString() : null,
            Source = new SourceRevision(
                source.GetProperty("refName").GetString()
                    ?? throw new JsonException("Run source branch is required."),
                source.GetProperty("version").GetString()
                    ?? throw new JsonException("Run source version is required."))
        };
    }
}
