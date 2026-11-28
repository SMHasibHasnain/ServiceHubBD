import { useEffect, useRef, useState, type ReactNode } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { BadgeCheck, CheckCircle2, ChevronLeft, ChevronRight, Clock, Flag, Home, Languages, Pin, Siren, X } from "lucide-react";
import { api } from "../../api/client";
import type { GalleryItem, Paged, PublicBusiness, PublicReview, Tone } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { Button, ErrorBox, Modal, Pagination, Skeleton, Stars, usePage, useToast } from "../../components/ui";
import { Rosette, initialFont, initialOf, paintFor } from "../../components/brand";
import { ReviewPhotos } from "../../components/shared";
import { DAY_NAMES, REPORT_REASONS, bdDayOfWeek, bn, dateShort, duration, priceLabel, taka, todayBd } from "../../lib/format";
import {
  DRAFT_MESSAGE, HIGHLIGHT_ICONS, LANGUAGES, PREVIEW_READY, blockIdOf, offerEnded, themeStyle, youtubeId, type PageDraft,
} from "../../lib/page";
import { Hero } from "./business/Hero";
import { BLOCK_DEFAULT_TONE, BlockView, hoursLabel } from "./business/Blocks";
import { Band, CARD, CtaLink, SectionHead, ToneProvider, useTone } from "./business/tone";

/**
 * The public business page: the business's own landing page. Top section, trust strip, then full-width bands in
 * the owner's order (built-in sections and their own blocks), and a booking bar once the top scrolls away.
 *
 * With `preview`, it shows the owner's page (any status) from the members-only preview endpoint, looking exactly
 * the same, but booking, saving, sharing, reporting and links do nothing. Inside the page designer's frame it also
 * takes the unsaved draft over postMessage, so every edit shows at once.
 */
export default function BusinessProfile({ preview = false }: { preview?: boolean }) {
  const { slug, businessId } = useParams();
  const { status } = useAuth();
  const navigate = useNavigate();
  const toast = useToast();
  const qc = useQueryClient();
  const live = useLiveDraft(preview);

  const { data, isLoading, error } = useQuery({
    queryKey: preview ? ["business", businessId, "page", "preview"] : ["public", "business", slug],
    queryFn: () => api.get<PublicBusiness>(preview ? `/api/businesses/${businessId}/page/preview` : `/api/public/businesses/${slug}`).then(withDefaults),
  });
  const favourites = useQuery({
    queryKey: ["favourites"],
    queryFn: () => api.get<string[]>("/api/me/favourites"),
    enabled: status === "authenticated" && !preview,
  });
  const isFav = !!data && !!favourites.data?.includes(data.id);
  const fav = useMutation({
    mutationFn: () => (isFav ? api.del(`/api/me/favourites/${data!.id}`) : api.put(`/api/me/favourites/${data!.id}`, {})),
    onSuccess: () => { qc.invalidateQueries({ queryKey: ["favourites"] }); toast(isFav ? "সংরক্ষিত তালিকা থেকে সরানো হয়েছে।" : "সংরক্ষণ করা হয়েছে।"); },
    onError: (e) => toast((e as Error).message, "error"),
  });

  if (isLoading) return <div className="mx-auto max-w-6xl px-4 py-6 sm:px-6"><Skeleton className="h-72 w-full" /><Skeleton className="mt-6 h-96 w-full" /></div>;
  if (error || !data) return <div className="mx-auto max-w-3xl px-4 py-16"><ErrorBox error={error ?? new Error("ব্যবসাটি পাওয়া যায়নি।")} /></div>;

  const b = live.draft ? withDraft(data, live.draft) : data;
  const previewOnly = () => toast("এটি প্রিভিউ। এখানে বুকিং, সংরক্ষণ বা রিপোর্ট করা যায় না।");
  const requireLogin = (fn: () => void) =>
    preview ? previewOnly() : status === "authenticated" ? fn() : navigate(`/login?next=${encodeURIComponent(`/b/${b.slug}`)}`);
  const share = async () => {
    if (preview) return previewOnly();
    const url = window.location.href;
    try {
      if (navigator.share) await navigator.share({ title: b.name, url });
      else { await navigator.clipboard.writeText(url); toast("লিংক কপি করা হয়েছে।"); }
    } catch { /* cancelled */ }
  };

  return (
    <div className="bg-cream" style={themeStyle(b.themeKey)}
      // In preview every link (book, search) is inert; in-page anchors and controls like the gallery still work.
      onClickCapture={preview ? (e) => {
        const a = (e.target as HTMLElement).closest("a");
        if (a && !a.getAttribute("href")?.startsWith("#")) { e.preventDefault(); e.stopPropagation(); previewOnly(); }
      } : undefined}>
      <BusinessPage b={b} isFav={isFav} favBusy={fav.isPending} onFav={() => requireLogin(() => fav.mutate())} onShare={share}
        requireLogin={requireLogin} focus={live.focus} />
    </div>
  );
}

