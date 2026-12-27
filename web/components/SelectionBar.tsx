import type { Video } from "@/lib/api";
import { formatDuration } from "@/lib/dates";

type Props = { videos: Video[]; onReview?: () => void; onClear: () => void };

export default function SelectionBar({ videos, onReview, onClear }: Props) {
  const seconds = videos.reduce((total, video) => total + (video.durationSeconds ?? 0), 0);

  return (
    <div className="fixed inset-x-0 bottom-0 z-20 border-t border-neutral-300 bg-white pb-[env(safe-area-inset-bottom)] dark:border-neutral-700 dark:bg-neutral-900">
      <div className="mx-auto flex h-14 max-w-2xl items-center gap-4 px-3 text-sm">
        <p role="status" className="mr-auto">
          <strong>{videos.length}</strong> {videos.length === 1 ? "seleccionado" : "seleccionados"}
          <span className="text-neutral-600 tabular-nums dark:text-neutral-400"> · {formatDuration(seconds)}</span>
        </p>
        <button className="py-3 underline" onClick={onClear}>
          Quitar todos
        </button>
        {onReview && (
          <button className="rounded-lg bg-rose-700 px-4 py-2 font-medium text-white" onClick={onReview}>
            Revisar
          </button>
        )}
      </div>
    </div>
  );
}
