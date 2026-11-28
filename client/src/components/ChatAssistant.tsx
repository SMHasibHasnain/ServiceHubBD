import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link, useLocation } from "react-router";
import { useMutation } from "@tanstack/react-query";
import { ArrowRight, Copy, MessageCircle, RotateCcw, Send, Star, X } from "lucide-react";
import { api, ApiError } from "../api/client";
import type { BookingStatus, BusinessCard, Guid } from "../api/types";
import { BOOKING_STATUS, bn, dateTime, taka } from "../lib/format";
import { useAiEnabled } from "./AiDraft";
import { Badge } from "./ui";

interface ChatBooking { number: string; serviceName: string; businessName: string; businessSlug: string; startAt: string; status: BookingStatus }
interface ChatReply {
  reply: string;
  kind: "search" | "help" | "bookings" | "notice" | "insight" | "link";
  businesses?: BusinessCard[] | null;
  searchUrl?: string | null;
  bookings?: ChatBooking[] | null;
  notice?: { title: string; body: string } | null;
  linkUrl?: string | null;
  linkLabel?: string | null;
}
type Message = { role: "user"; content: string } | { role: "assistant"; content: string; data?: ChatReply; error?: boolean };

const SUGGESTIONS = {
  customer: ["ধানমন্ডিতে বাসায় এসে সেলুন সেবা দেয় কে?", "How do I reschedule a booking?", "amar booking er ki obostha?"],
  business: ["ঈদের অফারের একটা নোটিশ লিখে দাও", "এই মাসে বুকিং কেমন গেল?", "How do I add a team member?"],
};

/** Read and write this tab's chat (sessionStorage: gone when the tab closes; nothing is stored on the server). */
function useTabChat(key: string) {
  const [messages, setMessages] = useState<Message[]>(() => {
    try { return JSON.parse(sessionStorage.getItem(key) ?? "[]") as Message[]; } catch { return []; }
  });
  useEffect(() => {
    try { setMessages(JSON.parse(sessionStorage.getItem(key) ?? "[]") as Message[]); } catch { setMessages([]); }
  }, [key]);
  useEffect(() => {
    try { sessionStorage.setItem(key, JSON.stringify(messages.slice(-30))); } catch { /* private mode: keep it in memory */ }
  }, [key, messages]);
  return [messages, setMessages] as const;
}

/**
 * Floating chat assistant. It understands Bangla, English and Banglish; businesses and bookings it shows come from
 * our own data, never from the AI. Inside a business workspace (`businessId`) it can also draft notices and
 * summarise performance for members allowed to. Hidden while AI is switched off and inside the owner's preview.
 */
