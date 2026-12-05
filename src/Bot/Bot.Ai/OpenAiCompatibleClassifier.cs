using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Bot.Core.Moderation;

namespace Bot.Ai;

/// <summary>
/// Asks a guard model (Qwen3Guard) behind an OpenAI-compatible chat API about one message: Ollama, LM Studio,
/// llama.cpp, vLLM or a cloud service. The message goes as the only user message, with no prompt of the bot: a guard
/// model knows its task from its own template, and nothing the user writes can change what the bot does with the
/// answer, which is read by <see cref="GuardVerdict"/> alone.
/// </summary>
public sealed class OpenAiCompatibleClassifier : IMessageClassifier
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    readonly HttpClient _http;
    readonly string _model;

    /// <param name="handler">The HTTP stack, for tests; null for the real one.</param>
    public OpenAiCompatibleClassifier(AiConnection connection, HttpMessageHandler? handler = null)
    {
        var endpoint = connection.Endpoint.AbsoluteUri;
        // Connections are renewed, so a new address of the host is picked up
        _http = new HttpClient(handler ?? new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            // Relative paths are taken after the version only with a slash at its end
            BaseAddress = new Uri(endpoint.EndsWith('/') ? endpoint : endpoint + "/"),
            Timeout = connection.Timeout
        };
        if (!string.IsNullOrWhiteSpace(connection.ApiKey))
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", connection.ApiKey);
        _model = connection.Model;
    }

    public async Task<Violation?> ClassifyAsync(string text, CancellationToken cancellationToken)
    {
        // The verdict is two short lines
        var request = new ChatRequest(_model, [new ChatMessage("user", text)], Temperature: 0, MaxTokens: 64);
        // A buffered body, with its Content-Length: not every server takes a chunked one
        using var content = new StringContent(JsonSerializer.Serialize(request, Json), Encoding.UTF8,
            "application/json");
        using var response = await _http.PostAsync("chat/completions", content, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(
                $"{(int)response.StatusCode} {response.ReasonPhrase}: {Cut(await response.Content.ReadAsStringAsync(cancellationToken))}");

        var body = await response.Content.ReadFromJsonAsync<ChatResponse>(Json, cancellationToken);
        var answer = body?.Choices?.FirstOrDefault()?.Message?.Content;
        if (!GuardVerdict.TryParse(answer, out var violation))
            throw new FormatException($"Not an answer of a guard model: \"{Cut(answer)}\"");
        return violation;
    }

    static string Cut(string? text) => text == null ? "" : text.Length <= 200 ? text : text[..200] + "…";

    sealed record ChatRequest(string Model, IReadOnlyList<ChatMessage> Messages, double Temperature, int MaxTokens);

    sealed record ChatMessage(string Role, string? Content);

    sealed record ChatResponse(IReadOnlyList<ChatChoice>? Choices);

    sealed record ChatChoice(ChatMessage? Message);
}
