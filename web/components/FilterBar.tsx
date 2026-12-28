import type { Channel } from "@/lib/api";
import { addDays, todayInChile } from "@/lib/dates";
import { periods, type Filters, type ShortsFilter } from "@/lib/filters";

type Props = {
  filters: Filters;
  onChange: (filters: Filters) => void;
  channels: Channel[];
  shorts: ShortsFilter;
  onShortsChange: (shorts: ShortsFilter) => void;
};

// Text of 16px (text-base): with less, iOS zooms the page when the field gets the focus.
const field =
  "h-9 min-w-0 rounded-xl border border-line bg-surface px-2.5 text-base placeholder:text-muted";

export default function FilterBar({ filters, onChange, channels, shorts, onShortsChange }: Props) {
  const set = (changes: Partial<Filters>) => onChange({ ...filters, ...changes });
  const today = todayInChile();
  const dateLimits = { min: addDays(today, -21), max: today };

  return (
    <div className="flex flex-col gap-1.5 py-1.5">
      <div className="flex gap-2 px-3">
        <input
          type="search"
          aria-label="Buscar por título o canal"
          placeholder="Buscar"
          value={filters.text}
          onChange={(e) => set({ text: e.target.value })}
          className={`${field} flex-1`}
        />
        <select
          aria-label="Canal"
          value={filters.channelId}
          onChange={(e) => set({ channelId: e.target.value })}
          className={`${field} flex-1`}
        >
          <option value="">Todos los canales</option>
          {channels.map((channel) => (
            <option key={channel.id} value={channel.id}>
              {channel.title} ({channel.videoCount})
            </option>
          ))}
        </select>
      </div>

      {/* One line that scrolls sideways, to leave more room for the videos. */}
      <div className="flex gap-1.5 overflow-x-auto px-3 [scrollbar-width:none]">
        {periods.map((period) => (
          <Chip key={period.id} pressed={filters.period === period.id} onClick={() => set({ period: period.id })}>
            {period.label}
          </Chip>
        ))}
        <span className="my-1.5 w-px shrink-0 bg-line" />
        <Chip pressed={shorts.hide} onClick={() => onShortsChange({ ...shorts, hide: !shorts.hide })}>
          Sin cortos
        </Chip>
        {shorts.hide && (
          <select
            aria-label="Duración máxima de un video corto"
            value={shorts.minutes}
            onChange={(e) => onShortsChange({ ...shorts, minutes: Number(e.target.value) })}
            className={`${field} shrink-0`}
          >
            {[1, 2, 3, 5, 10].map((minutes) => (
              <option key={minutes} value={minutes}>
                hasta {minutes} min
              </option>
            ))}
          </select>
        )}
      </div>

      {filters.period === "range" && (
        <div className="flex gap-2 px-3 text-sm">
          <label className="flex min-w-0 flex-1 items-center gap-1">
            Del
            <input
              type="date"
              {...dateLimits}
              value={filters.from}
              onChange={(e) => set({ from: e.target.value })}
              className={`${field} flex-1`}
            />
          </label>
          <label className="flex min-w-0 flex-1 items-center gap-1">
            al
            <input
              type="date"
              {...dateLimits}
              value={filters.to}
              onChange={(e) => set({ to: e.target.value })}
              className={`${field} flex-1`}
            />
          </label>
        </div>
      )}
    </div>
  );
}

export function Chip({ pressed, onClick, children }: { pressed: boolean; onClick: () => void; children: React.ReactNode }) {
  return (
    <button
      type="button"
      aria-pressed={pressed}
      onClick={onClick}
      className="h-9 shrink-0 rounded-full border border-line bg-surface px-2.5 text-sm font-semibold whitespace-nowrap transition active:scale-95 aria-pressed:border-accent aria-pressed:bg-accent aria-pressed:text-accent-ink"
    >
      {children}
    </button>
  );
}
