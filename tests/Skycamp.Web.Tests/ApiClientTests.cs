using Skycamp.Web.Api;
using Skycamp.Web.Api.Projects;
using System.Net;
using System.Text;

namespace Skycamp.Web.Tests;

public sealed class ApiClientTests
{
    private const string ProblemJson = "application/problem+json";

    [Theory]
    [InlineData("""{"title":"Conflict","detail":"The project is archived."}""", ProblemJson, "The project is archived.")]
    [InlineData("""{"title":"Not Found"}""", ProblemJson, "Not Found")]
    [InlineData("""{"detail":"One or more fields are invalid.","errors":{"name":["Name is required."],"text":["Text is too long."]}}""", ProblemJson, "Name is required. Text is too long.")]
    [InlineData("not json", ProblemJson, "Bad Request")]
    [InlineData("<html></html>", "text/html", "Bad Request")]
    [InlineData("", "text/plain", "Bad Request")]
    public async Task Failure_becomes_a_readable_message(string body, string contentType, string expected)
    {
        using var handler = new StubHandler(body, contentType);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://api.example.test") };

        var result = await new ProjectsApiClient(http).ArchiveAsync(Guid.Empty, Guid.Empty, TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error?.Message);
    }

    private sealed class StubHandler(string body, string contentType) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent(body, Encoding.UTF8, contentType)
            });
    }
}
