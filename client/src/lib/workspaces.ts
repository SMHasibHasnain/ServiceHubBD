import type { Guid, Workspace, WorkspaceType } from "../api/types";

/** Where each platform workspace lives; its notifications are at `<base>/notifications`. Marketing has no screens yet. */
const PLATFORM_BASE: Partial<Record<WorkspaceType, string>> = {
  moderation: "/moderation",
  inspection: "/inspections",
  administration: "/admin",
};

/** One notification inbox: the customer one, each business, or one platform workspace type. */
export interface Inbox {
  type: WorkspaceType;
  businessId: Guid | null;
  label: string;
  unread: number;
  /** The notifications page for this inbox, or null when the workspace has no screens. */
  path: string | null;
}

export function notificationsPath(type: WorkspaceType, businessId?: Guid | null): string | null {
  if (type === "customer") return "/me/notifications";
  if (type === "business") return businessId ? `/w/${businessId}/notifications` : null;
  const base = PLATFORM_BASE[type];
  return base ? `${base}/notifications` : null;
}

/**
 * The person's inboxes, one each. Several assignments of one platform role (an inspector for two zones) are separate
 * workspaces but share a single inbox, and the API repeats the same unread count on each, so they're merged here.
 */
export function inboxes(workspaces: Workspace[]): Inbox[] {
  const seen = new Set<string>();
  const result: Inbox[] = [];
  for (const w of workspaces) {
    const key = w.type === "business" ? `business:${w.businessId}` : w.type;
    if (seen.has(key)) continue;
    seen.add(key);
    result.push({
      type: w.type,
      businessId: w.type === "business" ? w.businessId : null,
      label: w.type === "customer" ? "গ্রাহক" : w.name,
      unread: w.unreadNotifications,
      path: notificationsPath(w.type, w.businessId),
    });
  }
  return result;
}

const sameInbox = (i: Inbox, type: WorkspaceType, businessId?: Guid | null) =>
  i.type === type && (type !== "business" || i.businessId === businessId);

/** Unread notifications in one inbox only (what that workspace's bell shows). */
export const unreadIn = (workspaces: Workspace[], type: WorkspaceType, businessId?: Guid | null) =>
  inboxes(workspaces).find((i) => sameInbox(i, type, businessId))?.unread ?? 0;

/** Inboxes other than this one that have unread notifications. */
export const otherUnread = (workspaces: Workspace[], type: WorkspaceType, businessId?: Guid | null) =>
  inboxes(workspaces).filter((i) => !sameInbox(i, type, businessId) && i.unread > 0);
