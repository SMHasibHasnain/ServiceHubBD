import { useEffect, useMemo, useRef, useState, type ReactNode } from "react";
import { Link } from "react-router";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  ArrowDown, ArrowUp, Check, ChevronDown, ExternalLink, Eye, EyeOff, Lock, Monitor, Plus, Smartphone, Trash2, X,
} from "lucide-react";
import { api } from "../../api/client";
import type { BlockType, HeaderStyle, HeroLayout, PageBlock, PageCard, PageSection, PageSettings, SectionKey, Service, ThemeKey, Tone } from "../../api/types";
import { Button, ErrorBox, useToast } from "../../components/ui";
import { ImageField } from "../../components/ImageUpload";
import { useBusinessPlan } from "../../lib/billing";
import { bn } from "../../lib/format";
import {
  BLOCK_TYPES, DRAFT_MESSAGE, HEADER_STYLES, HERO_LAYOUTS, HIGHLIGHT_ICONS, PREVIEW_READY, SECTIONS, THEMES, TONES,
  blockIdOf, blockKey, insertNew, newBlock, youtubeId, type PageDraft,
} from "../../lib/page";
import { useBiz } from "./Dashboard";

/** Where each built-in section's content is edited. */
const CONTENT_LINKS: Partial<Record<SectionKey, { to: string; label: string }>> = {
  notices: { to: "page/notices", label: "নোটিশ বোর্ডে" },
  highlights: { to: "page/content", label: "প্রশ্নোত্তর ও বিশেষত্বে" },
  faqs: { to: "page/content", label: "প্রশ্নোত্তর ও বিশেষত্বে" },
  gallery: { to: "page/gallery", label: "গ্যালারিতে" },
  team: { to: "page/team", label: "টিমে" },
  services: { to: "services", label: "সেবা পেজে" },
  reviews: { to: "reviews", label: "রিভিউ পেজে" },
  about: { to: "settings/profile", label: "সেটিংসে" },
};

const toDraft = (p: PageSettings): PageDraft => ({
  themeKey: p.themeKey, headerStyle: p.headerStyle, blocks: p.blocks ?? [],
  hero: p.hero ?? { layout: "signboard", headline: null, subheadline: null, ctaLabel: null, showServicesLink: true },
  sections: p.sections.map((s) => ({ key: s.key, visible: s.visible, tone: s.tone ?? null })),
});

/**
 * "পেজ ডিজাইন": the business landing page builder. Look, top section and the order, colour and content of every
 * section on the left; the real page with the unsaved draft on the right (desktop or phone width). One save sends it all.
 */
