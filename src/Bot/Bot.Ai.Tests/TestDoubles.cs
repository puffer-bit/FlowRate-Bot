using System.Net;
using System.Text;
using Bot.Core.Moderation;

namespace Bot.Ai.Tests;

/// <summary>A clock moved by hand.</summary>
sealed class ManualTime(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>Answers every request with the next answer of the test, and keeps what it was sent.</summary>
sealed class FakeHandler(Func<HttpRequestMessage, string, HttpResponseMessage> answer) : HttpMessageHandler
{
    public List<(HttpRequestMessage Request, string Body)> Requests { get; } = [];

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request, body));
        return answer(request, body);
    }
}

/// <summary>A model that answers what the test says, or throws it.</summary>
sealed class FakeModel : IMessageClassifier
{
    public Func<string, Violation?> Answer { get; set; } = _ => null;

    public int Calls { get; private set; }

    public Task<Violation?> ClassifyAsync(string text, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(Answer(text));
    }
}
