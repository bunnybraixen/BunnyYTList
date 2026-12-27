export type Me = { email: string; needsReconnect: boolean };
export type Channel = { id: string; title: string; thumbnailUrl: string | null };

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

  return response.status === 204 ? (undefined as T) : response.json();
}