export function PageBuilder({ page }: { page: PageSettings }) {
  const biz = useBiz()!;
  const qc = useQueryClient();
  const toast = useToast();
  const saved = useMemo(() => toDraft(page), [page]);
  const savedJson = JSON.stringify(saved);
  const [draft, setDraft] = useState<PageDraft>(saved);
  // A save (or a change from another tab) resets the draft to what is stored.
  useEffect(() => setDraft(JSON.parse(savedJson)), [savedJson]);
  const dirty = JSON.stringify(draft) !== savedJson;
  const [open, setOpen] = useState<string | null>(null);
  const [previewing, setPreviewing] = useState(false);

  const plan = useBusinessPlan(biz.id);
  const canBlocks = !plan.data || !!plan.data.limits["page.blocks"];
  const canReorder = !plan.data || !!plan.data.limits["page.layout"];
  const services = useQuery({
    queryKey: ["business", biz.id, "services"],
    queryFn: () => api.get<Service[]>(`/api/businesses/${biz.id}/services`),
  });
  const activeServices = (services.data ?? []).filter((s) => s.status === "active");

  const save = useMutation({
    mutationFn: () => api.put(`/api/businesses/${biz.id}/page/design`, draft),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ["business", biz.id, "page"] });
      qc.invalidateQueries({ queryKey: ["public", "business", biz.slug] });
      toast("পেজ ডিজাইন সংরক্ষিত হয়েছে।");
    },
  });

  useEffect(() => {
    if (!dirty) return;
    const warn = (e: BeforeUnloadEvent) => e.preventDefault();
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [dirty]);

  const set = (patch: Partial<PageDraft>) => setDraft((d) => ({ ...d, ...patch }));
  const setBlock = (id: string, patch: Partial<PageBlock>) =>
    setDraft((d) => ({ ...d, blocks: d.blocks.map((x) => (x.id === id ? { ...x, ...patch } : x)) }));
  const setSection = (key: string, patch: Partial<PageSection>) =>
    setDraft((d) => ({ ...d, sections: d.sections.map((s) => (s.key === key ? { ...s, ...patch } : s)) }));
  const move = (i: number, by: number) => setDraft((d) => {
    const next = [...d.sections];
    [next[i], next[i + by]] = [next[i + by], next[i]];
    return { ...d, sections: next };
  });
  const add = (type: BlockType) => {
    const block = newBlock(type);
    setDraft((d) => {
      const blocks = [...d.blocks, block];
      return { ...d, blocks, sections: insertNew(d.sections, block, blocks) };
    });
    setOpen(blockKey(block.id));
  };
  const remove = (id: string) => {
    setDraft((d) => ({ ...d, blocks: d.blocks.filter((x) => x.id !== id), sections: d.sections.filter((s) => s.key !== blockKey(id)) }));
    setOpen(null);
  };

  return (
    <div className="grid items-start gap-5 xl:grid-cols-[minmax(0,460px)_minmax(0,1fr)]">
      <div className="flex min-w-0 flex-col gap-4">
        <Panel title="রং" open={open === "style"} onToggle={() => setOpen(open === "style" ? null : "style")}
          summary={<span className="flex items-center gap-2"><span className="size-4 rounded-full" style={{ background: THEMES[draft.themeKey].accent }} />{THEMES[draft.themeKey].label}</span>}>
          <div role="radiogroup" aria-label="থিমের রং" className="grid grid-cols-4 gap-2">
            {(Object.keys(THEMES) as ThemeKey[]).map((k) => (
              <button key={k} role="radio" aria-checked={draft.themeKey === k} onClick={() => set({ themeKey: k })}
                className={`flex flex-col items-center gap-1.5 rounded-md border p-2 text-xs font-medium ${draft.themeKey === k ? "border-ink ring-2 ring-ink/10" : "border-line hover:border-zinc-400"}`}>
                <span className="flex size-8 items-center justify-center rounded-full text-white" style={{ background: THEMES[k].accent }}>{draft.themeKey === k && <Check className="size-4" aria-hidden />}</span>
                {THEMES[k].label}
              </button>
            ))}
          </div>
          <p className="text-sm text-subtle">বাটন, শিরোনাম আর “থিমের রং” সেকশনে এই রং দেখাবে।</p>
        </Panel>

        <Panel title="উপরের অংশ" open={open === "hero"} onToggle={() => setOpen(open === "hero" ? null : "hero")}
          summary={HERO_LAYOUTS[draft.hero.layout].label}>
          <HeroEditor draft={draft} set={set} businessId={biz.id} />
        </Panel>

        <section className="card flex flex-col gap-3 p-4 sm:p-5">
          <div className="flex flex-wrap items-center gap-2">
            <h2 className="mr-auto text-base font-semibold">সেকশন</h2>
            {!canReorder && <UpgradeLink>ক্রম বদলাতে প্রো প্ল্যান</UpgradeLink>}
          </div>
          <p className="-mt-1 text-sm text-muted">ক্রম, রং আর দেখানো-লুকানো ঠিক করুন। খালি সেকশন পেজে এমনিতেই দেখায় না।</p>
          <ol className="flex flex-col gap-2">
            {draft.sections.map((s, i) => {
              const id = blockIdOf(s.key);
              const block = id ? draft.blocks.find((x) => x.id === id) : undefined;
              if (id && !block) return null;
              return (
                <SectionRow key={s.key} index={i} count={draft.sections.length} section={s} block={block}
                  open={open === s.key} onToggle={() => setOpen(open === s.key ? null : s.key)}
                  canReorder={canReorder} onMove={(by) => move(i, by)} onChange={(p) => setSection(s.key, p)}>
                  {block ? (
                    <BlockEditor block={block} locked={BLOCK_TYPES[block.type].pro && !canBlocks} businessId={biz.id} services={activeServices}
                      onChange={(p) => setBlock(block.id, p)} onRemove={() => remove(block.id)} />
                  ) : CONTENT_LINKS[s.key as SectionKey] && (
                    <p className="text-sm text-muted">
                      লেখা ও ছবি বদলাতে <Link to={`/w/${biz.id}/${CONTENT_LINKS[s.key as SectionKey]!.to}`} className="font-medium text-primary hover:underline">{CONTENT_LINKS[s.key as SectionKey]!.label}</Link> যান।
                    </p>
                  )}
                </SectionRow>
              );
            })}
          </ol>
          <AddBlock blocks={draft.blocks} canBlocks={canBlocks} onAdd={add} />
        </section>

        <div className="sticky bottom-3 z-10 flex flex-wrap items-center gap-2 rounded-lg border border-line bg-surface p-3 shadow-pop">
          <span className={`mr-auto text-sm ${dirty ? "font-semibold text-amber-800" : "text-subtle"}`}>{dirty ? "সংরক্ষণ করা হয়নি" : "সব পরিবর্তন সংরক্ষিত"}</span>
          <Button variant="outline" className="xl:hidden" onClick={() => setPreviewing(true)}><Eye className="size-4" aria-hidden />প্রিভিউ</Button>
          {dirty && <Button variant="ghost" onClick={() => setDraft(JSON.parse(savedJson))}>বাতিল</Button>}
          <Button loading={save.isPending} disabled={!dirty} onClick={() => save.mutate()}>সংরক্ষণ করুন</Button>
          {save.error && <div className="w-full"><ErrorBox error={save.error} /></div>}
        </div>
      </div>

      <div className="hidden xl:sticky xl:top-20 xl:block xl:h-[calc(100dvh-6rem)]">
        <LivePreview businessId={biz.id} draft={draft} focus={open} />
      </div>

      {previewing && (
        <div role="dialog" aria-modal="true" aria-label="লাইভ প্রিভিউ" className="fixed inset-0 z-50 flex flex-col bg-zinc-800 p-2">
          <div className="mb-2 flex justify-end"><Button size="sm" variant="secondary" onClick={() => setPreviewing(false)}><X className="size-4" aria-hidden />বন্ধ করুন</Button></div>
          <div className="min-h-0 flex-1"><LivePreview businessId={biz.id} draft={draft} focus={open} initialDevice="mobile" /></div>
        </div>
      )}
    </div>
  );
}

