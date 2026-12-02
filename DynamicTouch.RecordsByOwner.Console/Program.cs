using Azure.Core;
using Azure.Identity;
using DynamicTouch.RecordsByOwner.ConsoleApp;
using Microsoft.PowerPlatform.Dataverse.Client;

var tenantId = ReadArgument(args, "--tenant-id") ?? "organizations";
var dataverseUrl = ReadArgument(args, "--dataverse-url");
while (dataverseUrl is null || !Uri.TryCreate(dataverseUrl, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
{
    Console.Write("Dataverse URL (for example https://contoso.crm.dynamics.com): ");
    dataverseUrl = Console.ReadLine();
    if (dataverseUrl is null) return;
}

var organizationUri = new Uri(dataverseUrl.TrimEnd('/') + "/");
var credential = new InteractiveBrowserCredential(new InteractiveBrowserCredentialOptions { TenantId = tenantId });
var scope = organizationUri.AbsoluteUri.TrimEnd('/') + "/.default";
using var service = new ServiceClient(
    organizationUri,
    async _ =>
    {
        var token = await credential.GetTokenAsync(new TokenRequestContext([scope]), CancellationToken.None);
        return token.Token;
    },
    useUniqueInstance: true);

if (!service.IsReady)
{
    Console.Error.WriteLine($"Dataverse connection failed: {service.LastError}");
    return;
}

var app = new ConsoleRecordCounter(service);
await app.RunAsync();

static string? ReadArgument(string[] arguments, string name)
{
    var index = Array.FindIndex(arguments, value => string.Equals(value, name, StringComparison.OrdinalIgnoreCase));
    if (index < 0 || index + 1 >= arguments.Length) return null;
    var value = arguments[index + 1];
    return string.IsNullOrWhiteSpace(value) || value.StartsWith("--", StringComparison.Ordinal) ? null : value;
}
