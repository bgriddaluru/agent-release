using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using AgentRelease.Models;
using AgentRelease.Utils;
using AgentRelease.Workflows;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;
using Microsoft.Extensions.Logging;
using ReleaseUtils = AgentRelease.Utils.Utils;

namespace AgentRelease.Orchestrators;

public static class ReleaseOrchestrator
{
    [Function("ReleaseOrchestrator_HttpStart")]
    public static async Task<HttpResponseData> HttpStart(
        [HttpTrigger(AuthorizationLevel.Function, "post")] HttpRequestData req,
        [DurableClient] DurableTaskClient client,
        FunctionContext executionContext,
        CancellationToken cancellationToken)
    {
        ReleaseRequest? request;
        try
        {
            request = await JsonSerializer.DeserializeAsync<ReleaseRequest>(
                req.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web), cancellationToken);
        }
        catch (JsonException)
        {
            return await BadRequest("Request body must be valid JSON.");
        }

        if (request is null
            || string.IsNullOrWhiteSpace(request.ReleaseBranch)
            || string.IsNullOrWhiteSpace(request.CommitID)
            || string.IsNullOrWhiteSpace(request.WorkflowName))
        {
            return await BadRequest("ReleaseBranch, CommitID, and WorkflowName are required.");
        }

        var instanceId = await client.ScheduleNewOrchestrationInstanceAsync(
            nameof(ReleaseOrchestrator), request, cancellation: cancellationToken);

        var logger = executionContext.GetLogger(nameof(ReleaseOrchestrator));
        logger.LogInformation("Started release orchestration with ID = '{instanceId}'.", instanceId);

        return await client.CreateCheckStatusResponseAsync(req, instanceId);

        async Task<HttpResponseData> BadRequest(string message)
        {
            var response = req.CreateResponse(HttpStatusCode.BadRequest);
            await response.WriteStringAsync(message);
            return response;
        }
    }

    [Function(nameof(ReleaseOrchestrator))]
    public static async Task<ReleaseResult> Run(
        [OrchestrationTrigger] TaskOrchestrationContext context)
    {
        var results = new List<PipelineTaskResult>();
        var request = context.GetInput<ReleaseRequest>()
            ?? throw new ArgumentException("Release input is required.");

        // Derive pipelines from the workflow name
        if (string.IsNullOrEmpty(request.WorkflowName))
        {
            throw new ArgumentException("Workflow name is required.");
        }

        var workflow = new Workflow();
        switch (request.WorkflowName)
        {
            case Constants.ProductionReleaseWorkflowName:
                var minor = string.IsNullOrWhiteSpace(request.MinorVersion)
                    ? ReleaseUtils.ExtractMinorVersion(request.ReleaseBranch)
                    : request.MinorVersion;
                workflow = AgentProductionRelease.Create(minor);
                break;
            case Constants.InternalTestWorkflowName:
                workflow = AgentInternalTest.Create();
                break;
        }

        var pipelineMap = new Dictionary<string, int>();
        foreach (var pipeline in workflow.Pipelines)
        {
            await RunStage(new PipelineTaskRequest(
                ReleaseRequest: request, Pipeline: pipeline, PipelineToRunIdMap: pipelineMap));
        }

        return Finish(
            results.All(result => result.Outcome == PipelineOutcome.Succeeded)
                ? "Succeeded"
                : "CompletedWithFailures");

        async Task<PipelineTaskResult> RunStage(PipelineTaskRequest task)
        {
            UpdateStatus(task, Constants.RunningReleaseState);

            var result =
                await context.CallSubOrchestratorAsync<PipelineTaskResult>(
                    nameof(PipelineTaskOrchestrator), task);

            pipelineMap[task.Pipeline.GetName()] = result.RunId;

            UpdateStatus(task, result.Outcome == PipelineOutcome.Succeeded ? Constants.SucceededReleaseState : Constants.FailedReleaseState);
            results.Add(result);
            return result;
        }

        ReleaseResult Finish(string state)
        {
            context.SetCustomStatus(new { State = state });
            return new(state, results);
        }

        void UpdateStatus(PipelineTaskRequest task, string state)
        {
            context.SetCustomStatus(new
            {
                Pipeline = task.Pipeline.GetName(),
                State = state
            });
        }

    }
}