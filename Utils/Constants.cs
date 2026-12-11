namespace AgentRelease.Utils;


public static class Constants
{
    public const string AgentOrganization = "ClusterConfigurationAgent";
    public const string AgentProject = "ClusterConfigurationAgent";

    public const string ProductionReleaseWorkflowName = "Production";
    public const string InternalTestWorkflowName = "InternalTest";

    public const string UnitTestsPipelineName = "Unit-Tests";
    public const string AgentBuildPipelineName = "Agent-Build";
    public const string Ev2ArtifactsBuildPipelineName = "Ev2-Artifacts-Build";
    public const string AgentPreviewReleasePipelineName = "Agent-Preview-Release";
    public const string AgentStableReleasePipelineName = "Agent-Stable-Release";

    public const string RunningReleaseState = "Running";
    public const string SucceededReleaseState = "Succeeded";
    public const string FailedReleaseState = "Failed";
    public const string StoppedReleaseState = "Stopped";
    public const string CancelledReleaseState = "Cancelled";
    public const string WaitingForOperatorReleaseState = "WaitingForOperator";


    public const string ContinueEvent = "Continue";

    public const int UnitTestsPipelineId = 434;
    public const int AgentBuildPipelineId = 452;
    public const int Ev2ArtifactsBuildPipelineId = 462;
    public const int AgentReleasePipelineId = 498;

    public const int Internal_AgentBuildPipelineId = 414;
    public const int Internal_Ev2ArtifactsBuildPipelineId = 457;
    public const int Internal_AgentReleasePipelineId = 508;



}