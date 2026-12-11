using System.Net.Http.Headers;
using Azure.Core;
using Azure.Identity;

namespace AgentRelease.Utils;

public static class AzureDevOpsAuthentication
{
    // Azure Functions sets WEBSITE_HOSTNAME; AZURE_CLIENT_ID selects the attached UAMI.
    public static TokenCredential CreateCredential()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WEBSITE_HOSTNAME")))
        {
            return new ChainedTokenCredential(
                new AzureCliCredential(),
                new VisualStudioCredential(),
                new AzurePowerShellCredential(),
                new AzureDeveloperCliCredential());
        }

        var clientId = Environment.GetEnvironmentVariable("AZURE_CLIENT_ID");
        var identity = string.IsNullOrWhiteSpace(clientId)
            ? ManagedIdentityId.SystemAssigned
            : ManagedIdentityId.FromUserAssignedClientId(clientId);

        return new ManagedIdentityCredential(identity);
    }

    public static async Task<AuthenticationHeaderValue> GetAuthorizationHeaderAsync(
        TokenCredential credential, CancellationToken cancellationToken)
    {
        var token = await credential.GetTokenAsync(
            new TokenRequestContext(["499b84ac-1321-427f-aa17-267ca6975798/.default"]),
            cancellationToken);

        return new AuthenticationHeaderValue("Bearer", token.Token);
    }
}