function UpgradeLink({ children }: { children: ReactNode }) {
  const biz = useBiz()!;
  return (
    <Link to={`/w/${biz.id}/billing`} className="inline-flex items-center gap-1 text-sm font-medium text-amber-800 hover:underline">
      <Lock className="size-3.5" aria-hidden />{children}
    </Link>
  );
}

function Panel({ title, summary, open, onToggle, children }: { title: string; summary: ReactNode; open: boolean; onToggle: () => void; children: ReactNode }) {
  return (
    <section className="card overflow-hidden">
      <button onClick={onToggle} aria-expanded={open} className="flex min-h-14 w-full items-center gap-3 px-4 text-left hover:bg-zinc-50 sm:px-5">
        <span className="font-semibold">{title}</span>
        <span className="mr-auto truncate text-sm text-muted">{summary}</span>
        <ChevronDown className={`size-4 shrink-0 transition-transform ${open ? "rotate-180" : ""}`} aria-hidden />
      </button>
      {open && <div className="flex flex-col gap-4 border-t border-line p-4 sm:p-5">{children}</div>}
    </section>
  );
}

// ---------- top section ----------

function HeroEditor({ draft, set, businessId }: { draft: PageDraft; set: (p: Partial<PageDraft>) => void; businessId: string }) {
  const hero = draft.hero;
  const setHero = (p: Partial<PageDraft["hero"]>) => set({ hero: { ...hero, ...p } });
  return (
    <>
      <div role="radiogroup" aria-label="উপরের অংশের ধরন" className="grid grid-cols-3 gap-2">
        {(Object.keys(HERO_LAYOUTS) as HeroLayout[]).map((k) => (
          <button key={k} role="radio" aria-checked={hero.layout === k} onClick={() => setHero({ layout: k })}
            className={`flex flex-col gap-2 rounded-md border p-2 text-left ${hero.layout === k ? "border-ink ring-2 ring-ink/10" : "border-line hover:border-zinc-400"}`}>
            <HeroThumb layout={k} />
            <span className="text-sm leading-tight font-medium">{HERO_LAYOUTS[k].label}</span>
          </button>
        ))}
      </div>
      <p className="-mt-2 text-sm text-subtle">{HERO_LAYOUTS[hero.layout].hint}</p>
      <div className="flex flex-col gap-1.5">
        <span className="text-sm font-medium">পটভূমি</span>
        <div role="radiogroup" aria-label="পটভূমি" className="flex gap-2">
          {(Object.keys(HEADER_STYLES) as HeaderStyle[]).map((k) => (
            <button key={k} role="radio" aria-checked={draft.headerStyle === k} onClick={() => set({ headerStyle: k })}
              className={`min-h-10 flex-1 rounded-md border px-3 text-sm font-medium ${draft.headerStyle === k ? "border-ink bg-zinc-50 ring-2 ring-ink/10" : "border-line hover:border-zinc-400"}`}>
              {HEADER_STYLES[k].label}
            </button>
          ))}
        </div>
        <p className="text-sm text-subtle">
          কভার ছবি ও লোগো বদলাতে <Link to={`/w/${businessId}/settings/profile`} className="font-medium text-primary hover:underline">সেটিংসে</Link> যান।
        </p>
      </div>
      <Field label="বড় শিরোনাম" hint="খালি রাখলে ব্যবসার নাম দেখাবে" value={hero.headline} max={90} onChange={(v) => setHero({ headline: v })}
        placeholder="যেমন: শীতের আগেই এসি তৈরি রাখুন" />
      <Field label="ছোট বিবরণ" hint="খালি রাখলে ট্যাগলাইন দেখাবে" value={hero.subheadline} max={240} multiline onChange={(v) => setHero({ subheadline: v })}
        placeholder="যেমন: এক দিনেই সার্ভিসিং, ৩০ দিনের ওয়ারেন্টি" />
      <Field label="বুকিং বাটনের লেখা" value={hero.ctaLabel} max={30} onChange={(v) => setHero({ ctaLabel: v })} placeholder="অ্যাপয়েন্টমেন্ট বুক করুন" />
      <label className="flex min-h-11 items-center gap-2.5 text-[15px]">
        <input type="checkbox" className="size-5 accent-primary" checked={hero.showServicesLink} onChange={(e) => setHero({ showServicesLink: e.target.checked })} />
        “সেবা ও দাম দেখুন” বাটনও দেখান
      </label>
    </>
  );
}