/**
 * Fills the page-builder fields when an older API (deployed a few minutes after the client) leaves them out,
 * so the page shows the plain signboard layout instead of crashing.
 */
function withDefaults(b: PublicBusiness): PublicBusiness {
  return {
    ...b,
    hero: b.hero ?? { layout: "signboard", headline: null, subheadline: null, ctaLabel: null, showServicesLink: true },
    blocks: b.blocks ?? [], sectionTones: b.sectionTones ?? {}, latitude: b.latitude ?? null, longitude: b.longitude ?? null,
  };
}

/** The designer's unsaved draft, laid over the saved page. */
function withDraft(b: PublicBusiness, d: PageDraft): PublicBusiness {
  return {
    ...b, themeKey: d.themeKey, headerStyle: d.headerStyle, hero: d.hero, blocks: d.blocks,
    sections: d.sections.filter((s) => s.visible).map((s) => s.key),
    sectionTones: Object.fromEntries(d.sections.filter((s) => s.tone).map((s) => [s.key, s.tone!])),
  };
}

/** In the designer's frame: tells the parent it is ready, then follows the draft (and the section being edited). */
function useLiveDraft(enabled: boolean) {
  const [state, setState] = useState<{ draft: PageDraft | null; focus: string | null }>({ draft: null, focus: null });
  useEffect(() => {
    if (!enabled || window.parent === window) return;
    const onMessage = (e: MessageEvent) => {
      if (e.origin !== window.location.origin || e.data?.type !== DRAFT_MESSAGE) return;
      setState({ draft: e.data.draft, focus: e.data.focus ?? null });
    };
    window.addEventListener("message", onMessage);
    window.parent.postMessage({ type: PREVIEW_READY }, window.location.origin);
    return () => window.removeEventListener("message", onMessage);
  }, [enabled]);
  return state;
}

type ReportTarget = { contentType?: "notice" | "gallery_item"; contentId?: string; label?: string };

