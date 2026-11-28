import type { ReactNode } from "react";
import { BadgeCheck, CalendarClock, Clock, MapPin } from "lucide-react";
import type { PageBlock, PublicBusiness, Tone } from "../../../api/types";
import { bn, clock, dateShort } from "../../../lib/format";
import { HIGHLIGHT_ICONS, offerEnded, youtubeId } from "../../../lib/page";
import { paintFor } from "../../../components/brand";
import { Band, CARD, CtaLink, SectionHead, ToneProvider, useTone } from "./tone";

type BlockProps = { block: PageBlock; b: PublicBusiness; tone: Tone; bookUrl: (serviceId?: string | null) => string; todayHours: string | null };

/** The band colour a block gets when the owner left it on automatic. */
export const BLOCK_DEFAULT_TONE: Partial<Record<PageBlock["type"], Tone>> = { offer: "sand", cta: "accent" };

/** One owner-made block. Renders nothing when it has nothing to show (an ended offer, a video without a link). */
export function BlockView(props: BlockProps) {
  const { block, tone } = props;
  const id = `block-${block.id}`;
  switch (block.type) {
    case "offer": return offerEnded(block.endsOn) ? null : <Band id={id} tone={tone}><Offer {...props} /></Band>;
    case "map": return <MapBlock {...props} />;
    case "text": return <Band id={id} tone={tone} narrow><TextBlock block={block} /></Band>;
    case "image_text": return <Band id={id} tone={tone}><ImageText {...props} /></Band>;
    case "cards": return <Band id={id} tone={tone}><Cards block={block} /></Band>;
    case "cta": return <Band id={id} tone={tone} narrow><Cta {...props} /></Band>;
    case "video": return youtubeId(block.videoUrl) ? <Band id={id} tone={tone}><VideoBlock block={block} /></Band> : null;
  }
}

function Body({ text, className = "" }: { text?: string | null; className?: string }) {
  const t = useTone();
  return text ? <p className={`text-lg leading-relaxed text-pretty whitespace-pre-line ${t.muted} ${className}`}>{text}</p> : null;
}

function daysLeft(endsOn: string) {
  const today = new Date(new Date().toLocaleDateString("en-CA", { timeZone: "Asia/Dhaka" }));
  return Math.round((new Date(endsOn).getTime() - today.getTime()) / 86_400_000);
}

/** A coupon-like card: painted badge, the offer, how long it runs and a booking button. */
function Offer({ block, bookUrl }: BlockProps) {
  const left = block.endsOn ? daysLeft(block.endsOn) : null;
  return (
    <div className="mx-auto max-w-4xl">
      <div className="relative grid overflow-hidden rounded-[22px] border-[2.5px] border-ink bg-paper text-ink shadow-[6px_6px_0_var(--color-paint-red)] sm:grid-cols-[auto_minmax(0,1fr)]">
        {block.imageUrl ? (
          <div className="relative h-48 sm:h-auto sm:w-64">
            <img src={block.imageUrl} alt="" className="absolute inset-0 size-full object-cover" />
            {block.badge && <span className="absolute top-3 left-3 rounded-full bg-paint-red px-4 py-1.5 font-display text-xl font-bold text-cream shadow-[0_3px_0_var(--color-night)]">{block.badge}</span>}
          </div>
        ) : block.badge ? (
          // The cut edge of a coupon: dashed line with notches.
          <div className="relative flex items-center justify-center border-b-2 border-dashed border-sand bg-marigold-soft px-8 py-7 sm:border-r-2 sm:border-b-0 sm:py-10">
            <span className="flex size-32 items-center justify-center rounded-full bg-paint-red p-3 text-center font-display text-[26px] leading-tight font-extrabold text-balance text-cream shadow-[inset_0_0_0_4px_var(--color-marigold-soft),0_0_0_3px_var(--color-paint-red)] sm:size-36 sm:text-3xl">
              {block.badge}
            </span>
          </div>
        ) : null}
        <div className="flex flex-col items-start gap-3 p-6 sm:p-8">
          <span className="font-painted text-xl text-paint-red">{block.eyebrow || "বিশেষ অফার"}</span>
          <h2 className="font-display text-[26px] leading-tight font-bold text-primary sm:text-3xl">{block.title}</h2>
          {block.body && <p className="text-pretty whitespace-pre-line text-muted">{block.body}</p>}
          {block.endsOn && left !== null && (
            <p className="inline-flex items-center gap-1.5 rounded-full bg-sand-deep px-3 py-1 text-sm font-semibold">
              <CalendarClock className="size-4 text-paint-red" aria-hidden />
              {dateShort(block.endsOn)} পর্যন্ত{left === 0 ? " · আজই শেষ দিন" : left > 0 && left <= 14 ? ` · আর ${bn(left)} দিন` : ""}
            </p>
          )}
          <div className="pt-1"><OnLight><CtaLink to={bookUrl(block.serviceId)} size="md">{block.buttonLabel || "অফারটি নিন"}</CtaLink></OnLight></div>
        </div>
      </div>
    </div>
  );
}

