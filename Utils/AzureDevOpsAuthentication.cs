using System.Net.Http.Headers;
using Azure.Core;
using Azure.Identity;

namespace AgentRelease.Utils;

public static class AzureDevOpsAuthentication
{
    // AzureCli is for local development; managed identity is the production default.
    public static TokenCredential CreateCredential()
    {
        var credentialType = Environment.GetEnvironmentVariable("AZURE_DEVOPS_CREDENTIAL")
            ?? "ManagedIdentity";
        if (credentialType == "AzureCli")
        {
            return new AzureCliCredential();
        }
        if (credentialType != "ManagedIdentity")
        {
            throw new InvalidOperationException(
                "AZURE_DEVOPS_CREDENTIAL must be 'AzureCli' or 'ManagedIdentity'.");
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