function BusinessPage({ b, isFav, favBusy, onFav, onShare, requireLogin, focus }: {
  b: PublicBusiness; isFav: boolean; favBusy: boolean; onFav: () => void; onShare: () => void;
  requireLogin: (fn: () => void) => void; focus: string | null;
}) {
  const [report, setReport] = useState<ReportTarget | null>(null);
  const heroRef = useRef<HTMLDivElement>(null);
  const [pastHero, setPastHero] = useState(false);
  useEffect(() => {
    const el = heroRef.current;
    if (!el) return;
    const io = new IntersectionObserver(([entry]) => setPastHero(!entry.isIntersecting), { rootMargin: "-80px 0px 0px 0px" });
    io.observe(el);
    return () => io.disconnect();
  }, []);
  // The designer scrolls the preview to the section being edited.
  useEffect(() => {
    if (!focus) return;
    const blockId = blockIdOf(focus);
    const id = blockId ? `block-${blockId}` : focus === "hero" ? null : focus;
    if (id) document.getElementById(id)?.scrollIntoView({ behavior: "smooth", block: "start" });
    else window.scrollTo({ top: 0, behavior: "smooth" });
  }, [focus]);

  const today = bdDayOfWeek(todayBd());
  const todayHours = b.hours.filter((h) => h.dayOfWeek === today);
  const todayLabel = b.hours.length ? (todayHours.length ? hoursLabel(todayHours) : "বন্ধ") : null;
  const totalReviews = Object.values(b.ratingDistribution).reduce((s, n) => s + n, 0);
  const firstService = b.services.find((s) => s.availability === "available");
  const bookUrl = (serviceId?: string | null) => {
    const id = serviceId ?? firstService?.id;
    return `/b/${b.slug}/book${id ? `?serviceId=${id}` : ""}`;
  };
  const prices = b.services.map((s) => s.price).filter((p): p is number => p != null);
  const fromPrice = prices.length ? Math.min(...prices) : null;
  const reportItem = (t: ReportTarget) => requireLogin(() => setReport(t));

  // Only sections with something to show get a band; automatic bands alternate so neighbours never blend.
  const blocks = new Map(b.blocks.map((x) => [x.id, x]));
  const shown = b.sections.filter((key) => {
    const id = blockIdOf(key);
    if (id) {
      const x = blocks.get(id);
      return !!x && !(x.type === "offer" && offerEnded(x.endsOn)) && !(x.type === "video" && !youtubeId(x.videoUrl));
    }
    switch (key) {
      case "notices": return b.notices.length > 0;
      case "highlights": return b.highlights.length > 0;
      case "services": return b.services.length > 0;
      case "gallery": return b.gallery.length > 0;
      case "reviews": return totalReviews > 0;
      case "faqs": return b.faqs.length > 0;
      case "team": return b.team.length > 0;
      case "about": return !!(b.description || b.shortDescription || b.addressLine || b.coverageNote || b.cancellationPolicy || b.hours.length);
      default: return false;
    }
  });
  let auto = 0;
  const tones = shown.map((key): Tone => {
    const block = blocks.get(blockIdOf(key) ?? "");
    return b.sectionTones[key] ?? (block && BLOCK_DEFAULT_TONE[block.type]) ?? (auto++ % 2 === 0 ? "paper" : "cream");
  });

  const render = (key: string, tone: Tone): ReactNode => {
    const id = blockIdOf(key);
    if (id) return <BlockView block={blocks.get(id)!} b={b} tone={tone} bookUrl={bookUrl} todayHours={todayLabel} />;
    switch (key) {
      case "notices": return <NoticeBoard tone={tone} notices={b.notices} onReport={(n) => reportItem({ contentType: "notice", contentId: n.id, label: `নোটিশ: “${n.title}”` })} />;
      case "highlights": return <HighlightsSection tone={tone} items={b.highlights} />;
      case "services": return <ServicesSection tone={tone} b={b} bookUrl={bookUrl} />;
      case "gallery": return <GallerySection tone={tone} items={b.gallery} name={b.name} onReport={(g) => reportItem({ contentType: "gallery_item", contentId: g.id!, label: g.caption ? `ছবি: “${g.caption}”` : "গ্যালারির ছবি" })} />;
      case "reviews": return <ReviewsSection tone={tone} b={b} totalReviews={totalReviews} />;
      case "faqs": return <FaqSection tone={tone} items={b.faqs} />;
      case "team": return <TeamSection tone={tone} members={b.team} />;
      case "about": return <AboutSection tone={tone} b={b} today={today} />;
    }
  };

  return (
    <div className="pb-24 sm:pb-12">
      <Hero b={b} bookUrl={bookUrl()} isFav={isFav} favBusy={favBusy} onFav={onFav} onShare={onShare} heroRef={heroRef} />
      <TrustStrip b={b} todayLabel={todayLabel} open={todayHours.length > 0} />
      {shown.map((key, i) => <div key={key} className="contents">{render(key, tones[i])}</div>)}

      <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-4 px-4 pt-10 sm:px-6">
        <Link to="/search" className="font-semibold text-primary underline decoration-paint-red decoration-2 underline-offset-4 hover:text-paint-red">← আরও সেবাদাতা খুঁজুন</Link>
        <button onClick={() => reportItem({})} className="inline-flex min-h-11 items-center gap-2 text-sm font-medium text-muted hover:text-red-700 hover:underline">
          <Flag className="size-4" aria-hidden />ব্যবসাটি রিপোর্ট করুন
        </button>
      </div>

      <BookingBar b={b} visible={pastHero} bookUrl={bookUrl()} fromPrice={fromPrice} />
      <ReportModal key={report?.contentId ?? "business"} target={report} onClose={() => setReport(null)} businessId={b.id} />
    </div>
  );
}

/** Figures the business has filled in (tiles when there are two or more) and its service pills. Nothing empty shows. */
function TrustStrip({ b, todayLabel, open }: { b: PublicBusiness; todayLabel: string | null; open: boolean }) {
  const stats = ([
    b.completedBookingCount > 0 && ["সম্পন্ন বুকিং", `${bn(b.completedBookingCount)}+`],
    !!b.avgResponseMinutes && ["সাড়া দেওয়ার সময়", `~${bn(b.avgResponseMinutes)} মিনিট`],
    !!b.establishedYear && ["প্রতিষ্ঠা", bn(b.establishedYear)],
    b.reviewCount > 0 && ["গড় রেটিং", `${bn(b.avgRating)} / ৫`],
  ] as (false | [string, string])[]).filter((x): x is [string, string] => !!x);
  const tiles = stats.length >= 2 ? stats : [];
  const pills = !!todayLabel || stats.length === 1 || b.offersHomeService || b.offersEmergencyService || b.languages.length > 0;
  if (!tiles.length && !pills) return null;
  return (
    <div className="mx-auto flex max-w-6xl flex-col gap-4 px-4 pb-10 sm:px-6 sm:pb-12">
      {tiles.length > 0 && (
        <div className="grid grid-cols-2 gap-3 sm:grid-cols-[repeat(auto-fit,minmax(170px,1fr))] [&>*:last-child:nth-child(odd)]:col-span-2 sm:[&>*:last-child:nth-child(odd)]:col-span-1">
          {tiles.map(([k, v]) => (
            <div key={k} className="min-w-0 rounded-[14px] border-[1.5px] border-sand bg-paper px-4 py-3.5">
              <div className="font-display text-2xl leading-tight font-semibold text-primary sm:text-[28px]">{v}</div>
              <div className="truncate text-sm text-muted">{k}</div>
            </div>
          ))}
        </div>
      )}
      {pills && (
        <div className="flex flex-wrap gap-2">
          {todayLabel && <Pill><span aria-hidden className={`size-2 rounded-full ${open ? "bg-leaf" : "bg-zinc-400"}`} />{open ? `আজ খোলা · ${todayLabel}` : "আজ বন্ধ"}</Pill>}
          {stats.length === 1 && <Pill>{stats[0][0]}: {stats[0][1]}</Pill>}
          {b.offersHomeService && <Pill><Home className="size-4" aria-hidden />হোম সার্ভিস</Pill>}
          {b.offersEmergencyService && <Pill><Siren className="size-4 text-paint-red" aria-hidden />জরুরি সেবা</Pill>}
          {b.languages.length > 0 && <Pill><Languages className="size-4" aria-hidden />{b.languages.map((l) => LANGUAGES[l] ?? l).join(", ")}</Pill>}
        </div>
      )}
    </div>
  );
}

