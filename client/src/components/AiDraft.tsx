import { useQuery } from "@tanstack/react-query";
import { PenLine } from "lucide-react";
import { api } from "../api/client";
import { Button } from "./ui";

/** Whether AI help is switched on (the server has a provider key). Buttons stay hidden while it isn't. */
export function useAiEnabled() {
  const q = useQuery({
    queryKey: ["ai", "status"],
    queryFn: () => api.get<{ enabled: boolean }>("/api/ai/status"),
    staleTime: 10 * 60_000,
  });
  return q.data?.enabled ?? false;
}

/** Small "write a draft" button. Renders nothing when AI is off. */
export function AiDraftButton({ onClick, loading, label = "AI দিয়ে খসড়া", disabled }: {
  onClick: () => void; loading?: boolean; label?: string; disabled?: boolean;
}) {
  const enabled = useAiEnabled();
  if (!enabled) return null;
  return (
    <Button type="button" size="sm" variant="outline" onClick={onClick} loading={loading} disabled={disabled}>
      {!loading && <PenLine className="size-4" aria-hidden />}{label}
    </Button>
  );
}

/** Shown under a field the AI just filled: a reminder that it's a draft the person owns. */
export function AiDraftNote() {
  return <p className="text-sm text-subtle">AI-এর লেখা খসড়া। পাঠানো বা সংরক্ষণের আগে পড়ে ঠিক করে নিন।</p>;
}