/** Tiny drawing of each top-section layout. */
function HeroThumb({ layout }: { layout: HeroLayout }) {
  const line = (w: string, c = "bg-zinc-300") => <span className={`block h-1.5 rounded-full ${w} ${c}`} />;
  if (layout === "photo") return (
    <span aria-hidden className="flex h-16 flex-col justify-end gap-1 rounded bg-zinc-500 p-2">{line("w-3/4", "bg-white")}{line("w-1/2", "bg-white/70")}<span className="mt-0.5 block h-2 w-8 rounded-full bg-primary" /></span>
  );
  if (layout === "split") return (
    <span aria-hidden className="grid h-16 grid-cols-2 gap-1.5 rounded bg-zinc-100 p-2">
      <span className="flex flex-col justify-center gap-1">{line("w-full", "bg-zinc-400")}{line("w-2/3")}<span className="block h-2 w-6 rounded-full bg-primary" /></span>
      <span className="rounded-sm bg-zinc-400" />
    </span>
  );
  return (
    <span aria-hidden className="flex h-16 flex-col gap-1 rounded bg-zinc-100 p-1.5">
      <span className="h-5 rounded-sm bg-zinc-300" />
      <span className="-mt-2 mx-1 flex flex-1 items-center gap-1 rounded-sm bg-brand-navy px-1.5"><span className="size-3 rounded-full bg-cream" />{line("w-1/2", "bg-cream/80")}</span>
    </span>
  );
}

// ---------- sections ----------

