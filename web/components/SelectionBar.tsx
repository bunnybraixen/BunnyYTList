import type { Video } from "@/lib/api";
import { formatDuration } from "@/lib/dates";
import { textButton } from "@/lib/styles";

type Props = {
  videos: Video[];
  hasJob: boolean; // a playlist is being created, or waits for the user
  onReview?: () => void;
  onClear: () => void;
  onOpenPlaylist: () => void;
};

export default function SelectionBar({ videos, hasJob, onReview, onClear, onOpenPlaylist }: Props) {
  const seconds = videos.reduce((total, video) => total + (video.durationSeconds ?? 0), 0);

  return (
    <div className="fixed inset-x-0 bottom-0 z-20 bg-linear-to-t from-bg from-40% to-transparent pr-[env(safe-area-inset-right)] pb-[max(0.375rem,env(safe-area-inset-bottom))] pl-[env(safe-area-inset-left)]">
      <div className="mx-2 flex h-13 max-w-[41rem] items-center gap-4 rounded-2xl border border-line bg-surface pr-1.5 pl-3 text-sm shadow-card sm:mx-auto">
        <p role="status" className="mr-auto leading-tight">
          <strong className="text-accent">{videos.length}</strong> {videos.length === 1 ? "video" : "videos"}
          <span className="block text-xs text-muted tabular-nums">
            {formatDuration(seconds)}
          </span>
        </p>
        {videos.length > 0 && (
          <button className={`${textButton} py-3`} onClick={onClear}>
            Quitar
          </button>
        )}
        {onReview && videos.length > 0 && (
          <button className={`${textButton} py-3`} onClick={onReview}>
            Revisar
          </button>
        )}
        <button className="rounded-xl bg-accent px-3.5 py-2.5 font-bold text-accent-ink transition active:scale-[0.98]" onClick={onOpenPlaylist}>
          {hasJob ? "Ver playlist" : "Crear playlist"}
        </button>
      </div>
    </div>
  );
}
