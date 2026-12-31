using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Packbuilder.Tests.Factories;

/// <summary>
/// Stands in for CurseForge: returns the responses a test sets up, and never opens a connection.
/// Any other request is refused
/// </summary>
internal sealed class FakeCurseForgeApi : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, string> _responses = new();
    private readonly ConcurrentQueue<string> _unexpectedRequests = new();

    public ConcurrentQueue<HttpRequestMessage> Requests { get; } = new();

    /// <param name="pathAndQuery">The exact address, such as <c>/v1/mods/1/files?gameVersion=1.20.1</c>.</param>
    /// <param name="body">Sent as JSON, so its property names must be CurseForge's own.</param>
    public void Respond(HttpMethod method, string pathAndQuery, object body)
    {
        _responses[$"{method} {pathAndQuery}"] = JsonSerializer.Serialize(body);
    }

    public void AssertNoUnexpectedRequests()
    {
        Assert.IsTrue(_unexpectedRequests.IsEmpty, $"Unexpected requests to CurseForge: {string.Join(", ", _unexpectedRequests)}");
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request);

        string address = $"{request.Method} {request.RequestUri?.PathAndQuery}";

        if (!_responses.TryGetValue(address, out string? json))
        {
            _unexpectedRequests.Enqueue(address);
            throw new InvalidOperationException($"Unexpected request to CurseForge: {address}");
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });
    }
}