function SectionRow({ index, count, section, block, open, onToggle, canReorder, onMove, onChange, children }: {
  index: number; count: number; section: PageSection; block?: PageBlock; open: boolean; onToggle: () => void;
  canReorder: boolean; onMove: (by: number) => void; onChange: (p: Partial<PageSection>) => void; children: ReactNode;
}) {
  const builtIn = SECTIONS[section.key as SectionKey];
  const meta = block ? BLOCK_TYPES[block.type] : null;
  const Icon = meta?.icon;
  const label = meta ? meta.label : builtIn?.label ?? section.key;
  const sub = block ? (block.title || block.badge || "") : "";
  const hideable = !!block || !!builtIn?.hideable;
  return (
    <li className={`rounded-md border ${open ? "border-ink" : "border-line"} ${section.visible ? "bg-surface" : "bg-zinc-50"}`}>
      <div className="flex min-h-13 items-center gap-0.5 pr-1">
        <button onClick={onToggle} aria-expanded={open} className={`flex min-h-13 min-w-0 flex-1 items-center gap-2.5 px-3 text-left ${section.visible ? "" : "text-subtle"}`}>
          <span className="flex size-8 shrink-0 items-center justify-center rounded-md text-xs font-semibold" style={{ background: section.tone ? TONES[section.tone].swatch : "var(--color-zinc-100)", color: section.tone === "accent" || section.tone === "dark" ? "white" : undefined }}>
            {Icon ? <Icon className="size-4" aria-hidden /> : bn(index + 1)}
          </span>
          <span className="min-w-0">
            <span className="block truncate font-medium">{label}{meta?.pro && <span className="ml-1.5 rounded bg-amber-100 px-1.5 py-0.5 align-middle text-[11px] font-semibold text-amber-900">প্রো</span>}</span>
            {sub && <span className="block truncate text-xs text-subtle">{sub}</span>}
          </span>
        </button>
        {hideable
          ? <IconButton label={section.visible ? `${label} লুকান` : `${label} দেখান`} onClick={() => onChange({ visible: !section.visible })}>{section.visible ? <Eye className="size-4" /> : <EyeOff className="size-4" />}</IconButton>
          : <span className="px-1 text-[11px] text-subtle">সবসময়</span>}
        <IconButton label={`${label} উপরে নিন`} disabled={!canReorder || index === 0} onClick={() => onMove(-1)}><ArrowUp className="size-4" /></IconButton>
        <IconButton label={`${label} নিচে নিন`} disabled={!canReorder || index === count - 1} onClick={() => onMove(1)}><ArrowDown className="size-4" /></IconButton>
      </div>
      {open && (
        <div className="flex flex-col gap-4 border-t border-line p-4">
          <ToneField value={section.tone ?? null} onChange={(tone) => onChange({ tone })} />
          {children}
        </div>
      )}
    </li>
  );
}

function IconButton({ label, onClick, disabled, children }: { label: string; onClick: () => void; disabled?: boolean; children: ReactNode }) {
  return (
    <button type="button" onClick={onClick} disabled={disabled} aria-label={label} title={label}
      className="flex size-9 shrink-0 items-center justify-center rounded-md text-zinc-600 hover:bg-zinc-100 hover:text-ink disabled:pointer-events-none disabled:opacity-30">
      {children}
    </button>
  );
}

function ToneField({ value, onChange }: { value: Tone | null; onChange: (t: Tone | null) => void }) {
  const options: [Tone | null, string, string][] = [[null, "অটো", "linear-gradient(135deg,#f7f0e1 50%,#fdfaf3 50%)"],
    ...(Object.keys(TONES) as Tone[]).map((k): [Tone, string, string] => [k, TONES[k].label, TONES[k].swatch])];
  return (
    <div className="flex flex-col gap-1.5">
      <span className="text-sm font-medium">পটভূমির রং</span>
      <div role="radiogroup" aria-label="পটভূমির রং" className="flex flex-wrap gap-1.5">
        {options.map(([k, label, swatch]) => (
          <button key={label} role="radio" aria-checked={value === k} onClick={() => onChange(k)}
            className={`flex min-h-9 items-center gap-1.5 rounded-full border px-2.5 text-sm ${value === k ? "border-ink ring-2 ring-ink/10" : "border-line hover:border-zinc-400"}`}>
            <span className="size-4 rounded-full border border-black/10" style={{ background: swatch }} />{label}
          </button>
        ))}
      </div>
    </div>
  );
}

function AddBlock({ blocks, canBlocks, onAdd }: { blocks: PageBlock[]; canBlocks: boolean; onAdd: (t: BlockType) => void }) {
  const [open, setOpen] = useState(false);
  const full = blocks.length >= 15;
  const why = (t: BlockType) =>
    full ? "সর্বোচ্চ ১৫টি" : t === "map" && blocks.some((b) => b.type === "map") ? "একটিই রাখা যায়"
      : t === "offer" && blocks.filter((b) => b.type === "offer").length >= 3 ? "সর্বোচ্চ ৩টি"
        : BLOCK_TYPES[t].pro && !canBlocks ? "প্রো প্ল্যানে" : null;
  if (!open) return <Button variant="outline" className="w-full" onClick={() => setOpen(true)}><Plus className="size-4" aria-hidden />নতুন সেকশন যোগ করুন</Button>;
  return (
    <div className="flex flex-col gap-2 rounded-md border border-dashed border-zinc-300 p-3">
      <div className="flex items-center"><span className="mr-auto text-sm font-semibold">কোন ধরনের সেকশন?</span>
        <IconButton label="বন্ধ করুন" onClick={() => setOpen(false)}><X className="size-4" /></IconButton></div>
      <div className="grid gap-2 sm:grid-cols-2">
        {(Object.keys(BLOCK_TYPES) as BlockType[]).map((t) => {
          const m = BLOCK_TYPES[t];
          const reason = why(t);
          return (
            <button key={t} disabled={!!reason} onClick={() => { onAdd(t); setOpen(false); }}
              className="flex items-start gap-2.5 rounded-md border border-line p-2.5 text-left hover:border-ink disabled:cursor-not-allowed disabled:opacity-55 disabled:hover:border-line">
              <m.icon className="mt-0.5 size-5 shrink-0 text-primary" aria-hidden />
              <span className="min-w-0">
                <span className="block font-medium">{m.label}</span>
                <span className="block text-xs text-subtle">{reason ? <span className="inline-flex items-center gap-1 font-medium text-amber-800">{reason.includes("প্রো") && <Lock className="size-3" aria-hidden />}{reason}</span> : m.hint}</span>
              </span>
            </button>
          );
        })}
      </div>
    </div>
  );
}

