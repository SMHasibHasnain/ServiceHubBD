namespace ServiceHub.Api.Domain.Entities;

/// <summary>
/// One call to the AI provider, kept to enforce the daily limits (the free tier has a hard daily quota) and to see
/// which features people use. No prompt or reply text is stored.
/// </summary>
public class AiUsage
{
    public long Id { get; set; }
    /// <summary>The signed-in user, or <see cref="Guid.Empty"/> for a guest using the chat assistant.</summary>
    public Guid UserId { get; set; }
    /// <summary>For guest chat only: a SHA-256 of the caller's IP address (never the address itself), to count the guest limit.</summary>
    public string? ClientKey { get; set; }
    public Guid? BusinessId { get; set; }
    /// <summary>e.g. <c>review_reply</c>, <c>write_notice</c>, <c>report_triage</c>, <c>insight</c>.</summary>
    public string Feature { get; set; } = "";
    public bool Succeeded { get; set; }
    public DateTime CreatedAt { get; set; }
}
