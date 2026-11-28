import type { CSSProperties } from "react";
import {
  Award, BadgePercent, Clock, Heart, LayoutGrid, Leaf, MapPin, Megaphone, PanelLeft, ShieldCheck, Sparkles, ThumbsUp, Truck, Type, Users,
  Video, Wallet, Wrench, type LucideIcon,
} from "lucide-react";
import type { BlockType, HeaderStyle, HeroLayout, PageBlock, PageSection, SectionKey, ThemeKey, Tone } from "../api/types";

/** Accent colours a business can pick. Each passes WCAG AA for white text and as text on white. */
export const THEMES: Record<ThemeKey, { label: string; accent: string; hover: string; soft: string }> = {
  blue: { label: "নীল", accent: "#1f62c9", hover: "#164b98", soft: "#eaf1fc" },
  navy: { label: "গাঢ় নীল", accent: "#0d3169", hover: "#0a2652", soft: "#e8eef8" },
  teal: { label: "টিল", accent: "#0f766e", hover: "#115e59", soft: "#e6f5f3" },
  green: { label: "সবুজ", accent: "#2f7d1c", hover: "#256316", soft: "#eef7e9" },
  violet: { label: "বেগুনি", accent: "#6d28d9", hover: "#5b21b6", soft: "#f1ebfd" },
  rose: { label: "গোলাপি", accent: "#be123c", hover: "#9f1239", soft: "#fdecef" },
  orange: { label: "কমলা", accent: "#c2410c", hover: "#9a3412", soft: "#fdf0e8" },
  slate: { label: "ধূসর", accent: "#334155", hover: "#1e293b", soft: "#eef1f5" },
};

/** CSS variables that recolour primary buttons, links and accents inside the business page only. */
export const themeStyle = (key: ThemeKey | undefined): CSSProperties => {
  const t = THEMES[key ?? "blue"] ?? THEMES.blue;
  return {
    "--color-primary": t.accent,
    "--color-primary-hover": t.hover,
    "--color-primary-light": t.soft,
  } as CSSProperties;
};

export const HEADER_STYLES: Record<HeaderStyle, { label: string; hint: string }> = {
  cover: { label: "কভার ছবি", hint: "উপরে আপনার কভার ছবি দেখাবে" },
  color: { label: "রঙিন ব্যানার", hint: "ভালো কভার ছবি না থাকলে থিমের রঙে ব্যানার" },
};

export const SECTIONS: Record<SectionKey, { label: string; hideable: boolean }> = {
  notices: { label: "নোটিশ বোর্ড", hideable: true },
  highlights: { label: "কেন আমাদের বেছে নেবেন", hideable: true },
  services: { label: "সেবাসমূহ", hideable: false },
  gallery: { label: "গ্যালারি", hideable: true },
  reviews: { label: "গ্রাহক রিভিউ", hideable: false },
  faqs: { label: "সাধারণ প্রশ্নোত্তর", hideable: true },
  team: { label: "আমাদের টিম", hideable: true },
  about: { label: "পরিচিতি ও কাজের সময়", hideable: false },
};

export const HIGHLIGHT_ICONS: Record<string, { icon: LucideIcon; label: string }> = {
  shield: { icon: ShieldCheck, label: "নিরাপত্তা" },
  clock: { icon: Clock, label: "সময়" },
  award: { icon: Award, label: "পুরস্কার" },
  wallet: { icon: Wallet, label: "মূল্য" },
  users: { icon: Users, label: "টিম" },
  wrench: { icon: Wrench, label: "কারিগরি" },
  sparkles: { icon: Sparkles, label: "মান" },
  heart: { icon: Heart, label: "যত্ন" },
  truck: { icon: Truck, label: "হোম সার্ভিস" },
  "thumbs-up": { icon: ThumbsUp, label: "সন্তুষ্টি" },
  "badge-percent": { icon: BadgePercent, label: "অফার" },
  leaf: { icon: Leaf, label: "পরিবেশবান্ধব" },
};

export const LANGUAGES: Record<string, string> = { bn: "বাংলা", en: "ইংরেজি", hi: "হিন্দি", ar: "আরবি", ur: "উর্দু" };

export const MAX_IMAGE_BYTES = 5 * 1024 * 1024;

// ---------- page builder ----------

/** Band colours a section can use. "auto" (null) alternates cream and paper. */
export const TONES: Record<Tone, { label: string; swatch: string }> = {
  cream: { label: "হালকা", swatch: "#f7f0e1" },
  paper: { label: "সাদা", swatch: "#fdfaf3" },
  sand: { label: "বালু", swatch: "#efe3c8" },
  accent: { label: "থিমের রং", swatch: "var(--color-primary)" },
  dark: { label: "গাঢ় নীল", swatch: "#0b2350" },
};

