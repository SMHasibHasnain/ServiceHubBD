using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ServiceHub.Api.Common;
using ServiceHub.Api.Data;
using ServiceHub.Api.Domain.Entities;

namespace ServiceHub.Api.Features.Ai;

/// <summary>
/// The AI features: drafts and suggestions only. Nothing here saves or sends anything; a person reads, edits and
/// decides. Rules for every call:
/// <list type="bullet">
/// <item>Phone numbers, emails and links are removed before text leaves the server, and customer names are never sent.</item>
/// <item>Verification documents (IDs, licences) are never sent; moderator checks see only the submitted text.</item>
/// <item>Daily limits per business, per staff member and for the platform keep usage inside the free quota.</item>
/// <item>Drafts for public pages have contact details removed again (the model can invent them).</item>
/// </list>
/// </summary>
public class AiService(AppDbContext db, IAiClient ai, IOptions<AiOptions> options)
{
    public const string ReviewReply = "review_reply";
    public const string WriteNotice = "write_notice";
    public const string WriteService = "write_service";
    public const string WriteAbout = "write_about";
    public const string ReportTriage = "report_triage";
    public const string VerificationCheck = "verification_check";
    public const string Insight = "insight";
    public const string Chat = "chat";

    private const string Voice =
        "তুমি বাংলাদেশের একটি স্থানীয় সেবা প্ল্যাটফর্ম ServiceHub BD-এর লেখা-সহকারী। সবসময় সহজ, ভদ্র, প্রমিত বাংলায় লেখো। " +
        "অতিরঞ্জন, ইমোজি, বিস্ময়চিহ্ন আর বানানো তথ্য বাদ দাও। ফোন নম্বর, ইমেইল, লিংক বা ঠিকানা কখনও লিখবে না। " +
        "শুধু চাওয়া লেখাটি দেবে, কোনো ভূমিকা বা ব্যাখ্যা নয়।";

    /// <summary>The same rules for an answer the chat assistant gives in English or Banglish.</summary>
    private static string VoiceFor(string? lang) => lang switch
    {
        "en" => "You are the writing assistant of ServiceHub BD, a local service platform in Bangladesh. Always write simple, polite English. " +
                "No hype, emoji, exclamation marks or invented facts. Never write phone numbers, e-mails, links or addresses. Give only the requested text.",
        "banglish" => "You are the writing assistant of ServiceHub BD, a local service platform in Bangladesh. Always write in Banglish: Bangla words in English letters. " +
                      "No hype, emoji, exclamation marks or invented facts. Never write phone numbers, e-mails, links or addresses. Give only the requested text.",
        _ => Voice,
    };

    public bool Enabled => ai.Enabled;

    // ---------------- business drafts ----------------

    public async Task<string> ReviewReplyAsync(Guid userId, Guid businessId, string businessName, string serviceName, short rating, string? comment)
    {
        var prompt =
            $"ব্যবসা: {Clean(businessName)}\nসেবা: {Clean(serviceName)}\nরেটিং: {rating}/5\n" +
            $"গ্রাহকের মন্তব্য: {(string.IsNullOrWhiteSpace(comment) ? "(মন্তব্য নেই)" : Clean(comment))}\n\n" +
            "ব্যবসার পক্ষ থেকে এই রিভিউর একটি ছোট উত্তর লেখো (২-৪ বাক্য)। ধন্যবাদ দাও। খারাপ রেটিং হলে দুঃখ প্রকাশ করো, " +
            "সমস্যাটি স্বীকার করো আর ঠিক করার চেষ্টার কথা বলো, তর্ক বা দোষারোপ নয়। গ্রাহকের নাম ব্যবহার করবে না।";
        var text = await RunAsync(userId, businessId, ReviewReply, prompt, 0.5, 900);
        return Limit(ContactGuard.Redact(text), 2000);
    }

    public record NoticeDraft(string Title, string Body);

