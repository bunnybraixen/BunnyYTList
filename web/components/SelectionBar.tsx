import type { Video } from "@/lib/api";
import { formatDuration } from "@/lib/dates";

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
    <div className="fixed inset-x-0 bottom-0 z-20 border-t border-neutral-300 bg-white pr-[env(safe-area-inset-right)] pb-[env(safe-area-inset-bottom)] pl-[env(safe-area-inset-left)] dark:border-neutral-700 dark:bg-neutral-900">
      <div className="mx-auto flex h-14 max-w-2xl items-center gap-4 px-3 text-sm">
        <p role="status" className="mr-auto leading-tight">
          <strong>{videos.length}</strong> {videos.length === 1 ? "video" : "videos"}
          <span className="block text-xs text-neutral-600 tabular-nums dark:text-neutral-400">
            {formatDuration(seconds)}
          </span>
        </p>
        {videos.length > 0 && (
          <button className="py-3 underline" onClick={onClear}>
            Quitar
          </button>
        )}
        {onReview && videos.length > 0 && (
          <button className="py-3 underline" onClick={onReview}>
            Revisar
          </button>
        )}
        <button className="rounded-lg bg-rose-700 px-4 py-2 font-medium text-white" onClick={onOpenPlaylist}>
          {hasJob ? "Ver playlist" : "Crear playlist"}
        </button>
      </div>
    </div>
  );
}
