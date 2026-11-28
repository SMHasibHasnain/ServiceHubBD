import { createContext, useContext, type ReactNode } from "react";
import { Link } from "react-router";
import type { Tone } from "../../../api/types";
import { PetalPattern } from "../../../components/brand";

/**
 * Colours for one full-width band of the business page. Light bands use the theme accent for titles and buttons;
 * dark bands ("accent" = the theme colour, "dark" = brand navy) switch to cream text and marigold buttons.
 * Cards inside a band always stay paper-coloured, so their text is readable on any band.
 */
const STYLES: Record<Tone, { bg: string; title: string; eyebrow: string; body: string; muted: string; dark: boolean }> = {
  cream: { bg: "bg-cream", title: "text-primary", eyebrow: "text-paint-red", body: "text-ink", muted: "text-muted", dark: false },
  paper: { bg: "bg-paper border-y-[1.5px] border-sand", title: "text-primary", eyebrow: "text-paint-red", body: "text-ink", muted: "text-muted", dark: false },
  sand: { bg: "bg-sand-deep border-y-[1.5px] border-sand", title: "text-primary", eyebrow: "text-paint-red", body: "text-ink", muted: "text-[#4a4232]", dark: false },
  accent: { bg: "bg-primary", title: "text-white", eyebrow: "text-marigold", body: "text-white", muted: "text-white/80", dark: true },
  dark: { bg: "bg-brand-navy", title: "text-cream", eyebrow: "text-marigold", body: "text-cream", muted: "text-[#cfd8ea]", dark: true },
};

const ToneContext = createContext<Tone>("cream");
export const useTone = () => STYLES[useContext(ToneContext)];
export function ToneProvider({ tone, children }: { tone: Tone; children: ReactNode }) {
  return <ToneContext.Provider value={tone}>{children}</ToneContext.Provider>;
}

/** One section of the page: full-width colour band, content in the page column. */
export function Band({ id, tone, children, narrow = false, label }: {
  id: string; tone: Tone; children: ReactNode; narrow?: boolean; label?: string;
}) {
  const t = STYLES[tone];
  return (
    <ToneContext.Provider value={tone}>
      <section id={id} aria-label={label} className={`relative scroll-mt-20 overflow-hidden ${t.bg}`}>
        {t.dark && <PetalPattern className="opacity-[0.06]" />}
        <div className={`relative mx-auto px-4 py-14 sm:px-6 sm:py-20 ${narrow ? "max-w-3xl" : "max-w-6xl"}`}>{children}</div>
      </section>
    </ToneContext.Provider>
  );
}

/** Painted eyebrow + section title, in the band's colours. */
export function SectionHead({ id, eyebrow, title, center = false, aside }: {
  id?: string; eyebrow?: string | null; title?: string | null; center?: boolean; aside?: ReactNode;
}) {
  const t = useTone();
  if (!title && !eyebrow) return null;
  return (
    <div className={`mb-8 flex gap-x-6 gap-y-2 sm:mb-10 ${center ? "flex-col items-center text-center" : "flex-wrap items-end justify-between"}`}>
      <div className={center ? "flex flex-col items-center" : ""}>
        {eyebrow && <span className={`block font-painted text-xl sm:text-2xl ${t.eyebrow}`}>{eyebrow}</span>}
        {title && <h2 id={id} className={`text-[28px] leading-tight font-semibold text-balance sm:text-[38px] ${t.title}`}>{title}</h2>}
      </div>
      {aside}
    </div>
  );
}

/** The page's booking button, styled for the band it sits in. */
export function CtaLink({ to, children, size = "lg", className = "" }: { to: string; children: ReactNode; size?: "md" | "lg"; className?: string }) {
  const t = useTone();
  const colours = t.dark ? "bg-marigold text-ink hover:bg-[#f2c25f]" : "bg-primary text-white hover:bg-primary-hover";
  const sizing = size === "lg" ? "min-h-12 px-7 text-lg" : "min-h-11 px-5";
  return (
    <Link to={to} className={`inline-flex items-center justify-center gap-2 rounded-full font-semibold whitespace-nowrap transition-colors duration-150 ${sizing} ${colours} ${className}`}>
      {children}
    </Link>
  );
}

/** Secondary button for the same band (outline). */
export function GhostLink({ href, children }: { href: string; children: ReactNode }) {
  const t = useTone();
  const colours = t.dark ? "border-cream/60 text-cream hover:border-marigold hover:text-marigold" : "border-ink text-ink hover:bg-ink hover:text-cream";
  return (
    <a href={href} className={`inline-flex min-h-12 items-center justify-center rounded-full border-2 px-6 font-semibold whitespace-nowrap transition-colors duration-150 ${colours}`}>
      {children}
    </a>
  );
}

/** Paper card that reads well on every band. */
export const CARD = "rounded-[16px] border-[1.5px] border-sand bg-paper text-ink";