    public async Task<NoticeDraft> NoticeAsync(Guid userId, Guid businessId, string businessName, string hint)
    {
        var prompt =
            $"ব্যবসা: {Clean(businessName)}\nমালিক যা জানাতে চান: {Clean(hint)}\n\n" +
            "এই ব্যবসার পাবলিক পেজের নোটিশ বোর্ডের জন্য একটি নোটিশ লেখো। " +
            "জরুরি নিয়ম: মালিক যে তারিখ, মেয়াদ, সময়, শর্ত বা সংখ্যা ওপরে বলেননি, তা কোনোভাবেই লিখবে না। " +
            "মেয়াদ বলা না থাকলে \"সীমিত সময়ের জন্য\" জাতীয় কথাও লিখবে না। " +
            "শুধু এই JSON দাও: " +
            "{\"title\": \"ছোট শিরোনাম, শেষে দাঁড়ি নয়\", \"body\": \"২-৩ বাক্যের লেখা\"}";
        var json = await RunJsonAsync(userId, businessId, WriteNotice, prompt, 0.2, 900);
        return new NoticeDraft(
            Limit(ContactGuard.Redact(Str(json, "title")).TrimEnd('।', '.'), 120),
            Limit(ContactGuard.Redact(Str(json, "body")), 1000));
    }

    public record ServiceDraft(string ShortDescription, string Description);

    public async Task<ServiceDraft> ServiceAsync(Guid userId, Guid businessId, string serviceName, string category, string? priceText, string? hint)
    {
        var prompt =
            $"সেবার নাম: {Clean(serviceName)}\nক্যাটাগরি: {Clean(category)}\n" +
            (priceText is null ? "" : $"দাম: {Clean(priceText)}\n") +
            (string.IsNullOrWhiteSpace(hint) ? "" : $"মালিকের নোট: {Clean(hint)}\n") +
            "\nগ্রাহকদের জন্য এই সেবার বিবরণ লেখো: কী কী করা হয়, কাদের জন্য, কী আশা করতে পারেন। দাম বা সময় নিজে থেকে বানাবে না। " +
            "শুধু এই JSON দাও: {\"shortDescription\": \"এক বাক্য, ১৫০ অক্ষরের মধ্যে\", \"description\": \"৩-৫ বাক্য\"}";
        var json = await RunJsonAsync(userId, businessId, WriteService, prompt, 0.5, 1000);
        return new ServiceDraft(Limit(ContactGuard.Redact(Str(json, "shortDescription")), 300),
            Limit(ContactGuard.Redact(Str(json, "description")), 1500));
    }

    public async Task<string> AboutAsync(Guid userId, Guid businessId, string name, string category, string? zone,
        IEnumerable<string> services, int? establishedYear, string? hint)
    {
        var list = string.Join(", ", services.Take(12).Select(Clean));
        var prompt =
            $"ব্যবসা: {Clean(name)}\nক্যাটাগরি: {Clean(category)}\n" +
            (zone is null ? "" : $"এলাকা: {Clean(zone)}\n") +
            (establishedYear is null ? "" : $"প্রতিষ্ঠা: {establishedYear}\n") +
            (list.Length == 0 ? "" : $"সেবা: {list}\n") +
            (string.IsNullOrWhiteSpace(hint) ? "" : $"মালিকের নোট: {Clean(hint)}\n") +
            "\nপাবলিক পেজের \"পরিচিতি\" অংশের জন্য ৩-৫ বাক্যের একটি বিবরণ লেখো। শুধু ওপরের তথ্য ব্যবহার করো; " +
            "পুরস্কার, অভিজ্ঞতার বছর বা গ্রাহকসংখ্যার মতো কিছু বানাবে না।";
        var text = await RunAsync(userId, businessId, WriteAbout, prompt, 0.5, 1000);
        return Limit(ContactGuard.Redact(text), 2000);
    }

    /// <summary>One plain sentence about a business's period, from aggregate numbers only (no customer data).</summary>
    /// <param name="lang"><c>en</c> or <c>banglish</c> answers in that language (the chat assistant); anything else in Bangla.</param>
    public async Task<string> InsightAsync(Guid userId, Guid businessId, string facts, string? lang = null)
    {
        var prompt =
            $"একটি ব্যবসার গত সময়ের হিসাব (আগের সমান সময়ের সাথে তুলনা সহ):\n{facts}\n\n" +
            "ব্যবসার মালিকের জন্য সবচেয়ে গুরুত্বপূর্ণ পরিবর্তনটা এক বা দুই বাক্যে বলো, সংখ্যা সহ। " +
            "যা নেই তা অনুমান করবে না। তথ্য কম হলে সেটাই বলো।" +
            lang switch
            {
                "en" => "\n\nWrite the answer in English.",
                "banglish" => "\n\nUttor Banglish-e likho (Bangla shobdo English okkhore).",
                _ => "",
            };
        return Limit(await RunAsync(userId, businessId, Insight, prompt, 0.2, 700, VoiceFor(lang)), 400);
    }