function Pill({ children }: { children: ReactNode }) {
  return <span className="inline-flex items-center gap-1.5 rounded-full border-[1.5px] border-sand bg-paper px-3 py-1 text-sm font-semibold text-ink">{children}</span>;
}

/** Once the top section scrolls away: full-width bar on phones, a floating pill on larger screens. */
function BookingBar({ b, visible, bookUrl, fromPrice }: { b: PublicBusiness; visible: boolean; bookUrl: string; fromPrice: number | null }) {
  return (
    <div inert={!visible}
      className={`fixed inset-x-0 bottom-0 z-30 transition-[transform,opacity] duration-200 sm:inset-x-auto sm:bottom-5 sm:left-1/2 sm:w-[min(36rem,calc(100%-2rem))] sm:-translate-x-1/2 ${visible ? "translate-y-0 opacity-100" : "pointer-events-none translate-y-full opacity-0 sm:translate-y-[calc(100%+1.25rem)]"}`}>
      <div className="flex items-center gap-3 border-t-[1.5px] border-sand bg-cream/95 p-3 pb-[max(0.75rem,env(safe-area-inset-bottom))] backdrop-blur sm:rounded-full sm:border-[2.5px] sm:border-ink sm:bg-paper sm:py-2 sm:pr-2 sm:pl-5 sm:shadow-[4px_4px_0_var(--color-night)]">
        <div className="min-w-0 flex-1">
          <div className="truncate font-display font-semibold text-ink">{b.name}</div>
          {fromPrice != null && <div className="text-sm text-muted"><span className="font-semibold text-paint-red">{taka(fromPrice)}</span> থেকে</div>}
        </div>
        <ToneProvider tone="cream"><CtaLink to={bookUrl} size="md" className="shrink-0">{b.hero.ctaLabel || "বুক করুন"}</CtaLink></ToneProvider>
      </div>
    </div>
  );
}

// ---------- built-in sections, each a band ----------

function NoticeBoard({ tone, notices, onReport }: { tone: Tone; notices: PublicBusiness["notices"]; onReport: (n: PublicBusiness["notices"][number]) => void }) {
  const [all, setAll] = useState(false);
  const shown = all ? notices : notices.slice(0, 4);
  return (
    <Band id="notices" tone={tone}>
      <SectionHead eyebrow="সর্বশেষ খবর" title="নোটিশ বোর্ড" />
      <ul className="grid gap-4 md:grid-cols-2">
        {shown.map((n) => (
          <li key={n.id} className={`flex flex-col gap-2 rounded-[16px] border-[1.5px] p-5 text-ink ${n.isPinned ? "border-marigold bg-marigold-soft" : "border-sand bg-paper"}`}>
            <div className="flex items-start gap-2">
              {n.isPinned && <Pin className="mt-1 size-4 shrink-0 text-paint-red" aria-label="পিন করা নোটিশ" />}
              <h3 className="font-display text-lg leading-snug font-semibold">{n.title}</h3>
            </div>
            <p className="whitespace-pre-line text-[15px] text-ink/85">{n.body}</p>
            <div className="mt-auto flex items-center gap-3 pt-1 text-sm text-subtle">
              <span>{dateShort(n.createdAt)}</span>
              {n.expiresAt && <span>· {dateShort(n.expiresAt)} পর্যন্ত</span>}
              <button onClick={() => onReport(n)} className="ml-auto inline-flex min-h-9 items-center gap-1 hover:text-red-700 hover:underline">
                <Flag className="size-3.5" aria-hidden />রিপোর্ট
              </button>
            </div>
          </li>
        ))}
      </ul>
      {notices.length > 4 && <MoreButton onClick={() => setAll(!all)}>{all ? "কম দেখুন" : `সব নোটিশ দেখুন (${bn(notices.length)})`}</MoreButton>}
    </Band>
  );
}

