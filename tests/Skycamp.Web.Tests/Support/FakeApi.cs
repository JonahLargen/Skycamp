using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Skycamp.Web.Tests.Support;

public sealed record SentRequest(HttpMethod Method, string Path, string Query, HttpRequestHeaders Headers, string? Body);

// Answers requests by method and path, and remembers them.
public sealed class FakeApi : HttpMessageHandler
{
    private readonly List<(HttpMethod Method, string Path, Func<SentRequest, Task<HttpResponseMessage>> Answer)> _routes = [];

    public List<SentRequest> Requests { get; } = [];

    public HttpClient CreateClient() => new(this, disposeHandler: false) { BaseAddress = new Uri("http://api.example.test") };

    public FakeApi On(HttpMethod method, string path, Func<SentRequest, Task<HttpResponseMessage>> answer)
    {
        // The latest answer wins.
        _routes.Insert(0, (method, path, answer));

        return this;
    }

    public FakeApi On(HttpMethod method, string path, Func<SentRequest, HttpResponseMessage> answer) =>
        On(method, path, request => Task.FromResult(answer(request)));

    public FakeApi On(HttpMethod method, string path, object body) => On(method, path, _ => Json(body));

    public static HttpResponseMessage Json(object body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(body, JsonSerializerOptions.Web), Encoding.UTF8, "application/json")
    };

    public static HttpResponseMessage Problem(HttpStatusCode status, string detail) => new(status)
    {
        Content = new StringContent(JsonSerializer.Serialize(new { detail }), Encoding.UTF8, "application/problem+json")
    };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var uri = request.RequestUri!;
        var sent = new SentRequest(
            request.Method,
            uri.AbsolutePath,
            uri.Query,
            request.Headers,
            request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken));
        Requests.Add(sent);

        var route = _routes.FirstOrDefault(r => r.Method == sent.Method && r.Path == sent.Path);

        return route.Answer is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : await route.Answer(sent);
    }
}
