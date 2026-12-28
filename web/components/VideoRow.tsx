import { memo } from "react";
import type { Video } from "@/lib/api";
import { formatDateTime, formatDuration } from "@/lib/dates";

type Props = {
  video: Video;
  selected: boolean;
  onToggle: (video: Video) => void;
  onOpenChannel?: (id: string, title: string) => void; // missing when the channel is already open
};

// The same channel always gets the same color, which makes it easy to spot in a long list.
const channelColors = ["text-channel-1", "text-channel-2", "text-channel-3", "text-channel-4"];

function channelColor(id: string) {
  let sum = 0;
  for (const letter of id) sum += letter.charCodeAt(0);
  return channelColors[sum % channelColors.length];
}

function VideoRow({ video, selected, onToggle, onOpenChannel }: Props) {
  return (
    <li className="relative flex min-h-11 items-center gap-2 px-2.5 py-1 has-checked:bg-accent-soft has-checked:shadow-[inset_3px_0_var(--accent)] has-focus-visible:outline-2 has-focus-visible:-outline-offset-2 has-focus-visible:outline-accent">
      <input
        id={`video-${video.id}`}
        type="checkbox"
        checked={selected}
        onChange={() => onToggle(video)}
        className="size-4 shrink-0 scroll-mt-32 scroll-mb-20 accent-accent"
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
          className="h-8 w-14 shrink-0 rounded-md bg-subtle object-cover"
        />
      )}
      <div className="min-w-0 flex-1">
        {/* The label grows (after:inset-0) to cover the row, so touching anywhere selects the video. */}
        <label
          htmlFor={`video-${video.id}`}
          className="block cursor-pointer truncate text-sm leading-5 font-medium after:absolute after:inset-0"
        >
          {video.title}
        </label>
        <div className="flex text-xs leading-4 text-muted">
          {onOpenChannel ? (
            // z-10 puts the button above the label. The negative margin makes it easier to touch.
            <button
              type="button"
              onClick={() => onOpenChannel(video.channelId, video.channelTitle)}
              className={`relative z-10 -my-1 -ml-1 truncate py-1 pl-1 font-semibold ${channelColor(video.channelId)}`}
            >
              {video.channelTitle}
            </button>
          ) : (
            <span className={`truncate font-semibold ${channelColor(video.channelId)}`}>{video.channelTitle}</span>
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