function MoreButton({ onClick, children }: { onClick: () => void; children: ReactNode }) {
  const t = useTone();
  return (
    <div className="mt-6 text-center">
      <button onClick={onClick} className={`min-h-11 rounded-full border-2 px-6 font-semibold transition-colors ${t.dark ? "border-cream/60 text-cream hover:border-marigold" : "border-ink text-ink hover:bg-ink hover:text-cream"}`}>{children}</button>
    </div>
  );
}

function HighlightsSection({ tone, items }: { tone: Tone; items: PublicBusiness["highlights"] }) {
  return (
    <Band id="highlights" tone={tone}>
      <SectionHead eyebrow="আমাদের বিশেষত্ব" title="কেন আমাদের বেছে নেবেন" center />
      <ul className={`grid gap-4 sm:grid-cols-2 sm:gap-5 ${items.length >= 3 ? "lg:grid-cols-3" : ""}`}>
        {items.map((h, i) => {
          const Icon = HIGHLIGHT_ICONS[h.iconKey]?.icon ?? BadgeCheck;
          const p = paintFor(i);
          return (
            <li key={h.id ?? i} className={`flex flex-col gap-3 p-6 ${CARD}`}>
              <span className="flex size-12 items-center justify-center rounded-full" style={{ background: p.bg, color: p.fg, boxShadow: `inset 0 0 0 3px var(--color-paper), 0 0 0 2px ${p.bg}` }}><Icon className="size-5" aria-hidden /></span>
              <span className="font-display text-xl font-semibold text-primary">{h.title}</span>
              {h.description && <p className="text-[15px] text-muted">{h.description}</p>}
            </li>
          );
        })}
      </ul>
    </Band>
  );
}

function ServicesSection({ tone, b, bookUrl }: { tone: Tone; b: PublicBusiness; bookUrl: (serviceId?: string | null) => string }) {
  return (
    <Band id="services" tone={tone}>
      <SectionHead eyebrow="দাম আগে থেকেই জানুন" title="সেবাসমূহ" aside={<Muted>{bn(b.services.length)}টি সেবা</Muted>} />
      <ul className="grid gap-4 md:grid-cols-2">
        {b.services.map((s) => {
          const off = s.availability !== "available";
          return (
            <li key={s.id} className={`flex flex-col gap-4 p-5 transition-colors hover:border-ink sm:p-6 ${CARD}`}>
              <div className="flex gap-4">
                {s.imageUrl && <img src={s.imageUrl} alt="" loading="lazy" className="size-20 shrink-0 rounded-[12px] border-2 border-primary object-cover" />}
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <h3 className="font-display text-lg leading-snug font-semibold">{s.name}</h3>
                    {s.isFeatured && <span className="rounded-full bg-marigold px-2.5 py-0.5 text-xs font-semibold text-ink">জনপ্রিয়</span>}
                  </div>
                  {s.shortDescription && <p className="mt-0.5 line-clamp-2 text-[15px] text-muted">{s.shortDescription}</p>}
                  <p className="mt-1 flex items-center gap-1 text-sm text-subtle"><Clock className="size-4" aria-hidden />{duration(s.durationMinutes)}{s.avgRating > 0 && <> · ★ {bn(s.avgRating)}</>}</p>
                </div>
              </div>
              <div className="mt-auto flex items-center justify-between gap-3 border-t border-sand pt-4">
                <span className="font-display text-xl font-semibold text-paint-red">{priceLabel(s.priceType, s.price, s.priceMax)}</span>
                {off
                  ? <span className="rounded-full bg-sand-deep px-3 py-1.5 text-sm font-semibold text-muted">এখন পাওয়া যাচ্ছে না</span>
                  : <ToneProvider tone="cream"><CtaLink to={bookUrl(s.id)} size="md">বুক করুন</CtaLink></ToneProvider>}
              </div>
            </li>
          );
        })}
      </ul>
    </Band>
  );
}

function Muted({ children }: { children: ReactNode }) {
  const t = useTone();
  return <span className={`text-[15px] ${t.muted}`}>{children}</span>;
}

