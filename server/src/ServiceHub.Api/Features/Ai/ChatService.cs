using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using ServiceHub.Api.Access;
using ServiceHub.Api.Common;
using ServiceHub.Api.Data;
using ServiceHub.Api.Domain;
using ServiceHub.Api.Features.Businesses;

namespace ServiceHub.Api.Features.Ai;

public record ChatTurn([Required] string Role, [Required, StringLength(600, MinimumLength = 1)] string Content);

/// <summary>The conversation so far (kept only in the browser tab) and, inside a business workspace, that business.</summary>
public record ChatRequest([Required, MinLength(1), MaxLength(12)] List<ChatTurn> Messages, Guid? BusinessId);

public record ChatBookingDto(string Number, string ServiceName, string BusinessName, string BusinessSlug, DateTime StartAt, string Status);

/// <summary>
/// One assistant reply. <see cref="Kind"/> says what else came with it: business cards found in our own database,
/// the user's own bookings, a notice draft, or a link to a page. Nothing here is saved or sent anywhere.
/// </summary>
public record ChatReplyDto(string Reply, string Kind, List<BusinessCardDto>? Businesses = null, string? SearchUrl = null,
    List<ChatBookingDto>? Bookings = null, AiService.NoticeDraft? Notice = null, string? LinkUrl = null, string? LinkLabel = null);

