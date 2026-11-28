using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ServiceHub.Api.Access;
using ServiceHub.Api.Common;
using ServiceHub.Api.Data;
using ServiceHub.Api.Domain;
using ServiceHub.Api.Domain.Entities;
using ServiceHub.Api.Features.Billing;

namespace ServiceHub.Api.Features.Page;

public record NoticeDto(Guid Id, string Title, string Body, bool IsPinned, bool IsPublished, DateTime? ExpiresAt,
    DateTime CreatedAt, DateTime UpdatedAt, bool IsLive);

public record FaqDto(Guid? Id, [Required, StringLength(200, MinimumLength = 2)] string Question,
    [Required, StringLength(1000, MinimumLength = 1)] string Answer);

public record HighlightDto(Guid? Id, [Required] string IconKey, [Required, StringLength(60, MinimumLength = 2)] string Title,
    [StringLength(160)] string? Description);

public record GalleryItemDto(Guid? Id, [Required, StringLength(500)] string ImageUrl, [StringLength(150)] string? Caption);

public record TeamMemberDto(Guid MemberId, string Name, string? Title, string? AvatarUrl, string RoleName, bool ShowOnProfile);

public record PageDto(string ThemeKey, string HeaderStyle, List<PageSection> Sections, List<NoticeDto> Notices,
    List<FaqDto> Faqs, List<HighlightDto> Highlights, List<GalleryItemDto> Gallery, List<TeamMemberDto> Team,
    PageHero Hero, List<PageBlock> Blocks);

/// <summary>Everything the page designer edits, saved together: look, top section, own blocks and the section order.</summary>
public record DesignRequest([Required] string ThemeKey, [Required] string HeaderStyle, [Required] PageHero Hero,
    [Required] List<PageBlock> Blocks, [Required] List<PageSection> Sections);

public record AppearanceRequest([Required] string ThemeKey, [Required] string HeaderStyle);

public record LayoutRequest([Required] List<PageSection> Sections);

public record NoticeRequest(
    [Required, StringLength(120, MinimumLength = 2)] string Title,
    [Required, StringLength(1000, MinimumLength = 2)] string Body,
    bool IsPinned = false,
    bool IsPublished = true,
    DateTime? ExpiresAt = null);

public record TeamRequest([Required] List<Guid> MemberIds);

public record UploadResult(string Url);

