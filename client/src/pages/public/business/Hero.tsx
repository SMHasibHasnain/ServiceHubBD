import type { ReactNode, Ref } from "react";
import { BadgeCheck, Heart, MapPin, Share2 } from "lucide-react";
import type { PublicBusiness } from "../../../api/types";
import { CoverArt, PetalPattern, Rosette, initialFont, initialOf } from "../../../components/brand";
import { Stars } from "../../../components/ui";
import { bn } from "../../../lib/format";
import { CtaLink, GhostLink, ToneProvider, useTone } from "./tone";

export type HeroProps = {
  b: PublicBusiness;
  bookUrl: string;
  isFav: boolean;
  favBusy: boolean;
  onFav: () => void;
  onShare: () => void;
  heroRef: Ref<HTMLDivElement>;
};

/**
 * Top of the business page in the owner's chosen layout. Whatever the layout, the trust signals (verified badge,
 * rating, area) and the booking button are always here; the headline, sub-text and button label are the owner's.
 */
export function Hero(props: HeroProps) {
  const layout = props.b.hero.layout;
  return (
    <div ref={props.heroRef}>
      {layout === "photo" ? <PhotoHero {...props} /> : layout === "split" ? <SplitHero {...props} /> : <SignboardHero {...props} />}
    </div>
  );
}

const hasPhoto = (b: PublicBusiness) => b.headerStyle !== "color" && !!b.coverUrl;

function Logo({ b, size }: { b: PublicBusiness; size: "sm" | "lg" }) {
  const box = size === "lg" ? "size-16 sm:size-24" : "size-12 sm:size-14";
  const text = size === "lg" ? "text-3xl sm:text-5xl" : "text-2xl sm:text-[26px]";
  return (
    <span className="shrink-0 rounded-full bg-cream p-1 shadow-[0_0_0_3px_var(--color-marigold)]">
      {b.logoUrl
        ? <img src={b.logoUrl} alt="" className={`${box} rounded-full object-cover`} />
        : <span aria-hidden className={`flex ${box} items-center justify-center rounded-full leading-none text-primary ${text} ${initialFont(initialOf(b.name))}`}><span className="translate-y-[0.06em]">{initialOf(b.name)}</span></span>}
    </span>
  );
}

/** Verified, rating (or "new") and area: only what the business actually has. */
function Facts({ b, onDark }: { b: PublicBusiness; onDark: boolean }) {
  const chip = onDark ? "bg-cream/12 text-cream" : "bg-sand-deep text-ink";
  return (
    <ul className="flex flex-wrap items-center gap-2 text-sm sm:text-[15px]">
      {b.isVerified && <li className="inline-flex items-center gap-1.5 rounded-full bg-leaf px-3 py-1 font-semibold text-white"><BadgeCheck className="size-4" aria-hidden />যাচাইকৃত</li>}
      {b.reviewCount > 0
        ? <li className={`inline-flex items-center gap-1.5 rounded-full px-3 py-1 ${chip}`}><Stars value={b.avgRating} className={onDark ? "text-cream" : ""} /><span className="opacity-75">({bn(b.reviewCount)} রিভিউ)</span></li>
        : b.completedBookingCount === 0 && <li className={`inline-flex items-center rounded-full px-3 py-1 ${chip}`}>নতুন সেবাদাতা</li>}
      {b.zoneName && <li className={`inline-flex min-w-0 items-center gap-1.5 rounded-full px-3 py-1 ${chip}`}><MapPin className="size-4 shrink-0 text-marigold" aria-hidden /><span className="truncate">{b.zoneName}</span></li>}
    </ul>
  );
}

function SaveShare({ isFav, favBusy, onFav, onShare, onDark }: Pick<HeroProps, "isFav" | "favBusy" | "onFav" | "onShare"> & { onDark: boolean }) {
  const base = "inline-flex min-h-10 items-center justify-center gap-2 rounded-full px-3.5 text-sm font-semibold whitespace-nowrap transition-colors";
  const save = isFav ? "bg-rose text-white" : onDark ? "bg-cream text-ink hover:bg-marigold" : "bg-paper text-ink border-[1.5px] border-sand hover:border-ink";
  const share = onDark ? "border-2 border-cream/50 text-cream hover:border-marigold hover:text-marigold" : "border-[1.5px] border-sand bg-paper text-ink hover:border-ink";
  return (
    <div className="flex gap-2">
      <button type="button" onClick={onFav} disabled={favBusy} aria-pressed={isFav} className={`${base} ${save}`}>
        <Heart className="size-4" fill={isFav ? "currentColor" : "none"} aria-hidden />{isFav ? "সংরক্ষিত" : "সংরক্ষণ"}
      </button>
      <button type="button" onClick={onShare} className={`${base} ${share}`}><Share2 className="size-4" aria-hidden />শেয়ার</button>
    </div>
  );
}

