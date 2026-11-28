using ServiceHub.Api.Domain.Entities;

namespace ServiceHub.Api.Features.Page;

/// <summary>
/// What a business may customise on its public page. Trust signals (verified badge, rating, reviews,
/// the booking button and "report") are not in here: they always render the same way on every page.
/// </summary>
public static class PageCatalog
{
    public const string Notices = "notices";
    public const string Highlights = "highlights";
    public const string Services = "services";
    public const string Gallery = "gallery";
    public const string Reviews = "reviews";
    public const string Faqs = "faqs";
    public const string Team = "team";
    public const string About = "about";

    /// <summary>Default order of the movable sections.</summary>
    public static readonly string[] DefaultOrder = [Notices, Highlights, Services, Gallery, Reviews, Faqs, Team, About];

    /// <summary>Sections an owner may hide. Services, reviews and about (hours, address, report) always show.</summary>
    public static readonly HashSet<string> Hideable = [Notices, Highlights, Gallery, Faqs, Team];

    /// <summary>Accent colours, each checked for AA contrast against white text and on a white page.</summary>
    public static readonly HashSet<string> Themes = ["blue", "navy", "teal", "green", "violet", "rose", "orange", "slate"];

    /// <summary>"cover": cover photo header. "color": a gradient band in the accent colour (for pages without a good photo).</summary>
    public static readonly HashSet<string> HeaderStyles = ["cover", "color"];

    public static readonly HashSet<string> HighlightIcons =
        ["shield", "clock", "award", "wallet", "users", "wrench", "sparkles", "heart", "truck", "thumbs-up", "badge-percent", "leaf"];

    /// <summary>Page items a customer can report on their own (<c>reports.target_content_type</c>).</summary>
    public const string ContentNotice = "notice";
    public const string ContentGalleryItem = "gallery_item";

    public const int MaxFaqs = 20;
    public const int MaxHighlights = 6;

    /// <summary>Band colours a section may use. Null = automatic (cream and paper alternate).</summary>
    public static readonly HashSet<string> Tones = ["cream", "paper", "sand", "accent", "dark"];

    /// <summary>Top of the page: the signboard nameplate, a full-width cover photo, or text beside the photo.</summary>
    public static readonly HashSet<string> HeroLayouts = ["signboard", "photo", "split"];

    public const string BlockPrefix = "block:";
    public const string BlockOffer = "offer";
    public const string BlockMap = "map";
    public const string BlockText = "text";
    public const string BlockImageText = "image_text";
    public const string BlockCards = "cards";
    public const string BlockCta = "cta";
    public const string BlockVideo = "video";

    public static readonly HashSet<string> BlockTypes = [BlockOffer, BlockMap, BlockText, BlockImageText, BlockCards, BlockCta, BlockVideo];

    /// <summary>Blocks on every plan. The rest need <c>page.blocks</c> (Pro and up).</summary>
    public static readonly HashSet<string> FreeBlockTypes = [BlockOffer, BlockMap];

    public const int MaxBlocks = 15;
    public const int MaxOffers = 3;
    public const int MaxCards = 6;

    public static string BlockKey(string id) => BlockPrefix + id;

    /// <summary>
    /// Saved layout cleaned up: unknown or duplicate keys dropped (including blocks that no longer exist), missing
    /// sections appended, required ones forced visible, unknown tones reset, and blocks missing from the order placed
    /// where new blocks go (<see cref="InsertNew"/>).
    /// </summary>
    public static List<PageSection> Normalize(IEnumerable<PageSection>? saved, IReadOnlyList<PageBlock>? blocks = null)
    {
        var ids = (blocks ?? []).Select(b => b.Id).ToHashSet();
        var result = new List<PageSection>();
        foreach (var s in saved ?? [])
        {
            var builtIn = DefaultOrder.Contains(s.Key);
            var block = s.Key.StartsWith(BlockPrefix, StringComparison.Ordinal) && ids.Contains(s.Key[BlockPrefix.Length..]);
            if ((builtIn || block) && result.All(r => r.Key != s.Key))
                result.Add(new PageSection(s.Key, s.Visible || (builtIn && !Hideable.Contains(s.Key)), s.Tone is not null && Tones.Contains(s.Tone) ? s.Tone : null));
        }
        foreach (var key in DefaultOrder)
            if (result.All(r => r.Key != key)) result.Add(new PageSection(key, true));
        foreach (var b in blocks ?? [])
            if (result.All(r => r.Key != BlockKey(b.Id))) InsertNew(result, b, blocks!);
        return result;
    }

    /// <summary>Where a new block goes: offers at the top (after earlier offers), everything else just before "about".</summary>
    public static void InsertNew(List<PageSection> layout, PageBlock block, IReadOnlyList<PageBlock> all)
    {
        var entry = new PageSection(BlockKey(block.Id), true);
        if (block.Type == BlockOffer)
        {
            var offers = all.Where(b => b.Type == BlockOffer).Select(b => BlockKey(b.Id)).ToHashSet();
            var at = 0;
            while (at < layout.Count && offers.Contains(layout[at].Key)) at++;
            layout.Insert(at, entry);
            return;
        }
        var about = layout.FindIndex(s => s.Key == About);
        layout.Insert(about < 0 ? layout.Count : about, entry);
    }

    public static bool IsVisible(List<PageSection> layout, string key) => layout.FirstOrDefault(s => s.Key == key)?.Visible ?? false;
}
