import { memo } from "react";
import type { Video } from "@/lib/api";
import { formatDateTime, formatDuration } from "@/lib/dates";

type Props = {
  video: Video;
  selected: boolean;
  onToggle: (video: Video) => void;
  onOpenChannel?: (id: string, title: string) => void; // missing when the channel is already open
};

function VideoRow({ video, selected, onToggle, onOpenChannel }: Props) {
  return (
    <li className="relative flex min-h-11 items-center gap-2 px-3 py-1 has-checked:bg-rose-100 has-focus-visible:outline-2 dark:has-checked:bg-rose-950">
      <input
        id={`video-${video.id}`}
        type="checkbox"
        checked={selected}
        onChange={() => onToggle(video)}
        className="size-4 shrink-0 scroll-mt-32 scroll-mb-20 accent-rose-600"
      />
      {/* Tiny remote thumbnail: next/image would add server work for no gain. */}
      {video.thumbnailUrl && (
        // eslint-disable-next-line @next/next/no-img-element
        <img
          src={video.thumbnailUrl}
          alt=""
          width={56}
          height={32}
          loading="lazy"
          referrerPolicy="no-referrer"
          className="h-8 w-14 shrink-0 rounded object-cover"
        />
      )}
      <div className="min-w-0 flex-1">
        {/* The label grows (after:inset-0) to cover the row, so touching anywhere selects the video. */}
        <label
          htmlFor={`video-${video.id}`}
          className="block cursor-pointer truncate text-sm leading-5 after:absolute after:inset-0"
        >
          {video.title}
        </label>
        <div className="flex text-xs leading-4 text-neutral-600 dark:text-neutral-400">
          {onOpenChannel ? (
            // z-10 puts the button above the label. The negative margin makes it easier to touch.
            <button
              type="button"
              onClick={() => onOpenChannel(video.channelId, video.channelTitle)}
              className="relative z-10 -my-1 -ml-1 truncate py-1 pl-1 font-medium text-rose-800 dark:text-rose-300"
            >
              {video.channelTitle}
            </button>
          ) : (
            <span className="truncate font-medium">{video.channelTitle}</span>
          )}
          <span className="shrink-0 whitespace-pre tabular-nums">
            {" · "}
            {video.durationSeconds === null ? "En vivo" : formatDuration(video.durationSeconds)}
            {" · "}
            {formatDateTime(video.publishedAt)}
          </span>
        </div>
      </div>
    </li>
  );
}

// memo: selecting one video does not draw again the hundreds of rows that did not change.
export default memo(VideoRow);