// ---------- block forms ----------

function BlockEditor({ block, locked, businessId, services, onChange, onRemove }: {
  block: PageBlock; locked: boolean; businessId: string; services: Service[]; onChange: (p: Partial<PageBlock>) => void; onRemove: () => void;
}) {
  const t = block.type;
  const f = (key: keyof PageBlock, label: string, max: number, extra: { multiline?: boolean; placeholder?: string; hint?: string } = {}) => (
    <Field label={label} value={(block[key] as string | null | undefined) ?? null} max={max} onChange={(v) => onChange({ [key]: v })} {...extra} />
  );
  return (
    <>
      {locked && <p className="flex items-center gap-1.5 rounded-md bg-amber-50 px-3 py-2 text-sm text-amber-900"><Lock className="size-4 shrink-0" aria-hidden />এই সেকশন বদলাতে প্রো প্ল্যান লাগবে। লুকাতে বা মুছতে পারবেন।</p>}
      <fieldset disabled={locked} className="flex flex-col gap-4 disabled:opacity-60">
        {t === "offer" && <>
          {f("badge", "ব্যাজ", 20, { placeholder: "যেমন: ২০% ছাড়" })}
          {f("title", "শিরোনাম", 100)}
          {f("body", "বিস্তারিত", 1200, { multiline: true })}
          <label className="label">শেষ তারিখ <span className="text-sm font-normal text-subtle">(ঐচ্ছিক — পরদিন থেকে নিজে লুকিয়ে যাবে)</span>
            <input type="date" className="input" value={block.endsOn ?? ""} onChange={(e) => onChange({ endsOn: e.target.value || null })} />
          </label>
          {f("buttonLabel", "বাটনের লেখা", 30, { placeholder: "অফারটি নিন" })}
          <ServiceSelect value={block.serviceId ?? null} services={services} onChange={(serviceId) => onChange({ serviceId })} />
          <ImageField businessId={businessId} label="ছবি (ঐচ্ছিক)" value={block.imageUrl ?? null} onChange={(imageUrl) => onChange({ imageUrl })} shape="wide" />
        </>}
        {t === "map" && <>
          {f("title", "শিরোনাম", 100, { placeholder: "যেখানে পাবেন" })}
          {f("buttonLabel", "বাটনের লেখা", 30, { placeholder: "অ্যাপয়েন্টমেন্ট বুক করুন" })}
          <p className="text-sm text-subtle">ঠিকানা, ম্যাপের অবস্থান আর সেবা এলাকা আসে সেটিংস থেকে। ফোন নম্বর দেখানো হয় না, বুকিং প্ল্যাটফর্মেই হয়।</p>
        </>}
        {t === "text" && <>
          {f("eyebrow", "ছোট শিরোনাম", 40, { hint: "শিরোনামের উপরে রঙিন লেখা" })}
          {f("title", "শিরোনাম", 100)}
          {f("body", "লেখা", 1200, { multiline: true })}
        </>}
        {t === "image_text" && <>
          <ImageField businessId={businessId} label="ছবি" value={block.imageUrl ?? null} onChange={(imageUrl) => onChange({ imageUrl })} shape="wide" />
          <div className="flex flex-col gap-1.5"><span className="text-sm font-medium">ছবি কোন পাশে</span>
            <div className="flex gap-2">
              {(["left", "right"] as const).map((side) => (
                <button key={side} type="button" onClick={() => onChange({ imageSide: side })} aria-pressed={(block.imageSide ?? "left") === side}
                  className={`min-h-10 flex-1 rounded-md border text-sm font-medium ${(block.imageSide ?? "left") === side ? "border-ink bg-zinc-50 ring-2 ring-ink/10" : "border-line"}`}>
                  {side === "left" ? "বাঁ পাশে" : "ডান পাশে"}
                </button>
              ))}
            </div>
          </div>
          {f("eyebrow", "ছোট শিরোনাম", 40)}
          {f("title", "শিরোনাম", 100)}
          {f("body", "লেখা", 1200, { multiline: true })}
          {f("buttonLabel", "বাটনের লেখা (ঐচ্ছিক)", 30, { hint: "দিলে বুকিং বাটন দেখাবে" })}
          {block.buttonLabel && <ServiceSelect value={block.serviceId ?? null} services={services} onChange={(serviceId) => onChange({ serviceId })} />}
        </>}
        {t === "cards" && <>
          {f("eyebrow", "ছোট শিরোনাম", 40)}
          {f("title", "শিরোনাম", 100)}
          <CardsEditor cards={block.cards ?? []} onChange={(cards) => onChange({ cards })} />
        </>}
        {t === "cta" && <>
          {f("eyebrow", "ছোট শিরোনাম", 40)}
          {f("title", "শিরোনাম", 100)}
          {f("body", "লেখা", 1200, { multiline: true })}
          {f("buttonLabel", "বাটনের লেখা", 30, { placeholder: "এখনই বুক করুন" })}
          <ServiceSelect value={block.serviceId ?? null} services={services} onChange={(serviceId) => onChange({ serviceId })} />
        </>}
        {t === "video" && <>
          {f("title", "শিরোনাম", 100)}
          <Field label="YouTube লিংক" value={block.videoUrl ?? null} max={300} onChange={(videoUrl) => onChange({ videoUrl })}
            placeholder="https://youtu.be/..." hint={block.videoUrl && !youtubeId(block.videoUrl) ? "এটি YouTube ভিডিওর লিংক মনে হচ্ছে না" : "YouTube-এ ভিডিও খুলে “Share” থেকে লিংক কপি করুন"} />
          {f("body", "ভিডিওর নিচে লেখা (ঐচ্ছিক)", 1200, { multiline: true })}
        </>}
      </fieldset>
      <p className="text-sm text-subtle">লেখায় ফোন নম্বর দেওয়া যাবে না। সব বাটন প্ল্যাটফর্মের বুকিংয়ে যায়।</p>
      <div><Button variant="ghost" size="sm" className="text-red-700" onClick={onRemove}><Trash2 className="size-4" aria-hidden />সেকশনটি মুছুন</Button></div>
    </>
  );
}

