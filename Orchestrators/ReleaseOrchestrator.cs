using AgentRelease.Models;
using AgentRelease.Utils;
using AgentRelease.Workflows;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;

namespace AgentRelease.Orchestrators;

public static class ReleaseOrchestrator
{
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
        if (request.WorkflowName == Constants.ProductionReleaseWorkflowName)
        {
            workflow = AgentProductionRelease.Create("40");
        }
  

        foreach (var pipeline in workflow.Pipelines)
        {
            await RunStage(new PipelineTaskRequest(ReleaseRequest: request, Pipeline: pipeline));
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

            results.Add(result);

            if (result.Outcome == PipelineOutcome.Succeeded)
            {
                return result;
            }

            // TODO: Revisit on if failures needs to be handled here on in the sub-orchestrator incliuding timeout actions.
            switch (task.Pipeline.GetFailureAction())
            {
                case PipelineFailureAction.Continue:
                    return result;

                case PipelineFailureAction.WaitForOperator:

                    UpdateStatus(task, Constants.WaitingForOperatorReleaseState);

                    // Ideally we should wait in the sub-orchestrator for the operator to continue
                    if (await context.WaitForExternalEvent<bool>(Constants.ContinueEvent))
                    {
                        return result;
                    }

                    break;

                case PipelineFailureAction.StopRelease:
                    break;

                default:
                    throw new ArgumentOutOfRangeException("Undefined Action");
            }

            UpdateStatus(task, Constants.StoppedReleaseState);

            throw new InvalidOperationException(
                $"Release stopped: {task.Pipeline.GetName()} ended with {result.Outcome}.");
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