    // ---------------- moderator suggestions ----------------

    public record Triage(string Urgency, string Reason, string SuggestedAction);

    public async Task<Triage> TriageReportAsync(Guid userId, string reason, string? description, string target,
        string? reviewComment, int sameTargetReports)
    {
        var prompt =
            $"রিপোর্টের কারণ: {reason}\nকিসের বিরুদ্ধে: {target}\n" +
            $"রিপোর্টকারীর লেখা: {(string.IsNullOrWhiteSpace(description) ? "(নেই)" : Clean(description))}\n" +
            (reviewComment is null ? "" : $"রিপোর্ট করা রিভিউ: {Clean(reviewComment)}\n") +
            $"একই বিষয়ে মোট রিপোর্ট: {sameTargetReports}\n\n" +
            "তুমি মডারেটরকে সাহায্য করছ, সিদ্ধান্ত মডারেটর নেবেন। নিরাপত্তা, প্রতারণা বা হয়রানির ঝুঁকি থাকলে জরুরি ধরো। " +
            "শুধু এই JSON দাও: {\"urgency\": \"high|medium|low\", \"reason\": \"এক বাক্যে কেন\", \"suggestedAction\": \"মডারেটর আগে কী দেখবেন, এক বাক্যে\"}";
        var json = await RunJsonAsync(userId, null, ReportTriage, prompt, 0.1, 800);
        var urgency = Str(json, "urgency").ToLowerInvariant();
        return new Triage(urgency is "high" or "medium" or "low" ? urgency : "medium",
            Limit(Str(json, "reason"), 300), Limit(Str(json, "suggestedAction"), 300));
    }

    public record CheckFlag(string Severity, string Text);
    public record VerificationCheckResult(string Summary, List<CheckFlag> Flags);

    /// <summary>Looks for obvious mismatches in what the business submitted. Text only: documents never leave the server.</summary>
    public async Task<VerificationCheckResult> CheckVerificationAsync(Guid userId, string submittedText)
    {
        var prompt =
            $"একটি ব্যবসা যাচাইয়ের জন্য এই তথ্য জমা দিয়েছে:\n{Clean(submittedText)}\n\n" +
            "স্পষ্ট অসঙ্গতি খোঁজো: ক্যাটাগরির সাথে সেবা না মেলা, অস্পষ্ট ঠিকানা, ভুয়া মনে হওয়া নাম, বিবরণে নিষিদ্ধ বা বিভ্রান্তিকর কথা, " +
            "দামের অস্বাভাবিকতা। কিছু না পেলে flags খালি রাখো। সিদ্ধান্ত মডারেটর নেবেন। " +
            "শুধু এই JSON দাও: {\"summary\": \"এক বাক্য\", \"flags\": [{\"severity\": \"high|medium|low\", \"text\": \"এক বাক্য\"}]}";
        var json = await RunJsonAsync(userId, null, VerificationCheck, prompt, 0.1, 1200);
        var flags = new List<CheckFlag>();
        if (json.TryGetProperty("flags", out var arr) && arr.ValueKind == JsonValueKind.Array)
            foreach (var f in arr.EnumerateArray().Take(8))
            {
                var sev = Str(f, "severity").ToLowerInvariant();
                var text = Limit(Str(f, "text"), 300);
                if (text.Length > 0) flags.Add(new CheckFlag(sev is "high" or "medium" or "low" ? sev : "medium", text));
            }
        return new VerificationCheckResult(Limit(Str(json, "summary"), 300), flags);
    }

    // ---------------- chat assistant ----------------