function GallerySection({ tone, items, name, onReport }: { tone: Tone; items: GalleryItem[]; name: string; onReport: (g: GalleryItem) => void }) {
  const [open, setOpen] = useState<number | null>(null);
  const [all, setAll] = useState(false);
  const shown = all ? items : items.slice(0, 7);
  return (
    <Band id="gallery" tone={tone}>
      <SectionHead eyebrow="কাজের ছবি" title="গ্যালারি" />
      <ul className="grid auto-rows-[9rem] grid-cols-2 gap-2 sm:auto-rows-[11rem] sm:grid-cols-3 sm:gap-3 lg:grid-cols-4">
        {shown.map((g, i) => (
          <li key={g.id ?? g.imageUrl} className={i === 0 && items.length > 2 ? "col-span-2 row-span-2" : ""}>
            <button onClick={() => setOpen(i)} className="block size-full overflow-hidden rounded-[14px] border-2 border-sand transition-colors duration-150 hover:border-ink" aria-label={g.caption ? `ছবি: ${g.caption}` : `ছবি ${bn(i + 1)} বড় করে দেখুন`}>
              <img src={g.imageUrl} alt={g.caption ?? `${name}-এর কাজের ছবি`} loading="lazy" className="size-full object-cover" />
            </button>
          </li>
        ))}
      </ul>
      {items.length > 7 && <MoreButton onClick={() => setAll(!all)}>{all ? "কম দেখুন" : `সব ছবি দেখুন (${bn(items.length)})`}</MoreButton>}
      {open !== null && <Lightbox items={items} index={open} onIndex={setOpen} onClose={() => setOpen(null)}
        onReport={(g) => { setOpen(null); onReport(g); }} />}
    </Band>
  );
}

function Lightbox({ items, index, onIndex, onClose, onReport }: {
  items: GalleryItem[]; index: number; onIndex: (i: number) => void; onClose: () => void; onReport: (g: GalleryItem) => void;
}) {
  const go = (by: number) => onIndex((index + by + items.length) % items.length);
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") onClose();
      if (e.key === "ArrowRight") go(1);
      if (e.key === "ArrowLeft") go(-1);
    };
    window.addEventListener("keydown", onKey);
    const overflow = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    return () => { window.removeEventListener("keydown", onKey); document.body.style.overflow = overflow; };
  });
  const g = items[index];
  return (
    <div role="dialog" aria-modal="true" aria-label="ছবি" className="fixed inset-0 z-50 flex flex-col bg-zinc-950/90 p-4" onClick={(e) => e.target === e.currentTarget && onClose()}>
      <div className="flex items-center justify-between text-white">
        <span className="text-sm">{bn(index + 1)} / {bn(items.length)}</span>
        <button onClick={onClose} className="flex size-11 items-center justify-center rounded-md hover:bg-white/10" aria-label="বন্ধ করুন"><X className="size-6" aria-hidden /></button>
      </div>
      <div className="flex min-h-0 flex-1 items-center justify-center gap-2" onClick={(e) => e.target === e.currentTarget && onClose()}>
        {items.length > 1 && <button onClick={() => go(-1)} className="flex size-11 shrink-0 items-center justify-center rounded-full bg-white/10 text-white hover:bg-white/20" aria-label="আগের ছবি"><ChevronLeft className="size-6" aria-hidden /></button>}
        <img src={g.imageUrl} alt={g.caption ?? ""} className="max-h-full min-w-0 max-w-full rounded-md object-contain" />
        {items.length > 1 && <button onClick={() => go(1)} className="flex size-11 shrink-0 items-center justify-center rounded-full bg-white/10 text-white hover:bg-white/20" aria-label="পরের ছবি"><ChevronRight className="size-6" aria-hidden /></button>}
      </div>
      <div className="flex items-center justify-center gap-4 pt-3 text-white">
        {g.caption && <p>{g.caption}</p>}
        <button onClick={() => onReport(g)} className="inline-flex min-h-9 items-center gap-1 text-sm text-white/70 hover:text-white hover:underline">
          <Flag className="size-3.5" aria-hidden />ছবিটি রিপোর্ট করুন
        </button>
      </div>
    </div>
  );
}

/** Reviews shown per page; the profile itself already carries the first page (the latest five). */
const REVIEWS_PER_PAGE = 5;

