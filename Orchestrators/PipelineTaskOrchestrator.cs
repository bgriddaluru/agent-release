using AgentRelease.Models;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;

namespace AgentRelease.Orchestrators;

public static class PipelineTaskOrchestrator
{
    [Function(nameof(PipelineTaskOrchestrator))]
    public static async Task<PipelineTaskResult> Run(
        [OrchestrationTrigger] TaskOrchestrationContext context)
    {
        var request = context.GetInput<PipelineTaskRequest>()
            ?? throw new ArgumentException("Pipeline task input is required.");

        var pipeline = request.Pipeline;
        var releaseRequest = request.ReleaseRequest;
        var deadline = context.CurrentUtcDateTime.Add(pipeline.MonitoringConfiguration.MonitorTimeout);

        // Check if there is a pipeline matching release request
        var runStatus = await GetPipelineStatus();

        if (runStatus == null || runStatus.RunId == 0)
        {
            // Queue a new pipeline run
            runStatus = await QueuePipeline();
        }

        var retryAttempts = 0;
        
        // Monitor the pipeline until timeout.
        while (context.CurrentUtcDateTime < deadline)
        {
            var retry = false;
            runStatus = await GetPipelineStatus();

            (retry, var outcome) = ProcessPipelineStatus(runStatus);
            if (retry) {
                retryAttempts++;
                await RetryPipeline();
            }
            if (outcome != PipelineOutcome.InProgress) {
                return new(outcome);
            }
            var nextCheck = context.CurrentUtcDateTime.Add(pipeline.GetPollInterval());

            await context.CreateTimer(
                nextCheck < deadline ? nextCheck : deadline,
                CancellationToken.None);
        }

        return new(PipelineOutcome.TimedOut);

        async Task<PipelineRunStatus> GetPipelineStatus()
        {
            return await context.CallActivityAsync<PipelineRunStatus>(
                "GetPipelineStatus", request);
        }

        async Task<PipelineRunStatus> QueuePipeline()
        {
            return await context.CallActivityAsync<PipelineRunStatus>(
                "QueuePipeline", request);
        }

        async Task<PipelineRunStatus> RetryPipeline()
        {
            return await context.CallActivityAsync<PipelineRunStatus>(
                "RetryPipeline", request);
        }

        (bool retry, PipelineOutcome outcome) ProcessPipelineStatus(PipelineRunStatus runStatus)
        {
            if (runStatus.Completed())
            {
                if (runStatus.Succeeded())
                {
                    return (false, PipelineOutcome.Succeeded);
                }
                if (runStatus.Canceled())
                {
                    return (false, PipelineOutcome.Canceled);
                }
                if (runStatus.Failed())
                {
                    if (pipeline.CanRetryOnFailure() && retryAttempts < pipeline.GetMaxRetries())
                    {
                        return (true, PipelineOutcome.Failed);
                    }
                    else
                    {
                        return (false, PipelineOutcome.Failed);
                    }
                }
            }
            return (false, PipelineOutcome.InProgress);
        }
    }
}