    /// <summary>
    /// One chat turn sent as given (system prompt and history are built by <see cref="ChatService"/>, already redacted).
    /// Counts against the chat limit of the user, or of the guest's <paramref name="clientKey"/>, and the platform limit.
    /// </summary>
    public async Task<string> ChatAsync(Guid? userId, string clientKey, IReadOnlyList<AiMessage> messages)
    {
        if (!ai.Enabled)
            throw new AppException(503, "ai_unavailable", "AI সহায়তা এখন চালু নেই।");
        var o = options.Value;
        var since = BdTime.ToUtc(BdTime.Today(), TimeOnly.MinValue);
        var today = db.AiUsages.Where(u => u.CreatedAt >= since);
        if (await today.CountAsync() >= o.PlatformPerDay)
            throw new AppException(429, "ai_limit", "আজকের AI সহায়তার সীমা শেষ। কাল আবার চেষ্টা করুন।");
        var used = userId is { } uid
            ? await today.CountAsync(u => u.UserId == uid && u.Feature == Chat)
            : await today.CountAsync(u => u.ClientKey == clientKey && u.Feature == Chat);
        if (used >= (userId is null ? o.ChatPerGuestPerDay : o.ChatPerUserPerDay))
            throw new AppException(429, "ai_limit", userId is null
                ? "আজকের মতো সহায়কের সাথে কথা বলার সীমা শেষ। লগইন করলে আরও প্রশ্ন করতে পারবেন।"
                : "আজকের মতো সহায়কের সাথে কথা বলার সীমা শেষ। কাল আবার চেষ্টা করুন।");

        var usage = new AiUsage
        {
            UserId = userId ?? Guid.Empty, ClientKey = userId is null ? clientKey : null, Feature = Chat, CreatedAt = DateTime.UtcNow,
        };
        db.AiUsages.Add(usage);
        try
        {
            var text = await ai.CompleteAsync(messages, 0.2, 1200);
            usage.Succeeded = true;
            return text;
        }
        catch (AiProviderException)
        {
            throw new AppException(502, "ai_failed", "AI এখন উত্তর দিতে পারছে না। একটু পরে আবার চেষ্টা করুন।");
        }
        finally
        {
            await db.SaveChangesAsync();
        }
    }

    // ---------------- plumbing ----------------

    private async Task<string> RunAsync(Guid userId, Guid? businessId, string feature, string prompt, double temperature, int maxTokens,
        string? system = null)
    {
        if (!ai.Enabled)
            throw new AppException(503, "ai_unavailable", "AI সহায়তা এখন চালু নেই।");
        await EnsureQuotaAsync(userId, businessId);

        var usage = new AiUsage { UserId = userId, BusinessId = businessId, Feature = feature, CreatedAt = DateTime.UtcNow };
        db.AiUsages.Add(usage);
        try
        {
            var text = await ai.CompleteAsync([new AiMessage("system", system ?? Voice), new AiMessage("user", prompt)], temperature, maxTokens);
            usage.Succeeded = true;
            return text;
        }
        catch (AiProviderException)
        {
            throw new AppException(502, "ai_failed", "AI এখন উত্তর দিতে পারছে না। একটু পরে আবার চেষ্টা করুন।");
        }
        finally
        {
            // Failed calls count too: the provider's quota counts them.
            await db.SaveChangesAsync();
        }
    }

    private async Task<JsonElement> RunJsonAsync(Guid userId, Guid? businessId, string feature, string prompt, double temperature, int maxTokens)
    {
        var text = await RunAsync(userId, businessId, feature, prompt, temperature, maxTokens);
        // Models sometimes wrap JSON in prose or code fences; take the outermost object.
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start >= 0 && end > start)
        {
            try
            {
                using var doc = JsonDocument.Parse(text[start..(end + 1)]);
                return doc.RootElement.Clone();
            }
            catch (JsonException) { /* fall through */ }
        }
        throw new AppException(502, "ai_failed", "AI-এর উত্তর বোঝা যায়নি। আবার চেষ্টা করুন।");
    }

    private async Task EnsureQuotaAsync(Guid userId, Guid? businessId)
    {
        var o = options.Value;
        var since = BdTime.ToUtc(BdTime.Today(), TimeOnly.MinValue);
        var today = db.AiUsages.Where(u => u.CreatedAt >= since);
        if (await today.CountAsync() >= o.PlatformPerDay)
            throw new AppException(429, "ai_limit", "আজকের AI সহায়তার সীমা শেষ। কাল আবার চেষ্টা করুন।");
        var mine = businessId is null
            ? await today.CountAsync(u => u.UserId == userId && u.BusinessId == null && u.Feature != Chat) >= o.PerStaffPerDay
            : await today.CountAsync(u => u.BusinessId == businessId) >= o.PerBusinessPerDay;
        if (mine)
            throw new AppException(429, "ai_limit", "আজ এই কাজের জন্য AI সহায়তার সীমা শেষ। কাল আবার চেষ্টা করুন।");
    }

    /// <summary>Contact details removed and whitespace tidied; cut so one field can't flood the prompt.</summary>
    private static string Clean(string? text) => Limit(ContactGuard.Redact(text).Trim(), 1500);

    private static string Limit(string text, int max) => text.Length <= max ? text.Trim() : text[..max].TrimEnd() + "…";

    private static string Str(JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : "";
}