function Field({ label, value, onChange, max, multiline, placeholder, hint }: {
  label: string; value: string | null; onChange: (v: string | null) => void; max: number; multiline?: boolean; placeholder?: string; hint?: string;
}) {
  const v = value ?? "";
  const change = (s: string) => onChange(s === "" ? null : s);
  return (
    <label className="label">
      {label}
      {multiline
        ? <textarea className="input" rows={4} maxLength={max} value={v} placeholder={placeholder} onChange={(e) => change(e.target.value)} />
        : <input className="input" maxLength={max} value={v} placeholder={placeholder} onChange={(e) => change(e.target.value)} />}
      {(hint || v.length > max * 0.8) && (
        <span className="flex justify-between gap-2 text-xs font-normal text-subtle"><span>{hint}</span>{v.length > max * 0.8 && <span>{bn(v.length)} / {bn(max)}</span>}</span>
      )}
    </label>
  );
}

function ServiceSelect({ value, services, onChange }: { value: string | null; services: Service[]; onChange: (id: string | null) => void }) {
  return (
    <label className="label">বাটন চাপলে কোন সেবার বুকিং খুলবে
      <select className="input" value={value ?? ""} onChange={(e) => onChange(e.target.value || null)}>
        <option value="">প্রথম সেবা (ঠিক করা নেই)</option>
        {services.map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}
      </select>
    </label>
  );
}