function ReviewsSection({ tone, b, totalReviews }: { tone: Tone; b: PublicBusiness; totalReviews: number }) {
  const [page, setPage] = usePage();
  const more = useQuery({
    queryKey: ["public", "reviews", b.id, page],
    queryFn: () => api.get<Paged<PublicReview>>(`/api/public/businesses/${b.id}/reviews`, { page, pageSize: REVIEWS_PER_PAGE }),
    enabled: page > 1,
    placeholderData: keepPreviousData,
  });
  const shown = page === 1 ? b.latestReviews : more.data?.items ?? [];
  return (
    <Band id="reviews" tone={tone}>
      <SectionHead eyebrow="গ্রাহকরা যা বলছেন" title="গ্রাহক রিভিউ" />
      <div className="grid items-start gap-5 lg:grid-cols-[300px_minmax(0,1fr)]">
        <div className={`flex flex-col gap-4 p-6 lg:sticky lg:top-24 ${CARD}`}>
          <div className="flex items-end gap-3">
            <span className="font-display text-6xl leading-none font-semibold text-primary">{bn(b.avgRating)}</span>
            <div className="pb-1">
              <div className="text-lg tracking-widest text-marigold" aria-hidden>{"★".repeat(Math.round(b.avgRating))}</div>
              <div className="text-sm text-subtle">{bn(b.reviewCount)} রিভিউ</div>
            </div>
          </div>
          <div className="flex flex-col gap-1.5">
            {["5", "4", "3", "2", "1"].map((star) => {
              const n = b.ratingDistribution[star] ?? 0;
              return (
                <div key={star} className="flex items-center gap-2.5 text-sm">
                  <span className="w-7">{bn(star)}★</span>
                  <span className="h-2.5 flex-1 overflow-hidden rounded-full bg-sand-deep"><span className="block h-full rounded-full bg-marigold" style={{ width: `${(n / totalReviews) * 100}%` }} /></span>
                  <span className="w-9 text-right text-subtle">{bn(n)}</span>
                </div>
              );
            })}
          </div>
          <p className="flex items-center gap-1.5 text-sm text-brand-green"><CheckCircle2 className="size-4 shrink-0" aria-hidden />শুধু সম্পন্ন বুকিংয়ের গ্রাহকরাই রিভিউ দিতে পারেন</p>
        </div>
        <div className={`px-5 sm:px-6 ${CARD}`}>
          {page > 1 && !more.data && <Skeleton className="my-5 h-40" />}
          <ul className="divide-y divide-sand">
            {shown.map((r) => (
              <li key={r.id} className="flex flex-col gap-2 py-5">
                <div className="flex items-center gap-3">
                  <span aria-hidden className={`flex size-11 shrink-0 items-center justify-center rounded-full text-xl leading-none ${initialFont(initialOf(r.customerName))}`} style={{ background: paintFor(r.customerName.length).bg, color: paintFor(r.customerName.length).fg }}><span className="translate-y-[0.06em]">{initialOf(r.customerName)}</span></span>
                  <div className="min-w-0 flex-1"><div className="font-semibold">{r.customerName}</div><div className="truncate text-sm text-subtle">{r.serviceName} · {dateShort(r.createdAt)}</div></div>
                  <Stars value={r.rating} />
                </div>
                {r.comment && <p className="text-ink/85">{r.comment}</p>}
                {r.photos.length > 0 && <ReviewPhotos photos={r.photos} />}
                {r.replyBody && <div className="rounded-[12px] border-l-4 border-primary bg-sand-deep px-4 py-3 text-[15px]"><span className="font-semibold">ব্যবসার উত্তর: </span>{r.replyBody}</div>}
              </li>
            ))}
          </ul>
          <div className="pb-4"><Pagination page={page} total={totalReviews} pageSize={REVIEWS_PER_PAGE} onChange={setPage} scrollTop={false} label="রিভিউর পাতা" /></div>
        </div>
      </div>
    </Band>
  );
}

function FaqSection({ tone, items }: { tone: Tone; items: PublicBusiness["faqs"] }) {
  return (
    <Band id="faqs" tone={tone} narrow>
      <SectionHead eyebrow="জেনে নিন" title="সাধারণ প্রশ্নোত্তর" center />
      <div className="flex flex-col gap-3">
        {items.map((f, i) => (
          <details key={f.id ?? i} className={`group open:border-ink ${CARD}`}>
            <summary className="flex min-h-14 cursor-pointer list-none items-center gap-3 px-5 py-3 font-display text-lg font-semibold text-primary [&::-webkit-details-marker]:hidden">
              <span className="flex-1">{f.question}</span>
              <Rosette color="#c4373f" className="size-5 shrink-0 transition-transform group-open:rotate-45" />
            </summary>
            <p className="px-5 pb-5 whitespace-pre-line text-[15px] text-ink/85">{f.answer}</p>
          </details>
        ))}
      </div>
    </Band>
  );
}

