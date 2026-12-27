// Everything the user sees is in Chile's time, whatever the clock of the phone says.
const timeZone = "America/Santiago";

const dateTime = new Intl.DateTimeFormat("es-CL", {
  timeZone,
  day: "numeric",
  month: "short",
  hour: "2-digit",
  minute: "2-digit",
  hourCycle: "h23",
});

// The Canadian format is exactly the one the API wants: 2026-12-27.
const isoDay = new Intl.DateTimeFormat("en-CA", { timeZone, year: "numeric", month: "2-digit", day: "2-digit" });

export const formatDateTime = (utc: string) => dateTime.format(new Date(utc));

export const todayInChile = (now = new Date()) => isoDay.format(now);

// Works with plain days ("2026-12-27"), so clock changes cannot affect it.
export function addDays(day: string, days: number) {
  const date = new Date(`${day}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
}

// 75 -> "1:15", 3723 -> "1:02:03"
export function formatDuration(seconds: number) {
  const pad = (n: number) => String(n).padStart(2, "0");
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor(seconds / 60) % 60;
  return hours > 0 ? `${hours}:${pad(minutes)}:${pad(seconds % 60)}` : `${minutes}:${pad(seconds % 60)}`;
}