function Buttons({ b, bookUrl }: { b: PublicBusiness; bookUrl: string }) {
  return (
    <div className="flex flex-col gap-2.5 min-[420px]:flex-row min-[420px]:flex-wrap">
      <CtaLink to={bookUrl}>{b.hero.ctaLabel || "অ্যাপয়েন্টমেন্ট বুক করুন"}</CtaLink>
      {b.hero.showServicesLink && b.services.length > 0 && <GhostLink href="#services">সেবা ও দাম দেখুন</GhostLink>}
    </div>
  );
}

/** Headline block shared by the photo and split layouts. Without an owner headline, the name is the headline. */
function Copy({ b, onDark, big }: { b: PublicBusiness; onDark: boolean; big: string }) {
  const t = useTone();
  const headline = b.hero.headline;
  return (
    <>
      {headline ? (
        <div className="flex items-center gap-3">
          <Logo b={b} size="sm" />
          <div className="min-w-0">
            <h1 className={`font-display text-xl leading-tight font-bold [overflow-wrap:anywhere] sm:text-2xl ${onDark ? "text-cream" : "text-ink"}`}>{b.name}</h1>
            {b.categoryName && <p className={`font-painted text-lg leading-snug ${t.eyebrow}`}>{b.categoryName}</p>}
          </div>
        </div>
      ) : (
        <div className="flex items-center gap-4">
          <Logo b={b} size="lg" />
          {b.categoryName && <p className={`font-painted text-xl sm:text-2xl ${t.eyebrow}`}>{b.categoryName}</p>}
        </div>
      )}
      {headline
        ? <p className={`font-display leading-[1.08] font-extrabold text-balance [overflow-wrap:anywhere] ${big} ${onDark ? "text-cream" : "text-primary"}`}>{headline}</p>
        : <h1 className={`font-display leading-[1.08] font-extrabold text-balance [overflow-wrap:anywhere] ${big} ${onDark ? "text-cream" : "text-primary"}`}>{b.name}</h1>}
      {(b.hero.subheadline || b.tagline) && (
        <p className={`max-w-2xl text-lg text-pretty whitespace-pre-line sm:text-xl ${onDark ? "text-cream/90" : "text-muted"}`}>{b.hero.subheadline || b.tagline}</p>
      )}
    </>
  );
}

// ---------- signboard: cover strip + navy nameplate ----------

function SignboardHero({ b, bookUrl, ...actions }: HeroProps) {
  const photo = hasPhoto(b);
  return (
    <div className="mx-auto max-w-6xl px-4 pt-5 pb-10 sm:px-6 sm:pt-8 sm:pb-14">
      <div className="rounded-[20px] bg-brand-navy p-1.5 sm:p-2">
        <div className={`overflow-hidden rounded-[14px] border-[3px] border-marigold ${photo ? "h-40 sm:h-64 lg:h-72" : "h-24 sm:h-36 lg:h-40"}`}>
          {b.headerStyle === "color"
            ? <div className="relative size-full bg-primary"><PetalPattern className="opacity-[0.12]" /></div>
            : photo ? <img src={b.coverUrl!} alt={`${b.name} কভার ছবি`} className="size-full object-cover" /> : <CoverArt categoryId={b.categoryId} tile={false} className="size-full" />}
        </div>
      </div>
      <Nameplate b={b} bookUrl={bookUrl} {...actions} />
    </div>
  );
}

function Nameplate({ b, bookUrl, isFav, favBusy, onFav, onShare }: Omit<HeroProps, "heroRef">) {
  return (
    <div className="relative z-10 -mt-8 px-2 sm:-mt-14 sm:px-8">
      <div className="relative flex flex-col gap-5 rounded-[18px] border-4 border-marigold bg-brand-navy p-4 text-cream shadow-[0_5px_0_var(--color-night)] sm:p-7 sm:shadow-[0_6px_0_var(--color-night)]">
        <Rosette className="absolute -top-4 -left-4 hidden size-9 sm:block" />
        <Rosette color="#e9b24a" className="absolute -top-4 -right-4 hidden size-9 sm:block" />
        <div className="flex flex-wrap items-center gap-x-5 gap-y-4">
          <Logo b={b} size="lg" />
          <div className="min-w-0 flex-[1_1_180px]">
            <h1 className="font-display text-[24px] leading-tight font-extrabold [overflow-wrap:anywhere] sm:text-4xl lg:text-[44px]">{b.name}</h1>
            {b.categoryName && <p className="mt-0.5 font-painted text-lg text-marigold sm:text-xl">{b.categoryName}</p>}
          </div>
          <div className="w-full sm:w-auto"><SaveShare isFav={isFav} favBusy={favBusy} onFav={onFav} onShare={onShare} onDark /></div>
        </div>
        <Facts b={b} onDark />
        {(b.hero.headline || b.hero.subheadline || b.tagline) && (
          <div className="flex flex-col gap-1.5 border-t border-cream/15 pt-5">
            {b.hero.headline && <p className="font-display text-2xl leading-snug font-bold text-balance text-cream sm:text-3xl">{b.hero.headline}</p>}
            {(b.hero.subheadline || b.tagline) && <p className="max-w-3xl text-pretty whitespace-pre-line text-cream/85 sm:text-lg">{b.hero.subheadline || b.tagline}</p>}
          </div>
        )}
        <DarkButtons b={b} bookUrl={bookUrl} />
      </div>
    </div>
  );
}