function TeamSection({ tone, members }: { tone: Tone; members: PublicBusiness["team"] }) {
  return (
    <Band id="team" tone={tone}>
      <SectionHead eyebrow="যাদের হাতে কাজ" title="আমাদের টিম" center />
      <ul className="grid grid-cols-2 gap-4 sm:grid-cols-3 lg:grid-cols-4">
        {members.map((m, i) => (
          <li key={i} className={`flex flex-col items-center gap-3 p-5 text-center ${CARD}`}>
            {m.avatarUrl
              ? <img src={m.avatarUrl} alt="" className="size-20 rounded-full object-cover shadow-[0_0_0_3px_var(--color-paper),0_0_0_5px_var(--color-marigold)]" />
              : <span aria-hidden className={`flex size-20 items-center justify-center rounded-full text-3xl leading-none ${initialFont(initialOf(m.name))}`} style={{ background: paintFor(i).bg, color: paintFor(i).fg, boxShadow: `inset 0 0 0 4px var(--color-paper), 0 0 0 2px ${paintFor(i).bg}` }}><span className="translate-y-[0.06em]">{initialOf(m.name)}</span></span>}
            <div className="flex flex-col items-center gap-1">
              <div className="font-display text-lg leading-tight font-semibold">{m.name}</div>
              {m.roleName && <span className="rounded-full bg-primary px-2.5 py-0.5 text-xs font-semibold text-white">{m.roleName}</span>}
              {m.title && m.title !== m.roleName && <div className="text-sm text-muted">{m.title}</div>}
            </div>
          </li>
        ))}
      </ul>
    </Band>
  );
}

function AboutSection({ tone, b, today }: { tone: Tone; b: PublicBusiness; today: number }) {
  const text = b.description || b.shortDescription;
  const facts = ([
    ["ঠিকানা", b.addressLine ? [b.addressLine, b.zoneName].filter(Boolean).join(", ") : null],
    ["সেবা এলাকা", b.coverageNote], ["বাতিলের নীতি", b.cancellationPolicy],
  ] as [string, string | null][]).filter(([, v]) => !!v);
  const left = !!text || facts.length > 0;
  return (
    <Band id="about" tone={tone}>
      <SectionHead eyebrow="আমাদের সম্পর্কে" title="পরিচিতি" />
      <div className={`grid items-start gap-5 ${left && b.hours.length ? "lg:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)]" : ""}`}>
        {left && (
          <div className={`flex flex-col gap-6 p-6 sm:p-7 ${CARD}`}>
            {text && <p className="text-lg leading-relaxed whitespace-pre-line text-ink/85">{text}</p>}
            {facts.length > 0 && (
              <dl className="grid gap-4 text-[15px] sm:grid-cols-2">
                {facts.map(([k, v]) => <div key={k}><dt className="text-muted">{k}</dt><dd className="font-semibold">{v}</dd></div>)}
              </dl>
            )}
          </div>
        )}
        {b.hours.length > 0 && (
          <div className={`p-6 ${CARD}`}>
            <h3 className="mb-3 flex items-center gap-2 font-display text-lg font-semibold text-primary"><Clock className="size-5" aria-hidden />কাজের সময়</h3>
            <ul className="flex flex-col gap-0.5 text-[15px]">
              {DAY_NAMES.map((name, d) => {
                const hrs = b.hours.filter((h) => h.dayOfWeek === d);
                return (
                  <li key={name} className={`flex justify-between gap-4 rounded-[8px] px-3 py-1.5 ${d === today ? "bg-marigold-soft font-semibold" : ""}`}>
                    <span>{name}</span><span className={hrs.length ? "" : "text-subtle"}>{hrs.length ? hoursLabel(hrs) : "বন্ধ"}</span>
                  </li>
                );
              })}
            </ul>
          </div>
        )}
      </div>
    </Band>
  );
}

function ReportModal({ target, onClose, businessId }: { target: ReportTarget | null; onClose: () => void; businessId: string }) {
  const [reason, setReason] = useState(target?.contentType ? "inappropriate_content" : "misleading_information");
  const [description, setDescription] = useState("");
  const toast = useToast();
  const m = useMutation({
    mutationFn: () => api.post("/api/reports", {
      targetType: "business", targetBusinessId: businessId, reason, description,
      contentType: target?.contentType, contentId: target?.contentId,
    }),
    onSuccess: () => { toast("রিপোর্ট জমা হয়েছে। মডারেটর পর্যালোচনা করবেন।"); onClose(); setDescription(""); },
  });
  return (
    <Modal open={!!target} onClose={onClose} title={target?.contentType ? "রিপোর্ট করুন" : "ব্যবসাটি রিপোর্ট করুন"}
      footer={<><Button variant="ghost" onClick={onClose}>বাতিল</Button><Button variant="danger" loading={m.isPending} onClick={() => m.mutate()}>রিপোর্ট জমা দিন</Button></>}>
      <div className="flex flex-col gap-4">
        <ErrorBox error={m.error} />
        {target?.label && <p className="rounded-md bg-bg px-3 py-2 text-[15px]">{target.label}</p>}
        <label className="label">কারণ
          <select className="input" value={reason} onChange={(e) => setReason(e.target.value)}>
            {Object.entries(REPORT_REASONS).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
          </select>
        </label>
        <label className="label">বিস্তারিত <span className="text-sm font-normal text-subtle">(ঐচ্ছিক)</span>
          <textarea className="input" rows={4} value={description} onChange={(e) => setDescription(e.target.value)} />
        </label>
      </div>
    </Modal>
  );
}
