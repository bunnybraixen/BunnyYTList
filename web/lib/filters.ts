import { addDays, todayInChile } from "./dates.ts";

export const periods = [
  { id: "today", label: "Hoy", days: 1 },
  { id: "3days", label: "3 días", days: 3 },
  { id: "week", label: "7 días", days: 7 },
  { id: "all", label: "21 días", days: null },
  { id: "range", label: "Rango", days: null },
] as const;

export type Filters = {
  period: (typeof periods)[number]["id"];
  from: string; // only for "range"
  to: string;
  channelId: string; // "" means every channel
  text: string;
};

export type ShortsFilter = { hide: boolean; minutes: number };

// Turns what the user chose into the query of GET /api/videos.
export function videosQuery(filters: Filters, shorts: ShortsFilter, now = new Date()) {
  const query = shortsQuery(shorts);
  const days = periods.find((p) => p.id === filters.period)?.days;

  if (days) {
    // "3 days" means today and the two days before.
    query.set("from", addDays(todayInChile(now), 1 - days));
  } else if (filters.period === "range") {
    const [first, last] = [filters.from, filters.to].filter(Boolean).sort();
    if (first && last) {
      query.set("from", first);
      query.set("to", last);
    } else if (filters.from) query.set("from", filters.from);
    else if (filters.to) query.set("to", filters.to);
  }

  if (filters.channelId) query.set("channelId", filters.channelId);
  if (filters.text.trim()) query.set("q", filters.text.trim());
  return query.toString();
}

// Every saved video of one channel, ignoring the other filters.
export function channelQuery(channelId: string, shorts: ShortsFilter) {
  const query = shortsQuery(shorts);
  query.set("channelId", channelId);
  return query.toString();
}

function shortsQuery(shorts: ShortsFilter) {
  const query = new URLSearchParams();
  // "Hide up to 3 minutes" keeps a video of 3:01.
  if (shorts.hide) query.set("minSeconds", String(shorts.minutes * 60 + 1));
  return query;
}