/** The offer card is paper on every band, so its button uses the light-band colours. */
function OnLight({ children }: { children: ReactNode }) {
  return <ToneProvider tone="cream">{children}</ToneProvider>;
}

function TextBlock({ block }: { block: PageBlock }) {
  return (
    <div className="text-center">
      <SectionHead eyebrow={block.eyebrow} title={block.title} center />
      <Body text={block.body} className="-mt-3" />
    </div>
  );
}

function ImageText({ block, bookUrl }: BlockProps) {
  const right = block.imageSide === "right";
  return (
    <div className="grid items-center gap-8 md:grid-cols-2 md:gap-14">
      <div className={`rounded-[20px] bg-brand-navy p-1.5 shadow-[6px_6px_0_var(--color-marigold)] ${right ? "md:order-last" : ""}`}>
        <div className="aspect-[4/3] overflow-hidden rounded-[15px] border-[3px] border-marigold">
          {block.imageUrl && <img src={block.imageUrl} alt="" loading="lazy" className="size-full object-cover" />}
        </div>
      </div>
      <div className="flex min-w-0 flex-col items-start gap-4">
        <div className="-mb-6 w-full"><SectionHead eyebrow={block.eyebrow} title={block.title} /></div>
        <Body text={block.body} />
        {block.buttonLabel && <CtaLink to={bookUrl(block.serviceId)} size="md">{block.buttonLabel}</CtaLink>}
      </div>
    </div>
  );
}

function Cards({ block }: { block: PageBlock }) {
  const cards = block.cards ?? [];
  const cols = cards.length >= 3 ? "lg:grid-cols-3" : cards.length === 2 ? "sm:grid-cols-2" : "";
  return (
    <>
      <SectionHead eyebrow={block.eyebrow} title={block.title} center />
      {block.body && <Body text={block.body} className="mx-auto -mt-4 mb-8 max-w-2xl text-center" />}
      <ul className={`grid gap-4 sm:grid-cols-2 sm:gap-5 ${cols}`}>
        {cards.map((c, i) => {
          const Icon = HIGHLIGHT_ICONS[c.iconKey]?.icon ?? BadgeCheck;
          const p = paintFor(i);
          return (
            <li key={i} className={`flex flex-col gap-3 p-6 ${CARD}`}>
              <span aria-hidden className="flex size-12 items-center justify-center rounded-full" style={{ background: p.bg, color: p.fg, boxShadow: `inset 0 0 0 3px var(--color-paper), 0 0 0 2px ${p.bg}` }}>
                <Icon className="size-5" />
              </span>
              <span className="font-display text-xl font-semibold text-primary">{c.title}</span>
              {c.body && <span className="whitespace-pre-line text-muted">{c.body}</span>}
            </li>
          );
        })}
      </ul>
    </>
  );
}

