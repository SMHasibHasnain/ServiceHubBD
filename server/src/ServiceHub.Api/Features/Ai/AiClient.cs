using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace ServiceHub.Api.Features.Ai;

/// <summary>
/// AI provider settings. Any OpenAI-compatible chat completions API works; the default is Groq's free tier
/// (chosen 2026-11-20 because it doesn't keep or train on inference data by default). Without an API key the AI
/// features are off and their endpoints answer 503 <c>ai_unavailable</c>. Never put the key in appsettings:
/// use user secrets (<c>dotnet user-secrets set "Ai:ApiKey" …</c>) or the <c>Ai__ApiKey</c> environment variable.
/// </summary>
public class AiOptions
{
    public const string Section = "Ai";

    public string BaseUrl { get; set; } = "https://api.groq.com/openai/v1";
    public string Model { get; set; } = "openai/gpt-oss-120b";
    public string? ApiKey { get; set; }
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>Calls one business may make per Dhaka day (owners and their team together).</summary>
    public int PerBusinessPerDay { get; set; } = 30;
    /// <summary>Calls one platform staff member may make per day (moderator assist).</summary>
    public int PerStaffPerDay { get; set; } = 100;
    /// <summary>All calls per day across the platform, kept under the provider's free daily quota.</summary>
    public int PlatformPerDay { get; set; } = 900;
    /// <summary>Chat assistant messages one signed-in user may send per Dhaka day.</summary>
    public int ChatPerUserPerDay { get; set; } = 20;
    /// <summary>Chat assistant messages one guest (counted by a hash of the IP address) may send per Dhaka day.</summary>
    public int ChatPerGuestPerDay { get; set; } = 10;

    public bool Enabled => !string.IsNullOrWhiteSpace(ApiKey);
}

public record AiMessage(string Role, string Content);

/// <summary>A chat model behind one call. Swappable (tests use a fake; another provider is a config change).</summary>
public interface IAiClient
{
    bool Enabled { get; }

    /// <summary>The model's reply text, or throws <see cref="AiProviderException"/> when the provider fails.</summary>
    Task<string> CompleteAsync(IReadOnlyList<AiMessage> messages, double temperature, int maxTokens, CancellationToken ct = default);
}

public class AiProviderException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Calls <c>POST {BaseUrl}/chat/completions</c>, the OpenAI-compatible shape Groq, Gemini and others accept.</summary>
public class OpenAiCompatibleClient(HttpClient http, IOptions<AiOptions> options, ILogger<OpenAiCompatibleClient> logger) : IAiClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public bool Enabled => options.Value.Enabled;

    public async Task<string> CompleteAsync(IReadOnlyList<AiMessage> messages, double temperature, int maxTokens, CancellationToken ct = default)
    {
        var o = options.Value;
        if (!o.Enabled) throw new AiProviderException("AI is not configured.");
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{o.BaseUrl.TrimEnd('/')}/chat/completions")
        {
            Content = JsonContent.Create(new ChatRequest(o.Model, messages.Select(m => new ChatMessage(m.Role, m.Content)).ToList(),
                temperature, maxTokens), options: Json),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.ApiKey);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(o.TimeoutSeconds));
        try
        {
            using var response = await http.SendAsync(request, cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                // The body can echo the prompt; log only the status.
                logger.LogWarning("AI provider returned {Status}", (int)response.StatusCode);
                throw new AiProviderException($"Provider returned {(int)response.StatusCode}.");
            }
            var body = await response.Content.ReadFromJsonAsync<ChatResponse>(Json, cts.Token);
            var text = body?.Choices?.FirstOrDefault()?.Message?.Content;
            if (string.IsNullOrWhiteSpace(text)) throw new AiProviderException("Empty reply.");
            return text.Trim();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("AI provider call failed: {Error}", e.GetType().Name);
            throw new AiProviderException("Provider call failed.", e);
        }
    }

    private record ChatRequest(string Model, List<ChatMessage> Messages, double Temperature,
        [property: JsonPropertyName("max_tokens")] int MaxTokens);
    private record ChatMessage(string Role, string Content);
    private record ChatResponse(List<Choice>? Choices);
    private record Choice(ChatMessage? Message);
}
