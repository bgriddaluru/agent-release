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
        var deadline = context.CurrentUtcDateTime.Add(pipeline.GetMonitorTimeout());
        // var pipelineToRunIdMap = request.PipelineToRunIdMap;
        var retryAttempts = 0;

        var queueResult = await QueuePipeline();
        var runId = queueResult.RunId;
        var webURL = queueResult.WebURL;

        while (context.CurrentUtcDateTime < deadline)
        {
            var inTerminalState = false;
            var timedOut = false;
            var runStatus = await GetPipelineStatus();
            (var retry, var outcome) = ProcessPipelineStatus(runStatus);
            switch (outcome)
            {
                case PipelineOutcome.Succeeded:
                    inTerminalState = true;
                    return new(runId, webURL, outcome);
                case PipelineOutcome.Failed when retry:
                    retryAttempts++;
                    await RetryPipeline();
                    break;
                case PipelineOutcome.Failed when !retry:
                case PipelineOutcome.Canceled:
                    inTerminalState = true;
                    break;
            }
            if (!inTerminalState)
            {
                if (await waitForNextCheckOrCancellation())
                {
                    await CancelPipeline();
                    return new(runId, webURL, PipelineOutcome.Canceled);
                }

                timedOut = context.CurrentUtcDateTime >= deadline;
            }

            if (timedOut || inTerminalState)
            {
                var (retryRequested, cancelRequested) = await waitForRetryOrCancellation();

                if (retryRequested)
                {
                    context.ContinueAsNew(request);
                }
                if (cancelRequested)
                {
                    await CancelPipeline();
                    return new(runId, webURL, PipelineOutcome.Canceled);
                }
            }
        }

        return new(runId, webURL, PipelineOutcome.TimedOut);

        async Task<bool> waitForNextCheckOrCancellation()
        {
            using var timerCancellation = new CancellationTokenSource();
            var timerWait = context.CreateTimer(NextCheckTime(), timerCancellation.Token);

            using var cancelCancellation = new CancellationTokenSource();
            var cancelTask = context.WaitForExternalEvent<string>("Cancel", cancelCancellation.Token);

            await Task.WhenAny(timerWait, cancelTask);

            if (!timerWait.IsCompleted)
            {
                timerCancellation.Cancel();
            }

            if (!cancelTask.IsCompleted)
            {
                cancelCancellation.Cancel();
            }

            if (cancelTask.IsCompletedSuccessfully)
            {
                return true;
            }

            await timerWait;
            return false;
        }

        async Task<(bool retryRequested, bool cancelRequested)> waitForRetryOrCancellation()
        {
            using var timerCancellation = new CancellationTokenSource();
            var timerWait = context.CreateTimer(context.CurrentUtcDateTime.Add(TimeSpan.FromDays(7)), timerCancellation.Token);

            using var cancelCancellation = new CancellationTokenSource();
            var cancelTask = context.WaitForExternalEvent<string>("Cancel", cancelCancellation.Token);

            using var retryCancellation = new CancellationTokenSource();
            var retryTask = context.WaitForExternalEvent<string>("Retry", retryCancellation.Token);

            await Task.WhenAny(retryTask, cancelTask, timerWait);

            if (!retryTask.IsCompleted)
            {
                retryCancellation.Cancel();
            }
            if (!cancelTask.IsCompleted)
            {
                cancelCancellation.Cancel();
            }
            if (!timerWait.IsCompleted)
            {
                timerCancellation.Cancel();
            }

            return (retryTask.IsCompletedSuccessfully, cancelTask.IsCompletedSuccessfully);
        }

        async Task<PipelineRunStatus> GetPipelineStatus()
        {
            return await context.CallActivityAsync<PipelineRunStatus>(
                "GetPipelineStatus", new PipelineRunInfo(pipeline.Definition, runId));
        }

        async Task<PipelineQueueResult> QueuePipeline()
        {
            return await context.CallActivityAsync<PipelineQueueResult>(
                "QueuePipeline", request);
        }

        async Task RetryPipeline()
        {
            await context.CallActivityAsync(
                "RetryPipeline", new PipelineRunInfo(pipeline.Definition, runId));
        }

        async Task CancelPipeline()
        {
            await context.CallActivityAsync(
                "CancelPipeline", new PipelineRunInfo(pipeline.Definition, runId));
        }

        DateTime NextCheckTime()
        {
            var nextCheckTime = context.CurrentUtcDateTime.Add(pipeline.GetPollInterval());
            return nextCheckTime < deadline ? nextCheckTime : deadline;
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