function DarkButtons({ b, bookUrl }: { b: PublicBusiness; bookUrl: string }) {
  return <ToneScope dark><Buttons b={b} bookUrl={bookUrl} /></ToneScope>;
}

// ---------- photo: full-width cover with the text on it ----------

function PhotoHero({ b, bookUrl, isFav, favBusy, onFav, onShare }: HeroProps) {
  const photo = hasPhoto(b);
  return (
    <section className="relative isolate overflow-hidden bg-brand-navy text-cream">
      {photo
        ? <img src={b.coverUrl!} alt="" className="absolute inset-0 -z-10 size-full object-cover" />
        : <div className="absolute inset-0 -z-10 bg-primary"><PetalPattern className="opacity-[0.1]" /></div>}
      {/* Darkens the photo towards the text so it stays readable on any picture. */}
      {photo && <div aria-hidden className="absolute inset-0 -z-10 bg-[linear-gradient(to_top,rgb(6_20_46/0.92),rgb(6_20_46/0.55)_55%,rgb(6_20_46/0.25))]" />}
      <ToneScope dark>
        <div className="mx-auto flex min-h-[540px] max-w-6xl flex-col justify-end gap-5 px-4 pt-20 pb-12 sm:min-h-[620px] sm:px-6 sm:pb-16">
          <div className="absolute top-5 right-4 sm:top-8 sm:right-6"><SaveShare isFav={isFav} favBusy={favBusy} onFav={onFav} onShare={onShare} onDark /></div>
          <div className="flex max-w-3xl flex-col gap-5">
            <Copy b={b} onDark big="text-[38px] sm:text-6xl lg:text-7xl" />
            <Facts b={b} onDark />
            <Buttons b={b} bookUrl={bookUrl} />
          </div>
        </div>
      </ToneScope>
    </section>
  );
}

// ---------- split: text beside the photo ----------

function SplitHero({ b, bookUrl, isFav, favBusy, onFav, onShare }: HeroProps) {
  const photo = hasPhoto(b);
  return (
    <section className="relative overflow-hidden bg-cream">
      <div className="mx-auto grid max-w-6xl items-center gap-10 px-4 pt-8 pb-14 sm:px-6 sm:pt-12 sm:pb-20 lg:grid-cols-[minmax(0,1.05fr)_minmax(0,1fr)] lg:gap-14">
        <div className="flex min-w-0 flex-col gap-5">
          <Copy b={b} onDark={false} big="text-[36px] sm:text-5xl lg:text-[56px]" />
          <Facts b={b} onDark={false} />
          <Buttons b={b} bookUrl={bookUrl} />
          <SaveShare isFav={isFav} favBusy={favBusy} onFav={onFav} onShare={onShare} onDark={false} />
        </div>
        {/* Without a photo the frame is only decoration: phones skip it so the offer and services come sooner. */}
        <div className={`relative ${photo || b.headerStyle === "color" ? "" : "hidden lg:block"}`}>
          <div className="rounded-[22px] bg-brand-navy p-2 shadow-[8px_8px_0_var(--color-paint-red)]">
            <div className="aspect-[4/3] overflow-hidden rounded-[16px] border-[3px] border-marigold">
              {b.headerStyle === "color"
                ? <div className="relative size-full bg-primary"><PetalPattern className="opacity-[0.12]" /></div>
                : photo ? <img src={b.coverUrl!} alt={`${b.name} কভার ছবি`} className="size-full object-cover" /> : <CoverArt categoryId={b.categoryId} className="size-full" />}
            </div>
          </div>
          <Rosette className="absolute -top-4 -left-4 size-10" />
        </div>
      </div>
    </section>
  );
}

/** Lets Buttons/Copy pick dark-band colours outside a Band. */
function ToneScope({ dark, children }: { dark: boolean; children: ReactNode }) {
  return <ToneProvider tone={dark ? "dark" : "cream"}>{children}</ToneProvider>;
}