/// <summary>
/// The chat assistant. The model only reads the question and says what is wanted (a search, a help answer, the
/// user's bookings, a notice draft, a performance summary). Businesses, prices and bookings always come from our
/// database, so the model can't invent a business or a price. Rules:
/// <list type="bullet">
/// <item>Contact details are removed from every message before it leaves the server; the user's bookings are never sent.</item>
/// <item>Guests may search and ask how the platform works; "my bookings" needs a login; business help needs the matching permission.</item>
/// <item>Each message counts against a daily limit per user (or per hashed IP for guests) and the platform limit.</item>
/// </list>
/// </summary>
public class ChatService(AppDbContext db, AiService ai, ICurrentUser me, IHttpContextAccessor http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ChatReplyDto> ReplyAsync(ChatRequest req)
    {
        var userId = me.Id;
        var clientKey = Tokens.Sha256("chat:" + (http.HttpContext?.Connection.RemoteIpAddress?.ToString() ?? "unknown"));

        // Business context only counts when the user really belongs to that business.
        string? businessName = null;
        bool canWrite = false, canAnalytics = false;
        if (userId is not null && req.BusinessId is { } bid)
        {
            canWrite = await HasPermissionAsync(userId.Value, bid, P.BusinessUpdate);
            canAnalytics = await HasPermissionAsync(userId.Value, bid, P.AnalyticsView);
            if (canWrite || canAnalytics)
                businessName = await db.Businesses.Where(b => b.Id == bid).Select(b => b.Name).FirstOrDefaultAsync();
        }

        var messages = new List<AiMessage> { new("system", await SystemPromptAsync(userId is not null, businessName, canWrite, canAnalytics)) };
        foreach (var t in req.Messages.TakeLast(8))
            messages.Add(new AiMessage(t.Role == "assistant" ? "assistant" : "user", Limit(ContactGuard.Redact(t.Content), 600)));

        var raw = await ai.ChatAsync(userId, clientKey, messages);
        var plan = Parse(raw);
        var lang = plan.Lang;

        switch (plan.Intent)
        {
            case "search":
                return await SearchAsync(plan, lang);
            case "my_bookings":
                if (userId is null)
                    return new ChatReplyDto(Text(lang, "login"), "link", LinkUrl: "/login", LinkLabel: Text(lang, "loginLink"));
                return await BookingsAsync(userId.Value, lang);
            case "notice" when businessName is not null && canWrite:
            {
                var hint = string.IsNullOrWhiteSpace(plan.NoticeHint) ? LastUser(req) : plan.NoticeHint;
                var draft = await ai.NoticeAsync(userId!.Value, req.BusinessId!.Value, businessName, Limit(hint, 500));
                return new ChatReplyDto(Text(lang, "notice"), "notice", Notice: draft,
                    LinkUrl: $"/w/{req.BusinessId}/page/notices", LinkLabel: Text(lang, "noticeLink"));
            }
            case "insight" when businessName is not null && canAnalytics:
            {
                var facts = await FactsAsync(req.BusinessId!.Value);
                var line = await ai.InsightAsync(userId!.Value, req.BusinessId!.Value, facts, lang);
                return new ChatReplyDto(line, "insight", LinkUrl: $"/w/{req.BusinessId}/analytics", LinkLabel: Text(lang, "analyticsLink"));
            }
            case "notice" or "insight":
                return new ChatReplyDto(Text(lang, "needBusiness"), "help");
            default:
                var reply = Limit(ContactGuard.Redact(plan.Reply), 1200);
                return new ChatReplyDto(reply.Length > 0 ? reply : Text(lang, "unclear"), "help");
        }
    }

    // ---------------- what the model decides ----------------

    private record Plan(string Intent, string Lang, string Reply, int? CategoryId, string? Area, string? Keywords,
        bool HomeService, bool Emergency, decimal? MinRating, string? NoticeHint);

    private static Plan Parse(string raw)
    {
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if (start >= 0 && end > start)
        {
            try
            {
                using var doc = JsonDocument.Parse(raw[start..(end + 1)]);
                var r = doc.RootElement;
                var s = r.TryGetProperty("search", out var sv) && sv.ValueKind == JsonValueKind.Object ? sv : default;
                var intent = Str(r, "intent").ToLowerInvariant();
                var lang = Str(r, "lang").ToLowerInvariant();
                return new Plan(
                    intent is "search" or "help" or "my_bookings" or "notice" or "insight" ? intent : "help",
                    lang is "en" or "banglish" ? lang : "bn",
                    Str(r, "reply"),
                    Int(s, "categoryId"), NullIfEmpty(Str(s, "area")), NullIfEmpty(Str(s, "keywords")),
                    Bool(s, "homeService"), Bool(s, "emergency"), Dec(s, "minRating"),
                    r.TryGetProperty("notice", out var n) ? NullIfEmpty(Str(n, "hint")) : null);
            }
            catch (JsonException) { /* fall through to plain text */ }
        }
        // Not JSON: treat the text as a help answer.
        return new Plan("help", "bn", raw, null, null, null, false, false, null, null);
    }

    private async Task<string> SystemPromptAsync(bool signedIn, string? businessName, bool canWrite, bool canAnalytics)
    {
        var categories = await db.Categories.AsNoTracking().Where(c => c.Status == RecordStatus.Active)
            .OrderBy(c => c.SortOrder).Select(c => new { c.Id, c.NameBn, c.NameEn }).ToListAsync();
        var plans = await db.SubscriptionPlans.AsNoTracking().Where(p => p.IsPublic).OrderBy(p => p.SortOrder)
            .Select(p => new { p.NameBn, p.NameEn, p.PriceMonthly, p.PriceYearly }).ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("You are the help assistant of ServiceHub BD, a Bangladeshi website where people find verified local service businesses (electricians, AC repair, cleaning, salons, tutors...) and book a time slot. Businesses run their bookings, page and team here.");
        sb.AppendLine("Read the user's latest message (with the conversation for context) and answer with ONE JSON object only, no other text:");
        sb.AppendLine("{\"intent\": \"search|help|my_bookings|notice|insight\", \"lang\": \"bn|en|banglish\", \"reply\": \"...\", \"search\": {\"categoryId\": number|null, \"area\": \"place name as written\"|null, \"keywords\": \"service words\"|null, \"homeService\": bool, \"emergency\": bool, \"minRating\": number|null}, \"notice\": {\"hint\": \"what the notice should say\"}}");
        sb.AppendLine();
        sb.AppendLine("intent:");
        sb.AppendLine("- search: the user wants to find a service or business. Fill \"search\". Use categoryId only from the list below; put the place (thana, area, district) in area; homeService true only if they want someone to come home; emergency true only for urgent/emergency. For search, reply is ONE short sentence introducing the results, with no business names, prices or counts (the website adds the real list).");
        sb.AppendLine("- my_bookings: ONLY when the user asks for the status or time of their own existing bookings (\"what happened to my booking?\", \"amar booking er ki obostha\", \"when is my appointment?\"). reply: one short sentence. A \"how do I ...\" question about bookings (how to book, change time, cancel, review) is help, not my_bookings.");
        sb.AppendLine("- notice: the business owner wants help writing a notice/offer for their page. Put what it should say in notice.hint.");
        sb.AppendLine("- insight: the business owner asks how their business is doing or why bookings went up or down.");
        sb.AppendLine("- help: anything else about using ServiceHub BD. Answer in reply from the FACTS below only, in at most 5 short sentences. If the facts don't cover it, say you don't know and suggest the relevant page. If the question is not about ServiceHub BD, politely say you can only help with ServiceHub BD.");
        sb.AppendLine();
        sb.AppendLine("lang: look at the letters of the user's latest message. Bangla script (আমার বুকিং) → \"bn\". English words in English letters (How do I book?) → \"en\". " +
                      "Bangla words written in English letters (amar booking er ki obostha, ei mashe kemon cholche, barite eshe AC thik korbe) → \"banglish\", never \"bn\". " +
                      "Write reply in that same language and script.");
        sb.AppendLine("Never: invent businesses, prices, phone numbers, addresses or availability; say a booking was made, changed or cancelled (you cannot do that; tell them where to do it); give medical, legal or financial advice; ask for passwords, OTP codes or payment details.");
        sb.AppendLine();
        sb.AppendLine("Categories (id: Bangla / English):");
        foreach (var c in categories) sb.Append(c.Id).Append(": ").Append(c.NameBn).Append(" / ").AppendLine(c.NameEn);
        sb.AppendLine();
        sb.AppendLine("FACTS about ServiceHub BD:");
        sb.AppendLine("- Only businesses checked and approved by a moderator are shown; the verified badge (যাচাইকৃত) means that. An inspector may visit the place first.");
        sb.AppendLine("- Booking: open a business, press বুক করুন on a service, pick a date and a free time, answer the business's questions, give the address, press বুকিং নিশ্চিত করুন. Booking is free; the customer pays the business after the job. The business confirms or rejects the request.");
        sb.AppendLine("- My bookings (বুকিং in the menu): tabs আসন্ন, সম্পন্ন, বাতিল. সময় বদলান asks for a new time; the old time stays until the business accepts. বাতিল করুন cancels before the start time, with a reason.");
        sb.AppendLine("- Reviews: only after a completed booking, once per booking, 1-5 stars, a comment and up to 4 photos. Businesses can reply once but cannot delete reviews.");
        sb.AppendLine("- Save a business with সংরক্ষণ করুন; saved ones are under সংরক্ষিত and you are told about their new notices. Report a fake page or content with the রিপোর্ট links.");
        sb.AppendLine("- Account: register with name, mobile number and a password of at least 8 characters. Verify the phone in প্রোফাইল with a 6-digit SMS code. One account can switch between customer, business and staff workspaces from the menu with your name.");
        sb.AppendLine("- Start a business page: ব্যবসা পেজ খুলুন, three steps (basic info, location, hours), add services, then submit for verification in ব্যবসার সেটিংস > যাচাইকরণ. After approval the page goes public and a 14-day Pro trial starts.");
        sb.Append("- Plans: ");
        sb.AppendJoin("; ", plans.Select(p => $"{p.NameEn} ({p.NameBn}) {Taka(p.PriceMonthly)} per month, {Taka(p.PriceYearly)} per year"));
        sb.AppendLine(". Pay by bKash, Nagad or bank transfer and enter the TrxID in সাবস্ক্রিপশন; an admin checks it. Money never buys ranking or the verified badge. Full details on the pricing page (দাম).");
        sb.AppendLine();
        sb.AppendLine(signedIn ? "The user is signed in." : "The user is a guest (not signed in); for my_bookings they must log in.");
        if (businessName is not null)
            sb.AppendLine($"The user is working in their business workspace \"{businessName}\". " +
                          (canWrite ? "They can get notice drafts. " : "They cannot edit the page. ") +
                          (canAnalytics ? "They can see performance (insight)." : "They cannot see analytics."));
        else
            sb.AppendLine("No business workspace is open, so notice and insight are not available; answer such questions as help and say to open the business workspace.");
        return sb.ToString();
    }

    // ---------------- actions on our own data ----------------

    private async Task<ChatReplyDto> SearchAsync(Plan plan, string lang)
    {
        int? categoryId = plan.CategoryId is { } cid && await db.Categories.AnyAsync(c => c.Id == cid && c.Status == RecordStatus.Active) ? cid : null;
        int? zoneId = plan.Area is null ? null : await FindZoneAsync(plan.Area);
        var keywords = categoryId is null ? plan.Keywords : null;
        if (categoryId is null && zoneId is null && keywords is null && plan.Area is not null) keywords = plan.Area;

        var query = new SearchQuery(keywords, categoryId, zoneId, plan.HomeService ? true : null, plan.Emergency ? true : null,
            plan.MinRating is > 0 and <= 5 ? plan.MinRating : null, PageSize: 4);
        var result = await BusinessSearch.RunAsync(db, query);
        var reply = Limit(ContactGuard.Redact(plan.Reply), 300);
        if (result.Total == 0 && (query.HomeService is not null || query.EmergencyService is not null || query.MinRating is not null))
        {
            // Nothing matched every wish: show what exists for the service and area instead, and say so.
            query = query with { HomeService = null, EmergencyService = null, MinRating = null };
            result = await BusinessSearch.RunAsync(db, query);
            if (result.Total > 0) reply = Text(lang, "relaxed");
        }
        if (result.Total == 0)
            return new ChatReplyDto(Text(lang, "none"), "search", [], SearchUrl(query));
        return new ChatReplyDto(reply.Length > 0 ? reply : Text(lang, "found"), "search", result.Items.ToList(), SearchUrl(query));
    }

    /// <summary>A zone by name: an exact Bangla or English name first, else the largest area whose name contains it.</summary>
    private async Task<int?> FindZoneAsync(string area)
    {
        var term = area.Trim();
        if (term.Length < 2) return null;
        var exact = await db.GeoZones.AsNoTracking()
            .Where(z => z.IsActive && (z.NameBn == term || EF.Functions.ILike(z.NameEn, term) || EF.Functions.ILike(z.Slug, term)))
            .OrderBy(z => z.Depth).Select(z => (int?)z.Id).FirstOrDefaultAsync();
        if (exact is not null) return exact;
        var like = $"%{term}%";
        return await db.GeoZones.AsNoTracking()
            .Where(z => z.IsActive && (EF.Functions.ILike(z.NameBn, like) || EF.Functions.ILike(z.NameEn, like)))
            .OrderBy(z => z.Depth).Select(z => (int?)z.Id).FirstOrDefaultAsync();
    }

    private static string SearchUrl(SearchQuery q)
    {
        var parts = new List<string>();
        if (q.Q is not null) parts.Add("q=" + Uri.EscapeDataString(q.Q));
        if (q.CategoryId is not null) parts.Add("categoryId=" + q.CategoryId);
        if (q.ZoneId is not null) parts.Add("zoneId=" + q.ZoneId);
        if (q.HomeService == true) parts.Add("homeService=true");
        if (q.EmergencyService == true) parts.Add("emergencyService=true");
        if (q.MinRating is not null) parts.Add("minRating=" + q.MinRating.Value.ToString(CultureInfo.InvariantCulture));
        return "/search" + (parts.Count > 0 ? "?" + string.Join('&', parts) : "");
    }

    /// <summary>The user's own upcoming and latest bookings, read here and never sent to the model.</summary>
    private async Task<ChatReplyDto> BookingsAsync(Guid userId, string lang)
    {
        var now = DateTime.UtcNow;
        var open = new[] { BookingStatus.Pending, BookingStatus.Confirmed, BookingStatus.Rescheduled };
        var mine = db.Bookings.AsNoTracking().Where(b => b.CustomerUserId == userId);
        var upcoming = await mine.Where(b => b.StartAt >= now && open.Contains(b.Status))
            .OrderBy(b => b.StartAt).Take(3)
            .Select(b => new { b.BookingNumber, b.ServiceName, b.Business.Name, b.Business.Slug, b.StartAt, b.Status })
            .ToListAsync();
        var recent = await mine.Where(b => !(b.StartAt >= now && open.Contains(b.Status)))
            .OrderByDescending(b => b.StartAt).Take(3 - Math.Min(upcoming.Count, 2))
            .Select(b => new { b.BookingNumber, b.ServiceName, b.Business.Name, b.Business.Slug, b.StartAt, b.Status })
            .ToListAsync();
        var list = upcoming.Concat(recent)
            .Select(b => new ChatBookingDto(b.BookingNumber, b.ServiceName, b.Name, b.Slug, b.StartAt, SnakeCase.FromEnum(b.Status)))
            .ToList();
        return list.Count == 0
            ? new ChatReplyDto(Text(lang, "noBookings"), "bookings", Bookings: [], LinkUrl: "/search", LinkLabel: Text(lang, "searchLink"))
            : new ChatReplyDto(Text(lang, "bookings"), "bookings", Bookings: list, LinkUrl: "/me/bookings", LinkLabel: Text(lang, "bookingsLink"));
    }

    /// <summary>Totals for the last 30 days against the 30 before: counts and money only, no customer data.</summary>
    private async Task<string> FactsAsync(Guid businessId)
    {
        var now = DateTime.UtcNow;
        var from = now.AddDays(-30);
        var prevFrom = now.AddDays(-60);
        var rows = await db.Bookings.AsNoTracking().Where(b => b.BusinessId == businessId && b.CreatedAt >= prevFrom)
            .Select(b => new { b.CreatedAt, b.Status, Price = b.FinalPrice ?? b.QuotedPrice, b.ServiceName }).ToListAsync();
        var cur = rows.Where(r => r.CreatedAt >= from).ToList();
        var prev = rows.Where(r => r.CreatedAt < from).ToList();
        string Line(string label, double a, double b) => $"{label}: {a.ToString(CultureInfo.InvariantCulture)} (আগে {b.ToString(CultureInfo.InvariantCulture)})";
        var sb = new StringBuilder("সময়: গত ৩০ দিন, আগের ৩০ দিনের সাথে তুলনা\n");
        sb.AppendLine(Line("বুকিং এসেছে", cur.Count, prev.Count));
        sb.AppendLine(Line("সম্পন্ন", cur.Count(r => r.Status == BookingStatus.Completed), prev.Count(r => r.Status == BookingStatus.Completed)));
        sb.AppendLine(Line("বাতিল বা প্রত্যাখ্যাত", cur.Count(r => r.Status is BookingStatus.Cancelled or BookingStatus.Rejected),
            prev.Count(r => r.Status is BookingStatus.Cancelled or BookingStatus.Rejected)));
        sb.AppendLine(Line("আয় (টাকা)", (double)cur.Where(r => r.Status == BookingStatus.Completed).Sum(r => r.Price ?? 0),
            (double)prev.Where(r => r.Status == BookingStatus.Completed).Sum(r => r.Price ?? 0)));
        var top = cur.GroupBy(r => r.ServiceName).OrderByDescending(g => g.Count()).Take(3).Select(g => $"{g.Key} {g.Count()}").ToList();
        if (top.Count > 0) sb.Append("সবচেয়ে বেশি বুক হওয়া সেবা: ").AppendJoin(", ", top).AppendLine();
        return sb.ToString();
    }

    // ---------------- helpers ----------------

    private Task<bool> HasPermissionAsync(Guid userId, Guid businessId, string permission) =>
        db.BusinessMembers.AnyAsync(m => m.BusinessId == businessId && m.UserId == userId && m.Status == MemberStatus.Active &&
                                         m.Role.RolePermissions.Any(rp => rp.Permission.Key == permission));

    private static string LastUser(ChatRequest req) => req.Messages.LastOrDefault(m => m.Role != "assistant")?.Content ?? "";

    /// <summary>Fixed replies for what the server says itself, in the user's language.</summary>
    private static string Text(string lang, string key) => (lang, key) switch
    {
        ("en", "login") => "Please log in to see your bookings.",
        ("banglish", "login") => "Apnar booking dekhte age login korun.",
        (_, "login") => "আপনার বুকিং দেখতে আগে লগইন করুন।",
        ("en", "loginLink") => "Log in", ("banglish", "loginLink") => "Login korun", (_, "loginLink") => "লগইন করুন",
        ("en", "bookings") => "Here are your latest bookings.",
        ("banglish", "bookings") => "Apnar shesher booking gulo:",
        (_, "bookings") => "আপনার সাম্প্রতিক বুকিংগুলো:",
        ("en", "noBookings") => "You have no bookings yet.",
        ("banglish", "noBookings") => "Apnar kono booking nei ekhono.",
        (_, "noBookings") => "আপনার এখনও কোনো বুকিং নেই।",
        ("en", "bookingsLink") => "Open my bookings", ("banglish", "bookingsLink") => "Amar booking", (_, "bookingsLink") => "আমার বুকিং খুলুন",
        ("en", "searchLink") => "Find a service", ("banglish", "searchLink") => "Sheba khujun", (_, "searchLink") => "সেবা খুঁজুন",
        ("en", "found") => "Here are verified businesses that match.",
        ("banglish", "found") => "Ei verified business gulo mile geche.",
        (_, "found") => "মিলে যাওয়া যাচাইকৃত ব্যবসাগুলো:",
        ("en", "relaxed") => "Nothing matched every filter, so here are businesses for that service and area.",
        ("banglish", "relaxed") => "Shob shorto mile emon kichu pai ni, tai oi sheba ar elakar business gulo dilam.",
        (_, "relaxed") => "সব শর্ত মেলে এমন পাইনি, তাই ওই সেবা ও এলাকার ব্যবসাগুলো দেখাচ্ছি।",
        ("en", "none") => "I couldn't find a verified business for that yet. Try another area or open the search page.",
        ("banglish", "none") => "Ekhono emon verified business pai ni. Onno elaka diye dekhun ba search page khulun.",
        (_, "none") => "এমন যাচাইকৃত ব্যবসা এখনও পাইনি। অন্য এলাকা দিয়ে দেখুন বা সার্চ পেজ খুলুন।",
        ("en", "notice") => "Here is a draft notice. Edit it before you post it.",
        ("banglish", "notice") => "Ekta notice-er khosra dilam. Post korar age thik kore nin.",
        (_, "notice") => "নোটিশের একটি খসড়া দিলাম। পোস্ট করার আগে ঠিক করে নিন।",
        ("en", "noticeLink") => "Open the notice board", ("banglish", "noticeLink") => "Notice board", (_, "noticeLink") => "নোটিশ বোর্ড খুলুন",
        ("en", "analyticsLink") => "Open analytics", ("banglish", "analyticsLink") => "Analytics dekhun", (_, "analyticsLink") => "বিশ্লেষণ দেখুন",
        ("en", "needBusiness") => "Open your business workspace and ask me there; I can help with notices and performance only for a business you manage.",
        ("banglish", "needBusiness") => "Apnar business workspace khule shekhane jiggesh korun; ami shudhu apnar manage kora business-er notice ar performance-e help korte pari.",
        (_, "needBusiness") => "আপনার ব্যবসার ওয়ার্কস্পেস খুলে সেখানে জিজ্ঞেস করুন; শুধু আপনার পরিচালিত ব্যবসার নোটিশ ও পারফরম্যান্সে সাহায্য করতে পারি।",
        ("en", _) => "Sorry, I didn't understand. Could you ask in another way?",
        ("banglish", _) => "Dukkhito, bujhte parini. Onno vabe jiggesh korben?",
        _ => "দুঃখিত, বুঝতে পারিনি। অন্যভাবে জিজ্ঞেস করবেন?",
    };

    private static string Taka(decimal v) => "৳" + v.ToString("#,0", CultureInfo.InvariantCulture);
    private static string Limit(string text, int max) => text.Length <= max ? text.Trim() : text[..max].TrimEnd() + "…";
    private static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static string Str(JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : "";
    private static int? Int(JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : null;
    private static decimal? Dec(JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d) ? d : null;
    private static bool Bool(JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.True;
}

/// <summary>The chat assistant endpoint. Open to guests (they get a smaller daily limit and no "my bookings").</summary>
[ApiController]
[Route("api/ai")]
public class ChatController(ChatService chat) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("ai_chat")]
    [HttpPost("chat")]
    public Task<ChatReplyDto> Chat(ChatRequest req) => chat.ReplyAsync(req);
}
