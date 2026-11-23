using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServiceHub.Api.Access;
using ServiceHub.Api.Common;
using ServiceHub.Api.Data;
using ServiceHub.Api.Domain;

namespace ServiceHub.Api.Features.Ai;

public record AiStatusDto(bool Enabled);
public record TextDraftDto(string Text);
public record HintRequest([StringLength(500)] string? Hint);
public record NoticeHintRequest([Required, StringLength(500, MinimumLength = 3)] string Hint);
public record ServiceHintRequest([Required, StringLength(150, MinimumLength = 2)] string Name, int? CategoryId,
    [StringLength(80)] string? PriceText, [StringLength(500)] string? Hint);

/// <summary>
/// AI drafts and suggestions (see <see cref="AiService"/> for the rules). Business drafts are for the business's own
/// team, not platform staff. Moderator suggestions follow the same scope as the moderation screens.
/// </summary>
[ApiController]
[Authorize]
[Route("api")]
public class AiController(AppDbContext db, ICurrentUser me, AccessService access, AiService ai) : ControllerBase
{
    /// <summary>Whether AI help is switched on (an API key is configured), so the client can hide its buttons. Open to guests (the chat assistant is).</summary>
    [AllowAnonymous]
    [HttpGet("ai/status")]
    public AiStatusDto Status() => new(ai.Enabled);

    // ---------------- business drafts ----------------

    [HttpPost("businesses/{businessId:guid}/reviews/{reviewId:guid}/reply-draft")]
    public async Task<ActionResult<TextDraftDto>> ReviewReply(Guid businessId, Guid reviewId)
    {
        await access.RequireBusinessAsync(businessId, P.ReviewsReply);
        var r = await db.Reviews.AsNoTracking().Where(x => x.Id == reviewId && x.BusinessId == businessId)
            .Select(x => new { x.Rating, x.Comment, x.ServiceId }).FirstOrDefaultAsync()
            ?? throw new NotFoundException("রিভিউটি পাওয়া যায়নি।", "review_not_found");
        var serviceName = await db.Services.IgnoreQueryFilters().Where(s => s.Id == r.ServiceId).Select(s => s.Name).FirstOrDefaultAsync() ?? "";
        var businessName = await db.Businesses.Where(b => b.Id == businessId).Select(b => b.Name).FirstAsync();
        return new TextDraftDto(await ai.ReviewReplyAsync(me.RequireId(), businessId, businessName, serviceName, r.Rating, r.Comment));
    }

    [HttpPost("businesses/{businessId:guid}/ai/notice")]
    public async Task<ActionResult<AiService.NoticeDraft>> Notice(Guid businessId, NoticeHintRequest req)
    {
        await access.RequireBusinessAsync(businessId, P.BusinessUpdate);
        var name = await db.Businesses.Where(b => b.Id == businessId).Select(b => b.Name).FirstAsync();
        return await ai.NoticeAsync(me.RequireId(), businessId, name, req.Hint);
    }

    [HttpPost("businesses/{businessId:guid}/ai/service")]
    public async Task<ActionResult<AiService.ServiceDraft>> Service(Guid businessId, ServiceHintRequest req)
    {
        await access.RequireBusinessAsync(businessId, P.ServicesManage);
        var categoryId = req.CategoryId ?? await db.Businesses.Where(b => b.Id == businessId).Select(b => b.CategoryId).FirstAsync();
        var category = await db.Categories.Where(c => c.Id == categoryId).Select(c => c.NameBn).FirstOrDefaultAsync() ?? "";
        return await ai.ServiceAsync(me.RequireId(), businessId, req.Name, category, req.PriceText, req.Hint);
    }

    [HttpPost("businesses/{businessId:guid}/ai/about")]
    public async Task<ActionResult<TextDraftDto>> About(Guid businessId, HintRequest req)
    {
        await access.RequireBusinessAsync(businessId, P.BusinessUpdate);
        var b = await db.Businesses.AsNoTracking().Where(x => x.Id == businessId)
            .Select(x => new
            {
                x.Name, Category = x.Category.NameBn, Zone = x.Zone != null ? x.Zone.NameBn : null, x.EstablishedYear,
                Services = x.Services.Where(s => s.Status == RecordStatus.Active).Select(s => s.Name).ToList(),
            })
            .FirstAsync();
        return new TextDraftDto(await ai.AboutAsync(me.RequireId(), businessId, b.Name, b.Category, b.Zone, b.Services, b.EstablishedYear, req.Hint));
    }

    // ---------------- moderator suggestions ----------------

    [HttpPost("moderation/reports/{id:guid}/triage")]
    public async Task<ActionResult<AiService.Triage>> TriageReport(Guid id)
    {
        var report = await db.Reports.AsNoTracking().Include(r => r.TargetReview).Include(r => r.TargetBusiness)
                         .FirstOrDefaultAsync(r => r.Id == id)
                     ?? throw new NotFoundException("রিপোর্টটি পাওয়া যায়নি।", "report_not_found");
        var businessId = report.TargetBusinessId ?? report.TargetReview?.BusinessId;
        if (businessId is not null) await access.RequireOnBusinessAsync(P.ReportsReview, businessId.Value);
        else await access.RequireGlobalAsync(P.ReportsReview);

        var same = await db.Reports.CountAsync(r => r.TargetType == report.TargetType && r.TargetBusinessId == report.TargetBusinessId &&
                                                    r.TargetReviewId == report.TargetReviewId && r.TargetUserId == report.TargetUserId);
        // Names of the people involved are left out; the business name gives the moderator's context.
        var target = report.TargetType switch
        {
            ReportTarget.Review => "একটি রিভিউ",
            ReportTarget.User => "একজন ব্যবহারকারী",
            _ => report.TargetContentType is null ? $"ব্যবসা \"{report.TargetBusiness?.Name}\"" : $"ব্যবসা \"{report.TargetBusiness?.Name}\"-এর পেজের একটি অংশ ({report.TargetContentType})",
        };
        return await ai.TriageReportAsync(me.RequireId(), SnakeCase.FromEnum(report.Reason), report.Description, target,
            report.TargetReview?.Comment, same);
    }

    /// <summary>Checks the submitted text for obvious mismatches. Documents (IDs, licences) are never sent.</summary>
    [HttpPost("moderation/verifications/{id:guid}/check")]
    public async Task<ActionResult<AiService.VerificationCheckResult>> CheckVerification(Guid id)
    {
        var v = await db.VerificationRequests.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id)
                ?? throw new NotFoundException("আবেদনটি পাওয়া যায়নি।", "verification_not_found");
        await access.RequireOnBusinessAsync(P.VerificationReview, v.BusinessId);
        return await ai.CheckVerificationAsync(me.RequireId(), SubmittedText(v.BusinessSnapshot));
    }

    /// <summary>The verification snapshot as plain lines, without contact details or links.</summary>
    private static readonly HashSet<string> Withheld = ["phone", "email", "websiteUrl", "facebookUrl", "slug", "zonePath"];

    private static string SubmittedText(JsonDocument snapshot)
    {
        var sb = new StringBuilder();
        foreach (var p in snapshot.RootElement.EnumerateObject())
        {
            if (Withheld.Contains(p.Name) || p.Value.ValueKind == JsonValueKind.Null) continue;
            sb.Append(p.Name).Append(": ").AppendLine(p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() : p.Value.GetRawText());
        }
        return sb.ToString();
    }
}
