"use client";

import { useCallback, useEffect, useLayoutEffect, useRef, useState } from "react";
import FilterBar, { Chip } from "@/components/FilterBar";
import PlaylistDialog from "@/components/PlaylistDialog";
import SelectionBar from "@/components/SelectionBar";
import SyncBar from "@/components/SyncBar";
import VideoList from "@/components/VideoList";
import VideoRow from "@/components/VideoRow";
import { api, type Channel, type Video } from "@/lib/api";
import { channelQuery, videosQuery, type Filters, type ShortsFilter } from "@/lib/filters";
import { useStoredState } from "@/lib/useStoredState";

// A view opened on top of the main list. The main list stays in the page, hidden, and keeps its place.
type View = { type: "channel"; id: string; title: string } | { type: "selection" } | null;

export default function VideoBrowser({ onReconnectNeeded }: { onReconnectNeeded: () => void }) {
  const [filters, setFilters] = useState<Filters>({ period: "week", from: "", to: "", channelId: "", text: "" });
  const [shorts, setShorts] = useStoredState<ShortsFilter>("shorts", { hide: true, minutes: 3 });
  // Whole videos and not only their ids: a selected video may not be in the current list.
  const [selected, setSelected] = useStoredState<Record<string, Video>>("selection", {}, sessionStorage);
  // Saved too, so the progress can be seen again after closing the app.
  const [jobId, setJobId] = useStoredState<number | null>("playlistJob", null);
  const [isDialogOpen, setIsDialogOpen] = useState(false);
  const [channels, setChannels] = useState<Channel[]>([]);
  const [version, setVersion] = useState(0);
  const [view, setView] = useState<View>(null);
  const mainScroll = useRef(0);

  useEffect(() => {
    // Without channels only the channel filter is missing, so an error here does not stop the page.
    api<Channel[]>("/subscriptions").then(setChannels, () => {});
  }, [version]);

  const toggle = useCallback(
    (video: Video) =>
      setSelected((current) => {
        const { [video.id]: existing, ...others } = current;
        return existing ? others : { ...current, [video.id]: video };
      }),
    [setSelected],
  );

  // The videos that are already in the playlist leave the selection. The others stay.
  function closeJob(doneVideoIds: string[]) {
    const done = new Set(doneVideoIds);
    setSelected((current) => Object.fromEntries(Object.entries(current).filter(([id]) => !done.has(id))));
    setJobId(null);
    setIsDialogOpen(false);
  }

  const openView = useCallback((next: View) => {
    mainScroll.current = window.scrollY;
    // A new history entry, so the "back" gesture closes the view instead of leaving the app.
    window.history.pushState(null, "");
    setView(next);
  }, []);

  const openChannel = useCallback(
    (id: string, title: string) => openView({ type: "channel", id, title }),
    [openView],
  );

  useEffect(() => {
    const close = () => setView(null);
    window.addEventListener("popstate", close);
    return () => window.removeEventListener("popstate", close);
  }, []);

  useLayoutEffect(() => {
    window.scrollTo(0, view ? 0 : mainScroll.current);
  }, [view]);

  const selectedVideos = Object.values(selected);
  const note = shorts.hide ? `sin los de hasta ${shorts.minutes} min (aproxima los Shorts)` : undefined;
  const listProps = { version, note, selected, onToggle: toggle };

  return (
    <div className="pb-[calc(3.5rem+env(safe-area-inset-bottom))]">
      <div hidden={view !== null}>
        <SyncBar onSynced={() => setVersion((n) => n + 1)} onReconnectNeeded={onReconnectNeeded} />
      </div>

      <div className="sticky top-0 z-20 border-b border-neutral-200 bg-white pt-[env(safe-area-inset-top)] dark:border-neutral-800 dark:bg-neutral-950">
        {view ? (
          <div className="flex items-center gap-3 px-3 py-2">
            <button className="shrink-0 py-2 text-sm underline" onClick={() => window.history.back()}>
              Volver
            </button>
            <h2 className="mr-auto truncate font-semibold">
              {view.type === "channel" ? view.title : "Tu selección"}
            </h2>
            {view.type === "channel" && (
              <Chip pressed={shorts.hide} onClick={() => setShorts({ ...shorts, hide: !shorts.hide })}>
                Sin cortos
              </Chip>
            )}
          </div>
        ) : (
          <FilterBar
            filters={filters}
            onChange={setFilters}
            channels={channels}
            shorts={shorts}
            onShortsChange={setShorts}
          />
        )}
      </div>

      <VideoList
        {...listProps}
        query={videosQuery(filters, shorts)}
        hidden={view !== null}
        onOpenChannel={openChannel}
      />
      {view?.type === "channel" && <VideoList {...listProps} query={channelQuery(view.id, shorts)} />}
      {view?.type === "selection" && (
        <ul className="divide-y divide-neutral-200 dark:divide-neutral-800">
          {selectedVideos.map((video) => (
            <VideoRow key={video.id} video={video} selected onToggle={toggle} />
          ))}
          {selectedVideos.length === 0 && <li className="px-3 py-4 text-sm">No hay videos seleccionados.</li>}
        </ul>
      )}

      {(selectedVideos.length > 0 || jobId !== null) && (
        <SelectionBar
          videos={selectedVideos}
          hasJob={jobId !== null}
          onOpenPlaylist={() => setIsDialogOpen(true)}
          onReview={view?.type === "selection" ? undefined : () => openView({ type: "selection" })}
          onClear={() => setSelected({})}
        />
      )}
      {isDialogOpen && (
        <PlaylistDialog
          videos={selectedVideos}
          jobId={jobId}
          onJobStarted={setJobId}
          onJobClosed={closeJob}
          onHide={() => setIsDialogOpen(false)}
          onReconnectNeeded={onReconnectNeeded}
        />
      )}
    </div>
  );
}
