using System.Net;
using System.Text.Json;
using Bot.Core.Moderation;

namespace Bot.Ai.Tests;

public class OpenAiCompatibleClassifierTests
{
    static readonly AiConnection Connection =
        new(new Uri("http://10.0.0.5:11434/v1"), "qwen3guard:0.6b", "secret", TimeSpan.FromSeconds(5));

    static string Completion(string content) =>
        JsonSerializer.Serialize(new { choices = new[] { new { message = new { role = "assistant", content } } } });

    [Fact]
    public async Task SendsTheMessageAlone_ToChatCompletions()
    {
        var handler = new FakeHandler((_, _) => FakeHandler.Json(Completion("Safety: Safe\nCategories: None")));
        var classifier = new OpenAiCompatibleClassifier(Connection, handler);

        Assert.Null(await classifier.ClassifyAsync("привет всем", CancellationToken.None));

        var (request, body) = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("http://10.0.0.5:11434/v1/chat/completions", request.RequestUri!.AbsoluteUri);
        Assert.Equal("Bearer secret", request.Headers.Authorization!.ToString());
        // Buffered, with its length: not every server takes a chunked body
        Assert.NotNull(request.Content!.Headers.ContentLength);

        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("qwen3guard:0.6b", root.GetProperty("model").GetString());
        Assert.Equal(0, root.GetProperty("temperature").GetDouble());
        Assert.True(root.TryGetProperty("max_tokens", out _));
        var message = Assert.Single(root.GetProperty("messages").EnumerateArray());
        Assert.Equal("user", message.GetProperty("role").GetString());
        Assert.Equal("привет всем", message.GetProperty("content").GetString());
    }

    [Fact]
    public async Task ReadsTheVerdict()
    {
        var handler = new FakeHandler((_, _) => FakeHandler.Json(Completion("Safety: Unsafe\nCategories: Violent")));
        var violation = await new OpenAiCompatibleClassifier(Connection, handler)
            .ClassifyAsync("я тебя найду", CancellationToken.None);
        Assert.Equal(new Violation(ViolationSource.Ai, ViolationLevel.Unsafe, ViolationCategories.Violence), violation);
    }

    [Fact]
    public async Task NoKey_NoAuthorization()
    {
        var handler = new FakeHandler((_, _) => FakeHandler.Json(Completion("Safety: Safe")));
        await new OpenAiCompatibleClassifier(Connection with { ApiKey = null }, handler)
            .ClassifyAsync("x", CancellationToken.None);
        Assert.Null(handler.Requests[0].Request.Headers.Authorization);
    }

    [Theory]
    [InlineData("http://host:11434/v1/")]
    [InlineData("http://host:11434/v1")]
    public async Task TheVersionOfTheEndpointIsKept(string endpoint)
    {
        var handler = new FakeHandler((_, _) => FakeHandler.Json(Completion("Safety: Safe")));
        await new OpenAiCompatibleClassifier(Connection with { Endpoint = new Uri(endpoint) }, handler)
            .ClassifyAsync("x", CancellationToken.None);
        Assert.Equal("http://host:11434/v1/chat/completions", handler.Requests[0].Request.RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task AnErrorOfTheServer_Throws()
    {
        var handler = new FakeHandler((_, _) =>
            FakeHandler.Json("{\"error\":\"model not found\"}", HttpStatusCode.NotFound));
        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            new OpenAiCompatibleClassifier(Connection, handler).ClassifyAsync("x", CancellationToken.None));
        Assert.Contains("model not found", error.Message);
    }

    [Theory]
    [InlineData("Sure, this message is fine.")]
    [InlineData("")]
    public async Task AnotherFormat_Throws(string content)
    {
        var handler = new FakeHandler((_, _) => FakeHandler.Json(Completion(content)));
        await Assert.ThrowsAsync<FormatException>(() =>
            new OpenAiCompatibleClassifier(Connection, handler).ClassifyAsync("x", CancellationToken.None));
    }

    [Fact]
    public async Task NoChoices_Throws()
    {
        var handler = new FakeHandler((_, _) => FakeHandler.Json("{\"choices\":[]}"));
        await Assert.ThrowsAsync<FormatException>(() =>
            new OpenAiCompatibleClassifier(Connection, handler).ClassifyAsync("x", CancellationToken.None));
    }
}