export function ChatAssistant({ businessId }: { businessId?: Guid }) {
  const enabled = useAiEnabled();
  const { pathname } = useLocation();
  const [open, setOpen] = useState(false);
  const [text, setText] = useState("");
  const [messages, setMessages] = useTabChat(`shb.chat:${businessId ?? "me"}`);
  const listRef = useRef<HTMLDivElement>(null);
  const inputRef = useRef<HTMLTextAreaElement>(null);

  const send = useMutation({
    mutationFn: (history: Message[]) => api.post<ChatReply>("/api/ai/chat", {
      messages: history.slice(-8).map((m) => ({ role: m.role, content: m.content.slice(0, 600) })),
      businessId,
    }),
    onSuccess: (data) => setMessages((m) => [...m, { role: "assistant", content: data.reply, data }]),
    onError: (e) => setMessages((m) => [...m, {
      role: "assistant", error: true,
      content: e instanceof ApiError ? e.message : "এখন উত্তর দিতে পারছি না। একটু পরে আবার চেষ্টা করুন।",
    }]),
  });

  useEffect(() => { listRef.current?.scrollTo({ top: listRef.current.scrollHeight }); }, [messages, send.isPending, open]);
  useEffect(() => { if (open) inputRef.current?.focus(); }, [open]);
  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => { if (e.key === "Escape") setOpen(false); };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [open]);

  if (!enabled || pathname.startsWith("/preview")) return null;

  const ask = (content: string) => {
    const q = content.trim();
    if (!q || send.isPending) return;
    // Failed answers are not sent back as history.
    const next = [...messages.filter((m) => !(m.role === "assistant" && m.error)), { role: "user" as const, content: q }];
    setMessages((m) => [...m, { role: "user", content: q }]);
    setText("");
    send.mutate(next);
  };
  const submit = (e: FormEvent) => { e.preventDefault(); ask(text); };

  return (
    <>
      {!open && (
        <button onClick={() => setOpen(true)} aria-label="সহায়ক খুলুন"
          // Painted-sign style: navy disc, marigold ring, hard offset shadow. Icon only on phones so it covers less.
          className="group fixed right-4 bottom-24 z-40 flex size-[52px] items-center justify-center gap-2 rounded-full border-[2.5px] border-marigold bg-brand-navy text-cream shadow-[3px_3px_0_var(--color-night)] transition-[transform,box-shadow] duration-150 hover:-translate-y-0.5 hover:shadow-[3px_5px_0_var(--color-night)] active:translate-x-0.5 active:translate-y-0.5 active:shadow-[1px_1px_0_var(--color-night)] sm:h-12 sm:w-auto sm:pr-5 sm:pl-3.5 md:right-6 md:bottom-6">
          <MessageCircle className="size-[22px] text-marigold sm:size-5" strokeWidth={2.25} aria-hidden />
          <span className="hidden font-display text-[17px] leading-none font-semibold sm:inline">সহায়ক</span>
        </button>
      )}
      {open && (
        <section role="dialog" aria-label="ServiceHub সহায়ক"
          className="fixed inset-0 z-50 flex flex-col bg-cream md:inset-auto md:bottom-6 md:right-6 md:h-[600px] md:max-h-[calc(100dvh-3rem)] md:w-[400px] md:rounded-xl md:border md:border-line md:shadow-pop">
          <header className="flex items-center gap-2 border-b border-line bg-white px-4 py-3 md:rounded-t-xl">
            <div className="min-w-0 flex-1">
              <h2 className="font-display text-base font-semibold text-ink">সহায়ক</h2>
              <p className="text-xs text-subtle">বাংলা, English বা Banglish-এ লিখুন</p>
            </div>
            {messages.length > 0 && (
              <button onClick={() => setMessages([])} className="flex size-9 items-center justify-center rounded-md text-muted hover:bg-zinc-100" aria-label="নতুন করে শুরু করুন" title="নতুন করে শুরু করুন">
                <RotateCcw className="size-4" aria-hidden />
              </button>
            )}
            <button onClick={() => setOpen(false)} className="flex size-9 items-center justify-center rounded-md text-muted hover:bg-zinc-100" aria-label="বন্ধ করুন">
              <X className="size-5" aria-hidden />
            </button>
          </header>

          <div ref={listRef} className="flex-1 space-y-3 overflow-y-auto px-4 py-4" aria-live="polite">
            {messages.length === 0 && (
              <div className="space-y-3">
                <p className="text-sm text-muted">
                  সেবা খুঁজতে, বুকিংয়ের অবস্থা জানতে বা ServiceHub কীভাবে কাজ করে জানতে জিজ্ঞেস করুন।
                  {businessId ? " এই ব্যবসার নোটিশ লেখা ও পারফরম্যান্স নিয়েও সাহায্য করতে পারি।" : ""}
                </p>
                <div className="flex flex-col items-start gap-2">
                  {SUGGESTIONS[businessId ? "business" : "customer"].map((s) => (
                    <button key={s} onClick={() => ask(s)}
                      className="rounded-full border border-line bg-white px-3 py-1.5 text-left text-sm text-ink hover:border-primary/40 hover:bg-primary-light">
                      {s}
                    </button>
                  ))}
                </div>
              </div>
            )}
            {messages.map((m, i) => m.role === "user"
              ? <div key={i} className="ml-10 rounded-lg rounded-br-sm bg-primary px-3 py-2 text-sm text-white">{m.content}</div>
              : <AssistantMessage key={i} message={m} onNavigate={() => setOpen(false)} />)}
            {send.isPending && <div className="mr-10 w-fit rounded-lg bg-white px-3 py-2 text-sm text-subtle">লিখছি…</div>}
          </div>

          <form onSubmit={submit} className="border-t border-line bg-white px-3 pb-[max(0.75rem,env(safe-area-inset-bottom))] pt-3 md:rounded-b-xl">
            <div className="flex items-end gap-2">
              <textarea ref={inputRef} value={text} onChange={(e) => setText(e.target.value)} rows={1} maxLength={600}
                onKeyDown={(e) => { if (e.key === "Enter" && !e.shiftKey) { e.preventDefault(); ask(text); } }}
                placeholder="আপনার প্রশ্ন লিখুন…" aria-label="আপনার প্রশ্ন"
                className="max-h-32 min-h-11 flex-1 resize-none rounded-lg border border-line bg-cream px-3 py-2.5 text-sm text-ink outline-none focus:border-primary" />
              <button type="submit" disabled={!text.trim() || send.isPending} aria-label="পাঠান"
                className="flex size-11 shrink-0 items-center justify-center rounded-lg bg-primary text-white disabled:opacity-40">
                <Send className="size-4" aria-hidden />
              </button>
            </div>
            <p className="mt-2 text-[11px] text-subtle">AI ভুল করতে পারে। ব্যবসা, দাম ও বুকিং আসে ServiceHub-এর তালিকা থেকে। ফোন নম্বর বা পাসওয়ার্ড লিখবেন না।</p>
          </form>
        </section>
      )}
    </>
  );
}