/// <summary>
/// The owner's controls for the public page: look, section order and visibility, notice board, FAQs,
/// highlights, gallery, team showcase, and image uploads. Changes go live immediately; page text may not
/// carry phone numbers (bookings stay on the platform).
/// </summary>
[ApiController]
[Authorize]
[Route("api/businesses/{businessId:guid}")]
public partial class PageController(AppDbContext db, ICurrentUser me, AccessService access, AuditLogger audit,
    EntitlementService plans, IFileStorage storage, IOptions<StorageOptions> storageOptions,
    Businesses.PublicProfileBuilder profiles, UploadCleanup cleanup, Notifier notifier, PageDefaults defaults) : ControllerBase
{
    [HttpGet("page")]
    public async Task<ActionResult<PageDto>> Get(Guid businessId)
    {
        await access.RequireBusinessOrStaffAsync(businessId, P.BusinessView);
        return await LoadAsync(businessId);
    }

    /// <summary>
    /// The public page exactly as customers would see it, built by the same code as the public endpoint,
    /// for any status (drafts and pages under review included). Members only.
    /// </summary>
    [HttpGet("page/preview")]
    public async Task<ActionResult<Businesses.PublicBusinessDto>> Preview(Guid businessId)
    {
        await access.RequireBusinessOrStaffAsync(businessId, P.BusinessView);
        return (await profiles.BuildAsync(x => x.Id == businessId, preview: true))!;
    }

    [HttpPut("page/appearance")]
    public async Task<ActionResult<PageDto>> SetAppearance(Guid businessId, AppearanceRequest req)
    {
        var member = await access.RequireBusinessOrStaffAsync(businessId, P.BusinessUpdate);
        if (!PageCatalog.Themes.Contains(req.ThemeKey) || !PageCatalog.HeaderStyles.Contains(req.HeaderStyle))
            throw new BadRequestException("থিম বা হেডারের ধরনটি সঠিক নয়।", "invalid_theme");
        var b = await db.Businesses.FirstAsync(x => x.Id == businessId);
        b.ThemeKey = req.ThemeKey;
        b.HeaderStyle = req.HeaderStyle;
        Audit("appearance", businessId, member);
        await db.SaveChangesAsync();
        return await LoadAsync(businessId);
    }

    /// <summary>
    /// Shows/hides optional sections (every plan) and reorders sections (plans with page.layout).
    /// A layout saved on a bigger plan keeps working after a downgrade; only changing the order is blocked.
    /// </summary>
    [HttpPut("page/layout")]
    public async Task<ActionResult<PageDto>> SetLayout(Guid businessId, LayoutRequest req)
    {
        var member = await access.RequireBusinessOrStaffAsync(businessId, P.BusinessUpdate);
        var b = await db.Businesses.FirstAsync(x => x.Id == businessId);
        ValidateSections(req.Sections, b.PageBlocks ?? []);
        var next = PageCatalog.Normalize(req.Sections, b.PageBlocks);
        var current = (await defaults.EffectiveAsync(b)).Layout;
        if (!next.Select(s => s.Key).SequenceEqual(current.Select(s => s.Key)))
            await plans.RequireFeatureAsync(businessId, E.PageLayout);
        b.PageLayout = next;
        Audit("layout", businessId, member);
        await db.SaveChangesAsync();
        return await LoadAsync(businessId);
    }

    /// <summary>
    /// Saves the page designer in one go. Offer and map blocks, the top section, tones and theme are on every plan;
    /// adding or changing text, image, card, call-to-action or video blocks needs page.blocks, and a new order needs
    /// page.layout. New blocks land where <see cref="PageCatalog.InsertNew"/> puts them, so a Free page can still
    /// add an offer without reordering. Blocks kept unchanged after a downgrade stay; they just can't be edited.
    /// </summary>
    [HttpPut("page/design")]
    public async Task<ActionResult<PageDto>> SetDesign(Guid businessId, DesignRequest req)
    {
        var member = await access.RequireBusinessOrStaffAsync(businessId, P.BusinessUpdate);
        if (!PageCatalog.Themes.Contains(req.ThemeKey) || !PageCatalog.HeaderStyles.Contains(req.HeaderStyle))
            throw new BadRequestException("থিম বা হেডারের ধরনটি সঠিক নয়।", "invalid_theme");
        var b = await db.Businesses.FirstAsync(x => x.Id == businessId);
        var hero = CleanHero(req.Hero);
        var blocks = await CleanBlocksAsync(businessId, req.Blocks);
        var old = b.PageBlocks ?? [];

        var oldJson = old.Select(o => JsonSerializer.Serialize(o)).ToHashSet();
        if (blocks.Any(x => !PageCatalog.FreeBlockTypes.Contains(x.Type) && !oldJson.Contains(JsonSerializer.Serialize(x))))
            await plans.RequireFeatureAsync(businessId, E.PageBlocks);

        ValidateSections(req.Sections, blocks);
        var next = PageCatalog.Normalize(req.Sections, blocks);
        var expected = (await defaults.EffectiveAsync(b.ThemeKey, b.HeaderStyle, b.PageLayout, blocks)).Layout;
        if (!next.Select(s => s.Key).SequenceEqual(expected.Select(s => s.Key)))
            await plans.RequireFeatureAsync(businessId, E.PageLayout);

        var dropped = old.Select(o => o.ImageUrl).Except(blocks.Select(x => x.ImageUrl)).ToArray();
        b.ThemeKey = req.ThemeKey;
        b.HeaderStyle = req.HeaderStyle;
        b.PageHero = hero;
        b.PageBlocks = blocks.Count == 0 ? null : blocks;
        b.PageLayout = next;
        Audit("design", businessId, member);
        await db.SaveChangesAsync();
        await cleanup.DeleteIfUnusedAsync(businessId, dropped);
        return await LoadAsync(businessId);
    }

    // ---------------- notice board ----------------

    [HttpPost("page/notices")]
    public async Task<ActionResult<NoticeDto>> AddNotice(Guid businessId, NoticeRequest req)
    {
        var member = await access.RequireBusinessOrStaffAsync(businessId, P.BusinessUpdate);
        var notice = new BusinessNotice { BusinessId = businessId, CreatedBy = me.RequireId() };
        await ApplyNoticeAsync(notice, req, wasLive: false);
        db.BusinessNotices.Add(notice);
        Audit("notice.create", businessId, member, notice.Id);
        await NotifyFollowersAsync(notice);
        await db.SaveChangesAsync();
        return ToDto(notice, DateTime.UtcNow);
    }

    [HttpPut("page/notices/{noticeId:guid}")]
    public async Task<ActionResult<NoticeDto>> UpdateNotice(Guid businessId, Guid noticeId, NoticeRequest req)
    {
        var member = await access.RequireBusinessOrStaffAsync(businessId, P.BusinessUpdate);
        var notice = await FindNoticeAsync(businessId, noticeId);
        await ApplyNoticeAsync(notice, req, wasLive: IsLive(notice, DateTime.UtcNow));
        Audit("notice.update", businessId, member, notice.Id);
        await NotifyFollowersAsync(notice);
        await db.SaveChangesAsync();
        return ToDto(notice, DateTime.UtcNow);
    }

    [HttpDelete("page/notices/{noticeId:guid}")]
    public async Task<IActionResult> DeleteNotice(Guid businessId, Guid noticeId)
    {
        var member = await access.RequireBusinessOrStaffAsync(businessId, P.BusinessUpdate);
        db.BusinessNotices.Remove(await FindNoticeAsync(businessId, noticeId));
        Audit("notice.delete", businessId, member, noticeId);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------------- FAQs, highlights, gallery, team ----------------

    [HttpPut("page/faqs")]
    public async Task<ActionResult<PageDto>> SetFaqs(Guid businessId, List<FaqDto> faqs)
    {
        var member = await access.RequireBusinessOrStaffAsync(businessId, P.BusinessUpdate);
        if (faqs.Count > PageCatalog.MaxFaqs)
            throw new BadRequestException($"সর্বোচ্চ {EntitlementService.Bn(PageCatalog.MaxFaqs)}টি প্রশ্ন রাখা যায়।", "too_many_faqs");
        ContactGuard.Ensure(faqs.SelectMany(f => new[] { f.Question, f.Answer }).ToArray());
        db.BusinessFaqs.RemoveRange(await db.BusinessFaqs.Where(f => f.BusinessId == businessId).ToListAsync());
        db.BusinessFaqs.AddRange(faqs.Select((f, i) => new BusinessFaq
        {
            BusinessId = businessId, Question = f.Question.Trim(), Answer = f.Answer.Trim(), SortOrder = (short)i,
        }));
        Audit("faqs", businessId, member);
        await db.SaveChangesAsync();
        return await LoadAsync(businessId);
    }

    [HttpPut("page/highlights")]
    public async Task<ActionResult<PageDto>> SetHighlights(Guid businessId, List<HighlightDto> highlights)
    {
        var member = await access.RequireBusinessOrStaffAsync(businessId, P.BusinessUpdate);
        if (highlights.Count > PageCatalog.MaxHighlights)
            throw new BadRequestException($"সর্বোচ্চ {EntitlementService.Bn(PageCatalog.MaxHighlights)}টি বিশেষত্ব রাখা যায়।", "too_many_highlights");
        if (highlights.Any(h => !PageCatalog.HighlightIcons.Contains(h.IconKey)))
            throw new BadRequestException("আইকনটি সঠিক নয়।", "invalid_icon");
        ContactGuard.Ensure(highlights.SelectMany(h => new[] { h.Title, h.Description }).ToArray());
        db.BusinessHighlights.RemoveRange(await db.BusinessHighlights.Where(h => h.BusinessId == businessId).ToListAsync());
        db.BusinessHighlights.AddRange(highlights.Select((h, i) => new BusinessHighlight
        {
            BusinessId = businessId, IconKey = h.IconKey, Title = h.Title.Trim(), Description = h.Description?.Trim(), SortOrder = (short)i,
        }));
        Audit("highlights", businessId, member);
        await db.SaveChangesAsync();
        return await LoadAsync(businessId);
    }

    /// <summary>Replaces the gallery (order = list order). Removed uploads nothing else uses are deleted from storage.</summary>
    [HttpPut("page/gallery")]
    public async Task<ActionResult<PageDto>> SetGallery(Guid businessId, List<GalleryItemDto> items)
    {
        var member = await access.RequireBusinessOrStaffAsync(businessId, P.BusinessUpdate);
        var existing = await db.GalleryItems.Where(g => g.BusinessId == businessId).ToListAsync();
        // Over-limit galleries kept from a bigger plan stay editable; they just can't grow.
        if (items.Count > existing.Count)
            await plans.RequireCapacityAsync(businessId, E.GalleryMax, existing.Count, items.Count - existing.Count);
        foreach (var item in items) ImageUrls.Ensure(item.ImageUrl);
        ContactGuard.Ensure(items.Select(i => i.Caption).ToArray());

        db.GalleryItems.RemoveRange(existing);
        db.GalleryItems.AddRange(items.Select((g, i) => new GalleryItem
        {
            BusinessId = businessId, ImageUrl = g.ImageUrl, Caption = string.IsNullOrWhiteSpace(g.Caption) ? null : g.Caption.Trim(), SortOrder = (short)i,
        }));
        Audit("gallery", businessId, member);
        await db.SaveChangesAsync();
        await cleanup.DeleteIfUnusedAsync(businessId, existing.Select(e => e.ImageUrl).ToArray());
        return await LoadAsync(businessId);
    }

    /// <summary>Chooses which active members appear in the public "team" section.</summary>
    [HttpPut("page/team")]
    public async Task<ActionResult<PageDto>> SetTeam(Guid businessId, TeamRequest req)
    {
        var member = await access.RequireBusinessOrStaffAsync(businessId, P.BusinessUpdate);
        var members = await db.BusinessMembers.Where(m => m.BusinessId == businessId && m.Status == MemberStatus.Active).ToListAsync();
        if (req.MemberIds.Any(id => members.All(m => m.Id != id)))
            throw new BadRequestException("সদস্যটি পাওয়া যায়নি।", "member_not_found");
        foreach (var m in members) m.ShowOnProfile = req.MemberIds.Contains(m.Id);
        Audit("team", businessId, member);
        await db.SaveChangesAsync();
        return await LoadAsync(businessId);
    }

    // ---------------- uploads ----------------

    /// <summary>
    /// Uploads one image (JPG, PNG or WebP, checked by content) for this business's page: logo, cover,
    /// gallery or a service photo. Returns its URL, which the caller then saves on the right field.
    /// </summary>
    [HttpPost("uploads")]
    [EnableRateLimiting("uploads")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    public async Task<ActionResult<UploadResult>> Upload(Guid businessId, CancellationToken ct)
    {
        if (!await access.HasBusinessPermissionAsync(businessId, P.ServicesManage))
            await access.RequireBusinessOrStaffAsync(businessId, P.BusinessUpdate);
        var (url, _) = await storage.SaveAsync(Request, Folder(businessId), storageOptions.Value.MaxImageBytes, ct);
        return new UploadResult(url);
    }

    // ---------------- helpers ----------------

    private static void ValidateSections(List<PageSection> sections, List<PageBlock> blocks)
    {
        foreach (var s in sections)
        {
            var block = s.Key.StartsWith(PageCatalog.BlockPrefix, StringComparison.Ordinal)
                && blocks.Any(x => PageCatalog.BlockKey(x.Id) == s.Key);
            if (!PageCatalog.DefaultOrder.Contains(s.Key) && !block)
                throw new BadRequestException("অজানা সেকশন।", "invalid_section");
            if (!s.Visible && !block && !PageCatalog.Hideable.Contains(s.Key))
                throw new BadRequestException("সেবা, রিভিউ ও পরিচিতি সেকশন লুকানো যায় না।", "section_required");
            if (s.Tone is not null && !PageCatalog.Tones.Contains(s.Tone))
                throw new BadRequestException("সেকশনের রংটি সঠিক নয়।", "invalid_tone");
        }
    }

    /// <summary>Trimmed text; blank becomes null; too long is an error naming the field.</summary>
    private static string? Text(string? value, int max, string field)
    {
        var v = value?.Trim();
        if (string.IsNullOrEmpty(v)) return null;
        if (v.Length > max)
            throw new BadRequestException($"{field} সর্বোচ্চ {EntitlementService.Bn(max)} অক্ষরের হতে পারে।", "text_too_long");
        return v;
    }

    private static PageHero CleanHero(PageHero h)
    {
        if (!PageCatalog.HeroLayouts.Contains(h.Layout))
            throw new BadRequestException("উপরের অংশের ধরনটি সঠিক নয়।", "invalid_hero");
        var hero = new PageHero(h.Layout, Text(h.Headline, 90, "শিরোনাম"), Text(h.Subheadline, 240, "ছোট বিবরণ"),
            Text(h.CtaLabel, 30, "বাটনের লেখা"), h.ShowServicesLink);
        ContactGuard.Ensure(hero.Headline, hero.Subheadline, hero.CtaLabel);
        return hero;
    }

    [GeneratedRegex(@"^[a-z0-9]{4,24}$")]
    private static partial Regex BlockId();

    [GeneratedRegex(@"(?:youtube\.com/(?:watch\?(?:[^#]*&)?v=|embed/|shorts/|live/)|youtu\.be/)([A-Za-z0-9_-]{11})")]
    private static partial Regex YouTubeId();

    private async Task<List<PageBlock>> CleanBlocksAsync(Guid businessId, List<PageBlock> blocks)
    {
        if (blocks.Count > PageCatalog.MaxBlocks)
            throw new BadRequestException($"সর্বোচ্চ {EntitlementService.Bn(PageCatalog.MaxBlocks)}টি নিজস্ব সেকশন রাখা যায়।", "too_many_blocks");
        if (blocks.Count(x => x.Type == PageCatalog.BlockOffer) > PageCatalog.MaxOffers)
            throw new BadRequestException($"সর্বোচ্চ {EntitlementService.Bn(PageCatalog.MaxOffers)}টি অফার রাখা যায়।", "too_many_blocks");
        if (blocks.Count(x => x.Type == PageCatalog.BlockMap) > 1)
            throw new BadRequestException("ম্যাপ সেকশন একটিই রাখা যায়।", "too_many_blocks");
        if (blocks.Any(x => x.Id is null || !BlockId().IsMatch(x.Id)) || blocks.Select(x => x.Id).Distinct().Count() != blocks.Count)
            throw new BadRequestException("সেকশনের আইডি সঠিক নয়।", "invalid_block");
        var serviceIds = await db.Services.Where(x => x.BusinessId == businessId && x.Status == RecordStatus.Active).Select(x => x.Id).ToListAsync();

        var result = new List<PageBlock>();
        foreach (var x in blocks)
        {
            if (!PageCatalog.BlockTypes.Contains(x.Type)) throw new BadRequestException("অজানা সেকশনের ধরন।", "invalid_block");
            var t = x.Type;
            List<PageCard>? cards = null;
            if (t == PageCatalog.BlockCards)
            {
                var given = x.Cards ?? [];
                if (given.Count is 0 or > PageCatalog.MaxCards)
                    throw new BadRequestException($"কার্ড সেকশনে ১ থেকে {EntitlementService.Bn(PageCatalog.MaxCards)}টি কার্ড রাখুন।", "invalid_block");
                cards = given.Select(c => PageCatalog.HighlightIcons.Contains(c.IconKey)
                    ? new PageCard(c.IconKey, Text(c.Title, 60, "কার্ডের শিরোনাম") ?? throw new BadRequestException("প্রতিটি কার্ডের শিরোনাম দিন।", "invalid_block"), Text(c.Body, 200, "কার্ডের লেখা"))
                    : throw new BadRequestException("আইকনটি সঠিক নয়।", "invalid_icon")).ToList();
            }
            string? video = null;
            if (t == PageCatalog.BlockVideo)
            {
                var m = YouTubeId().Match(x.VideoUrl ?? "");
                if (!m.Success) throw new BadRequestException("YouTube ভিডিওর লিংক দিন।", "invalid_video");
                video = $"https://www.youtube.com/watch?v={m.Groups[1].Value}";
            }
            var image = t is PageCatalog.BlockImageText or PageCatalog.BlockOffer ? Text(x.ImageUrl, 500, "ছবির লিংক") : null;
            ImageUrls.Ensure(image);
            if (t == PageCatalog.BlockImageText && image is null) throw new BadRequestException("ছবি যোগ করুন।", "invalid_block");
            Guid? service = x.ServiceId is { } sid && t is PageCatalog.BlockOffer or PageCatalog.BlockCta or PageCatalog.BlockImageText
                ? serviceIds.Contains(sid) ? sid : throw new BadRequestException("সেবাটি পাওয়া যায়নি।", "service_not_found")
                : null;

            var block = new PageBlock(x.Id, t,
                Eyebrow: Text(x.Eyebrow, 40, "ছোট শিরোনাম"),
                Title: Text(x.Title, 100, "শিরোনাম"),
                Body: Text(x.Body, 1200, "লেখা"),
                ImageUrl: image,
                ImageSide: t == PageCatalog.BlockImageText ? (x.ImageSide == "right" ? "right" : "left") : null,
                Badge: t == PageCatalog.BlockOffer ? Text(x.Badge, 20, "অফারের ব্যাজ") : null,
                EndsOn: t == PageCatalog.BlockOffer ? x.EndsOn : null,
                ButtonLabel: t is PageCatalog.BlockOffer or PageCatalog.BlockCta or PageCatalog.BlockImageText or PageCatalog.BlockMap ? Text(x.ButtonLabel, 30, "বাটনের লেখা") : null,
                ServiceId: service, VideoUrl: video, Cards: cards);
            if (block.Title is null && t is not (PageCatalog.BlockVideo or PageCatalog.BlockMap))
                throw new BadRequestException("প্রতিটি সেকশনের শিরোনাম দিন।", "invalid_block");
            ContactGuard.Ensure(new[] { block.Eyebrow, block.Title, block.Body, block.Badge, block.ButtonLabel }
                .Concat((cards ?? []).SelectMany(c => new[] { c.Title, c.Body })).ToArray());
            result.Add(block);
        }
        return result;
    }

    public static string Folder(Guid businessId) => businessId.ToString();

    public static bool IsLive(BusinessNotice n, DateTime now) => n.IsPublished && (n.ExpiresAt == null || n.ExpiresAt > now);

    public static NoticeDto ToDto(BusinessNotice n, DateTime now) =>
        new(n.Id, n.Title, n.Body, n.IsPinned, n.IsPublished, n.ExpiresAt, n.CreatedAt, n.UpdatedAt, IsLive(n, now));

    private async Task ApplyNoticeAsync(BusinessNotice notice, NoticeRequest req, bool wasLive)
    {
        var now = DateTime.UtcNow;
        ContactGuard.Ensure(req.Title, req.Body);
        if (req.ExpiresAt is { } exp && exp <= now && req.IsPublished)
            throw new BadRequestException("মেয়াদ শেষের সময় ভবিষ্যতে হতে হবে।", "invalid_expiry");

        notice.Title = req.Title.Trim();
        notice.Body = req.Body.Trim();
        notice.IsPublished = req.IsPublished;
        notice.ExpiresAt = req.ExpiresAt?.ToUniversalTime();
        notice.IsPinned = req.IsPinned;

        // Only notices that become live count against the plan; already-live ones stay editable after a downgrade.
        if (IsLive(notice, now) && !wasLive)
        {
            var live = await db.BusinessNotices.CountAsync(n => n.BusinessId == notice.BusinessId && n.Id != notice.Id &&
                n.IsPublished && (n.ExpiresAt == null || n.ExpiresAt > now));
            await plans.RequireCapacityAsync(notice.BusinessId, E.NoticesMax, live);
        }
        if (notice.IsPinned)
        {
            var pinned = await db.BusinessNotices.Where(n => n.BusinessId == notice.BusinessId && n.IsPinned && n.Id != notice.Id).ToListAsync();
            foreach (var n in pinned) n.IsPinned = false;
        }
    }

    /// <summary>
    /// Tells customers who saved this business about a notice the first time it is live on a published page with a
    /// visible notice board. Each notice notifies once, so edits don't spam followers.
    /// </summary>
    private async Task NotifyFollowersAsync(BusinessNotice notice)
    {
        if (notice.NotifiedAt is not null || !IsLive(notice, DateTime.UtcNow)) return;
        var b = await db.Businesses.AsNoTracking().Where(x => x.Id == notice.BusinessId)
            .Select(x => new { x.Name, x.Slug, x.Status, x.PageLayout }).FirstAsync();
        var layout = (await defaults.EffectiveAsync(null, null, b.PageLayout)).Layout;
        if (b.Status != BusinessStatus.Published || !PageCatalog.IsVisible(layout, PageCatalog.Notices)) return;

        var members = db.BusinessMembers.Where(m => m.BusinessId == notice.BusinessId).Select(m => m.UserId);
        var followers = await db.Favourites.Where(f => f.BusinessId == notice.BusinessId && !members.Contains(f.UserId))
            .Select(f => f.UserId).ToListAsync();
        foreach (var userId in followers)
            notifier.Notify(userId, WorkspaceType.Customer, null, "business.notice", $"{b.Name}: {notice.Title}",
                notice.Body.Length > 140 ? notice.Body[..140] + "…" : notice.Body, $"/b/{b.Slug}");
        notice.NotifiedAt = DateTime.UtcNow;
    }

    private async Task<BusinessNotice> FindNoticeAsync(Guid businessId, Guid noticeId) =>
        await db.BusinessNotices.FirstOrDefaultAsync(n => n.Id == noticeId && n.BusinessId == businessId)
        ?? throw new NotFoundException("নোটিশটি পাওয়া যায়নি।", "notice_not_found");

    private void Audit(string what, Guid businessId, BusinessActor member, Guid? entityId = null) =>
        audit.Log($"business.page.{what}", entityId is null ? "business" : "business_notice", entityId ?? businessId,
            businessId: businessId, scope: member.Scope, roleId: member.RoleId);

    private async Task<PageDto> LoadAsync(Guid businessId)
    {
        var now = DateTime.UtcNow;
        var b = await db.Businesses.AsNoTracking().FirstAsync(x => x.Id == businessId);
        var notices = await db.BusinessNotices.AsNoTracking().Where(n => n.BusinessId == businessId)
            .OrderByDescending(n => n.IsPinned).ThenByDescending(n => n.CreatedAt).ToListAsync();
        var faqs = await db.BusinessFaqs.AsNoTracking().Where(f => f.BusinessId == businessId).OrderBy(f => f.SortOrder)
            .Select(f => new FaqDto(f.Id, f.Question, f.Answer)).ToListAsync();
        var highlights = await db.BusinessHighlights.AsNoTracking().Where(h => h.BusinessId == businessId).OrderBy(h => h.SortOrder)
            .Select(h => new HighlightDto(h.Id, h.IconKey, h.Title, h.Description)).ToListAsync();
        var gallery = await db.GalleryItems.AsNoTracking().Where(g => g.BusinessId == businessId).OrderBy(g => g.SortOrder)
            .Select(g => new GalleryItemDto(g.Id, g.ImageUrl, g.Caption)).ToListAsync();
        var team = await db.BusinessMembers.AsNoTracking().Where(m => m.BusinessId == businessId && m.Status == MemberStatus.Active)
            .OrderByDescending(m => m.Role.Rank).ThenBy(m => m.JoinedAt)
            .Select(m => new TeamMemberDto(m.Id, m.User.FullName, m.Title, m.User.AvatarUrl, m.Role.NameBn, m.ShowOnProfile)).ToListAsync();
        var (theme, header, sections) = await defaults.EffectiveAsync(b);
        return new PageDto(theme, header, sections,
            notices.Select(n => ToDto(n, now)).ToList(), faqs, highlights, gallery, team, b.PageHero ?? new PageHero(), b.PageBlocks ?? []);
    }
}
