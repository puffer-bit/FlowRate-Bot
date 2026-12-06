namespace Bot.Ai;

/// <summary>Where the model is and how to reach it. The host fills it from its settings, validated there.</summary>
/// <param name="Endpoint">The base address of an OpenAI-compatible API, with its version: "http://host:11434/v1".</param>
/// <param name="Model">The model as the server names it: "qwen3guard:0.6b".</param>
/// <param name="ApiKey">Sent as a bearer token, for a cloud service; null for a local server.</param>
/// <param name="Timeout">How long one message may wait for the answer.</param>
public sealed record AiConnection(Uri Endpoint, string Model, string? ApiKey, TimeSpan Timeout);