export const HERO_LAYOUTS: Record<HeroLayout, { label: string; hint: string }> = {
  signboard: { label: "সাইনবোর্ড", hint: "কভার ছবির নিচে রঙিন নামফলক" },
  photo: { label: "পুরো ছবি", hint: "পুরো চওড়া কভার ছবির উপর বড় লেখা" },
  split: { label: "ছবি ও লেখা পাশাপাশি", hint: "একপাশে লেখা ও বাটন, অন্যপাশে ছবি" },
};

export const BLOCK_TYPES: Record<BlockType, { label: string; hint: string; icon: LucideIcon; pro: boolean }> = {
  offer: { label: "অফার", hint: "ছাড় বা বিশেষ অফার, শেষ হওয়ার তারিখসহ", icon: BadgePercent, pro: false },
  map: { label: "ম্যাপ ও ঠিকানা", hint: "গুগল ম্যাপে আপনার ঠিকানা আর আজকের সময়", icon: MapPin, pro: false },
  text: { label: "লেখা", hint: "শিরোনাম আর কয়েক লাইন লেখা", icon: Type, pro: true },
  image_text: { label: "ছবি ও লেখা", hint: "একপাশে ছবি, অন্যপাশে লেখা", icon: PanelLeft, pro: true },
  cards: { label: "কার্ড", hint: "আইকনসহ ৬টি পর্যন্ত ছোট কার্ড", icon: LayoutGrid, pro: true },
  cta: { label: "বুকিংয়ের ব্যানার", hint: "বড় শিরোনাম আর বুকিং বাটন", icon: Megaphone, pro: true },
  video: { label: "ভিডিও", hint: "YouTube ভিডিও", icon: Video, pro: true },
};

export const BLOCK_PREFIX = "block:";
export const blockKey = (id: string) => BLOCK_PREFIX + id;
export const blockIdOf = (key: string) => (key.startsWith(BLOCK_PREFIX) ? key.slice(BLOCK_PREFIX.length) : null);

/** A fresh block with sensible starter text, so it looks right in the preview at once. */
export function newBlock(type: BlockType): PageBlock {
  const id = Math.random().toString(36).slice(2, 10).padEnd(6, "0");
  switch (type) {
    case "offer": return { id, type, title: "বিশেষ অফার", badge: "২০% ছাড়", body: "সীমিত সময়ের জন্য। এখনই বুক করুন।" };
    case "map": return { id, type, title: "যেখানে পাবেন" };
    case "text": return { id, type, title: "আমাদের কথা", body: "আপনার ব্যবসার গল্প, অভিজ্ঞতা বা কাজের ধরন লিখুন।" };
    case "image_text": return { id, type, title: "কাজের ধরন", body: "ছবির পাশে কয়েক লাইন লিখুন।", imageSide: "left" };
    case "cards": return { id, type, title: "আমাদের সুবিধা", cards: [
      { iconKey: "shield", title: "নিরাপদ কাজ", body: null }, { iconKey: "clock", title: "সময়মতো", body: null }, { iconKey: "wallet", title: "ন্যায্য দাম", body: null },
    ] };
    case "cta": return { id, type, title: "আজই বুক করুন", body: "ফোনে দরদাম ছাড়াই অনলাইনে সময় বেছে নিন।" };
    case "video": return { id, type, title: "আমাদের কাজ দেখুন", videoUrl: "" };
  }
}

/** Same rule as the server (PageCatalog.InsertNew): offers go to the top, everything else just before "about". */
export function insertNew(layout: PageSection[], block: PageBlock, all: PageBlock[]): PageSection[] {
  const next = [...layout];
  const entry: PageSection = { key: blockKey(block.id), visible: true, tone: null };
  if (block.type === "offer") {
    const offers = new Set(all.filter((b) => b.type === "offer").map((b) => blockKey(b.id)));
    let at = 0;
    while (at < next.length && offers.has(next[at].key)) at++;
    next.splice(at, 0, entry);
  } else {
    const about = next.findIndex((s) => s.key === "about");
    next.splice(about < 0 ? next.length : about, 0, entry);
  }
  return next;
}

/** The 11-character id from any YouTube link form, or null. */
export function youtubeId(url: string | null | undefined) {
  return url?.match(/(?:youtube\.com\/(?:watch\?(?:[^#]*&)?v=|embed\/|shorts\/|live\/)|youtu\.be\/)([A-Za-z0-9_-]{11})/)?.[1] ?? null;
}

/** An offer runs through its last day in Dhaka. */
export function offerEnded(endsOn: string | null | undefined) {
  if (!endsOn) return false;
  const today = new Date().toLocaleDateString("en-CA", { timeZone: "Asia/Dhaka" });
  return endsOn < today;
}

/** Message the page designer sends to the preview frame. */
export type PageDraft = {
  themeKey: ThemeKey; headerStyle: HeaderStyle; hero: import("../api/types").PageHero; blocks: PageBlock[]; sections: PageSection[];
};
export const DRAFT_MESSAGE = "servicehub:page-draft";
export const PREVIEW_READY = "servicehub:preview-ready";
