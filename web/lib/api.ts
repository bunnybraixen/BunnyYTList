export type Me = { email: string; needsReconnect: boolean };
export type Channel = { id: string; title: string; thumbnailUrl: string | null; videoCount: number };
export type SyncStatus = {
  isRunning: boolean;
  lastSyncedAt: string | null; // UTC
  error: string | null;
  quotaUsed: number;
  quotaLimit: number;
};

export class ApiError extends Error {
  constructor(
    public status: number,
    public code: string,
  ) {
    super(code);
  }
}

export async function api<T>(path: string, method = "GET"): Promise<T> {
  const response = await fetch(`/api${path}`, {
    method,
    headers: { "X-BunnyYTList": "1" }, // the backend requires it on writes (CSRF protection)
  });

  if (!response.ok) {
    const body = await response.json().catch(() => null);
    throw new ApiError(response.status, body?.code ?? "unknown");
  }

  // Some answers, like the one of POST /sync, have no body.
  const text = await response.text();
  return (text ? JSON.parse(text) : undefined) as T;
}