function CardsEditor({ cards, onChange }: { cards: PageCard[]; onChange: (c: PageCard[]) => void }) {
  const setCard = (i: number, p: Partial<PageCard>) => onChange(cards.map((c, j) => (j === i ? { ...c, ...p } : c)));
  return (
    <div className="flex flex-col gap-2">
      <span className="text-sm font-medium">কার্ড ({bn(cards.length)} / ৬)</span>
      {cards.map((c, i) => (
        <div key={i} className="flex flex-col gap-2 rounded-md border border-line bg-zinc-50 p-3">
          <div className="flex gap-2">
            <select className="input w-32 shrink-0" aria-label="আইকন" value={c.iconKey} onChange={(e) => setCard(i, { iconKey: e.target.value })}>
              {Object.entries(HIGHLIGHT_ICONS).map(([k, v]) => <option key={k} value={k}>{v.label}</option>)}
            </select>
            <input className="input min-w-0 flex-1" aria-label="কার্ডের শিরোনাম" maxLength={60} value={c.title} placeholder="শিরোনাম" onChange={(e) => setCard(i, { title: e.target.value })} />
            <IconButton label="কার্ড মুছুন" disabled={cards.length === 1} onClick={() => onChange(cards.filter((_, j) => j !== i))}><Trash2 className="size-4" /></IconButton>
          </div>
          <input className="input" aria-label="কার্ডের লেখা" maxLength={200} value={c.body ?? ""} placeholder="এক লাইনের বিবরণ (ঐচ্ছিক)" onChange={(e) => setCard(i, { body: e.target.value || null })} />
        </div>
      ))}
      {cards.length < 6 && <Button variant="ghost" size="sm" onClick={() => onChange([...cards, { iconKey: "sparkles", title: "", body: null }])}><Plus className="size-4" aria-hidden />কার্ড যোগ করুন</Button>}
    </div>
  );
}

// ---------- live preview ----------

/**
 * The real public page (the members-only preview route) in a frame, fed the draft over postMessage. The desktop view
 * renders at 1280px and is scaled down to fit, so breakpoints behave exactly as on a real screen.
 */
function LivePreview({ businessId, draft, focus, initialDevice = "desktop" }: { businessId: string; draft: PageDraft; focus: string | null; initialDevice?: "desktop" | "mobile" }) {
  const frame = useRef<HTMLIFrameElement>(null);
  const box = useRef<HTMLDivElement>(null);
  const [device, setDevice] = useState(initialDevice);
  const [size, setSize] = useState({ w: 800, h: 600 });
  const [ready, setReady] = useState(0);

  useEffect(() => {
    const el = box.current!;
    const ro = new ResizeObserver(([e]) => setSize({ w: e.contentRect.width, h: e.contentRect.height }));
    ro.observe(el);
    return () => ro.disconnect();
  }, []);
  useEffect(() => {
    const onMessage = (e: MessageEvent) => {
      if (e.origin === window.location.origin && e.source === frame.current?.contentWindow && e.data?.type === PREVIEW_READY) setReady((n) => n + 1);
    };
    window.addEventListener("message", onMessage);
    return () => window.removeEventListener("message", onMessage);
  }, []);
  useEffect(() => {
    if (ready) frame.current?.contentWindow?.postMessage({ type: DRAFT_MESSAGE, draft, focus }, window.location.origin);
  }, [ready, draft, focus]);

  const frameW = device === "desktop" ? 1280 : 390;
  const scale = Math.min(1, size.w / frameW);
  return (
    <div className="flex h-full flex-col overflow-hidden rounded-lg border border-line bg-zinc-200">
      <div className="flex items-center gap-2 border-b border-line bg-surface px-3 py-2">
        <span className="mr-auto text-sm font-semibold">লাইভ প্রিভিউ</span>
        <div role="radiogroup" aria-label="ডিভাইস" className="flex rounded-md border border-line p-0.5">
          {([["desktop", Monitor, "ডেস্কটপ"], ["mobile", Smartphone, "মোবাইল"]] as const).map(([k, Icon, label]) => (
            <button key={k} role="radio" aria-checked={device === k} onClick={() => setDevice(k)} aria-label={label} title={label}
              className={`flex size-8 items-center justify-center rounded ${device === k ? "bg-ink text-white" : "text-zinc-600 hover:bg-zinc-100"}`}><Icon className="size-4" aria-hidden /></button>
          ))}
        </div>
        <a href={`/preview/${businessId}`} target="_blank" rel="noopener" className="flex size-9 items-center justify-center rounded-md text-zinc-600 hover:bg-zinc-100" aria-label="সংরক্ষিত পেজ নতুন ট্যাবে" title="সংরক্ষিত পেজ নতুন ট্যাবে"><ExternalLink className="size-4" aria-hidden /></a>
      </div>
      <div ref={box} className="min-h-0 flex-1 overflow-hidden">
        <div className="mx-auto h-full overflow-hidden bg-cream" style={{ width: frameW * scale }}>
          <iframe ref={frame} src={`/preview/${businessId}`} title="পেজের লাইভ প্রিভিউ"
            style={{ width: frameW, height: size.h / scale, transform: `scale(${scale})`, transformOrigin: "top left" }} className="block border-0" />
        </div>
      </div>
    </div>
  );
}