function AssistantMessage({ message, onNavigate }: { message: Extract<Message, { role: "assistant" }>; onNavigate: () => void }) {
  const d = message.data;
  const [copied, setCopied] = useState(false);
  return (
    <div className="mr-6 space-y-2">
      <div className={`whitespace-pre-line rounded-lg rounded-bl-sm px-3 py-2 text-sm ${message.error ? "border border-amber-200 bg-amber-50 text-amber-900" : "bg-white text-ink"}`}>
        {message.content}
      </div>

      {d?.businesses && d.businesses.length > 0 && (
        <ul className="space-y-2">
          {d.businesses.map((b) => (
            <li key={b.id}>
              <Link to={`/b/${b.slug}`} onClick={onNavigate} className="block rounded-lg border border-line bg-white px-3 py-2.5 hover:border-primary/40">
                <span className="flex items-center gap-1.5 text-sm font-semibold text-ink">{b.name}{b.isVerified && <Badge tone="green">যাচাইকৃত</Badge>}</span>
                <span className="block text-xs text-muted">{b.categoryName}{b.zoneName ? ` · ${b.zoneName}` : ""}</span>
                <span className="mt-1 flex items-center gap-3 text-xs text-muted">
                  {b.reviewCount > 0 && <span className="flex items-center gap-1"><Star className="size-3.5 fill-amber-400 text-amber-400" aria-hidden />{bn(b.avgRating)} ({bn(b.reviewCount)})</span>}
                  {b.startingPrice != null && <span>শুরু {taka(b.startingPrice)}</span>}
                  {b.offersHomeService && <span>হোম সার্ভিস</span>}
                </span>
              </Link>
            </li>
          ))}
        </ul>
      )}

      {d?.bookings && d.bookings.length > 0 && (
        <ul className="space-y-2">
          {d.bookings.map((b) => (
            <li key={b.number} className="rounded-lg border border-line bg-white px-3 py-2.5 text-sm">
              <span className="flex items-center justify-between gap-2">
                <span className="font-semibold text-ink">{b.serviceName}</span>
                <Badge tone={BOOKING_STATUS[b.status]?.tone ?? "neutral"}>{BOOKING_STATUS[b.status]?.label ?? b.status}</Badge>
              </span>
              <span className="block text-xs text-muted">{b.businessName} · {dateTime(b.startAt)} · {b.number}</span>
            </li>
          ))}
        </ul>
      )}

      {d?.notice && (
        <div className="rounded-lg border border-line bg-white px-3 py-2.5 text-sm">
          <p className="font-semibold text-ink">{d.notice.title}</p>
          <p className="mt-1 whitespace-pre-line text-muted">{d.notice.body}</p>
          <button onClick={async () => { try { await navigator.clipboard.writeText(`${d.notice!.title}\n${d.notice!.body}`); setCopied(true); } catch { /* clipboard blocked */ } }}
            className="mt-2 inline-flex items-center gap-1.5 text-xs font-semibold text-primary">
            <Copy className="size-3.5" aria-hidden />{copied ? "কপি হয়েছে" : "কপি করুন"}
          </button>
        </div>
      )}

      {d?.searchUrl && (d.businesses?.length ?? 0) > 0 && (
        <Link to={d.searchUrl} onClick={onNavigate} className="inline-flex items-center gap-1 text-sm font-semibold text-primary">
          সব ফলাফল দেখুন<ArrowRight className="size-4" aria-hidden />
        </Link>
      )}
      {d?.searchUrl && (d.businesses?.length ?? 0) === 0 && (
        <Link to={d.searchUrl} onClick={onNavigate} className="inline-flex items-center gap-1 text-sm font-semibold text-primary">
          সার্চ পেজ খুলুন<ArrowRight className="size-4" aria-hidden />
        </Link>
      )}
      {d?.linkUrl && (
        <Link to={d.linkUrl} onClick={onNavigate} className="inline-flex items-center gap-1 text-sm font-semibold text-primary">
          {d.linkLabel ?? "খুলুন"}<ArrowRight className="size-4" aria-hidden />
        </Link>
      )}
    </div>
  );
}
