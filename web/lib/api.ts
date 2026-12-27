export type Me = { email: string; needsReconnect: boolean };
export type Channel = { id: string; title: string; thumbnailUrl: string | null; videoCount: number };
export type Video = {
  id: string;
  title: string;
  channelId: string;
  channelTitle: string;
  durationSeconds: number | null; // null while it is a live stream or a premiere
  publishedAt: string; // UTC
  thumbnailUrl: string | null;
};
export type VideoPage = { items: Video[]; total: number; nextCursor: string | null };
export type SyncStatus = {
  isRunning: boolean;
  lastSyncedAt: string | null; // UTC
  error: string | null;
  quotaUsed: number;
  quotaLimit: number;
};

export type PlaylistPreview = {
  cost: number;
  replaceCost: number;
  quotaUsed: number;
  quotaLimit: number;
  sameName: { id: string; title: string; videoCount: number }[];
};
export type PlaylistJob = {
  id: number;
  name: string;
  status: "running" | "completed" | "incomplete";
  error: string | null;
  playlistId: string | null;
  oldPlaylistPending: boolean; // the one to replace has not been deleted
  retryCost: number;
  items: { videoId: string; title: string; status: "pending" | "added" | "failed"; error: string | null }[];
};

export class ApiError extends Error {
  constructor(
    public status: number,
    public code: string,
  ) {
    super(code);
  }
}

type Options = { method?: "GET" | "POST" | "DELETE"; body?: unknown; signal?: AbortSignal };

export async function api<T>(path: string, { method = "GET", body, signal }: Options = {}): Promise<T> {
  const response = await fetch(`/api${path}`, {
    method,
    signal,
    body: body === undefined ? undefined : JSON.stringify(body),
    headers: {
      "Content-Type": "application/json",
      "X-BunnyYTList": "1", // the backend requires it on writes (CSRF protection)
    },
  });

  if (!response.ok) {
    const error = await response.json().catch(() => null);
    throw new ApiError(response.status, error?.code ?? "unknown");
  }

  // Some answers, like the one of POST /sync, have no body.
  const text = await response.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

export const errorCode = (error: unknown) => (error instanceof ApiError ? error.code : "unknown");