function Cta({ block, bookUrl }: BlockProps) {
  const t = useTone();
  return (
    <div className="flex flex-col items-center gap-5 text-center">
      {block.eyebrow && <span className={`font-painted text-2xl ${t.eyebrow}`}>{block.eyebrow}</span>}
      <h2 className={`font-display text-[32px] leading-tight font-extrabold text-balance sm:text-5xl ${t.title}`}>{block.title}</h2>
      <Body text={block.body} />
      <CtaLink to={bookUrl(block.serviceId)}>{block.buttonLabel || "এখনই বুক করুন"}</CtaLink>
    </div>
  );
}

function VideoBlock({ block }: { block: PageBlock }) {
  const id = youtubeId(block.videoUrl)!;
  return (
    <div className="mx-auto max-w-4xl">
      <SectionHead eyebrow={block.eyebrow} title={block.title} center />
      <div className="rounded-[20px] bg-brand-navy p-1.5 shadow-[6px_6px_0_var(--color-marigold)]">
        <div className="aspect-video overflow-hidden rounded-[15px]">
          <iframe src={`https://www.youtube-nocookie.com/embed/${id}?rel=0`} title={block.title || "ভিডিও"} loading="lazy"
            allow="accelerometer; encrypted-media; gyroscope; picture-in-picture" allowFullScreen className="size-full" />
        </div>
      </div>
      {block.body && <Body text={block.body} className="mt-6 text-center" />}
    </div>
  );
}

/** Where the business is: address facts beside a Google map (no key needed for the embed). Contact stays on the platform. */
function MapBlock({ block, b, tone, bookUrl, todayHours }: BlockProps) {
  const query = b.latitude != null && b.longitude != null
    ? `${b.latitude},${b.longitude}`
    : b.addressLine ? [b.addressLine, b.zoneName, "Bangladesh"].filter(Boolean).join(", ") : null;
  if (!query && !b.zoneName && !b.coverageNote) return null;
  return (
    <Band id={`block-${block.id}`} tone={tone}>
      <SectionHead eyebrow={block.eyebrow} title={block.title || "যেখানে পাবেন"} />
      <div className={`grid gap-5 ${query ? "lg:grid-cols-[minmax(0,0.9fr)_minmax(0,1.4fr)]" : ""}`}>
        <div className={`flex flex-col gap-5 p-6 ${CARD}`}>
          {(b.addressLine || b.zoneName) && (
            <div className="flex gap-3"><MapPin className="mt-0.5 size-5 shrink-0 text-paint-red" aria-hidden />
              <div><div className="text-sm text-muted">ঠিকানা</div><div className="font-semibold">{[b.addressLine, b.zoneName].filter(Boolean).join(", ")}</div></div>
            </div>
          )}
          {b.coverageNote && (
            <div className="flex gap-3"><BadgeCheck className="mt-0.5 size-5 shrink-0 text-leaf" aria-hidden />
              <div><div className="text-sm text-muted">সেবা এলাকা</div><div className="font-semibold">{b.coverageNote}</div></div>
            </div>
          )}
          {todayHours && (
            <div className="flex gap-3"><Clock className="mt-0.5 size-5 shrink-0 text-primary" aria-hidden />
              <div><div className="text-sm text-muted">আজ</div><div className="font-semibold">{todayHours}</div></div>
            </div>
          )}
          <div className="mt-auto"><OnLight><CtaLink to={bookUrl()} size="md">{block.buttonLabel || "অ্যাপয়েন্টমেন্ট বুক করুন"}</CtaLink></OnLight></div>
        </div>
        {query && (
          <div className="min-h-72 overflow-hidden rounded-[16px] border-[2.5px] border-ink">
            <iframe title={`${b.name}-এর ম্যাপ`} loading="lazy" referrerPolicy="no-referrer-when-downgrade" className="size-full min-h-72"
              src={`https://maps.google.com/maps?q=${encodeURIComponent(query)}&z=15&output=embed`} />
          </div>
        )}
      </div>
    </Band>
  );
}

export const hoursLabel = (hours: PublicBusiness["hours"]) => hours.map((h) => `${clock(h.opensAt)}–${clock(h.closesAt)}`).join(", ");
