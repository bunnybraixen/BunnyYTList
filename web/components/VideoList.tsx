"use client";

import { useEffect, useRef, useState } from "react";
import VideoRow from "@/components/VideoRow";
import { api, type Video, type VideoPage } from "@/lib/api";

type Props = {
  query: string;
  version: number; // changes after each sync, to load again
  note?: string;
  hidden?: boolean;
  selected: Record<string, Video>;
  onToggle: (video: Video) => void;
  onOpenChannel?: (id: string, title: string) => void;
};

export default function VideoList({ query, version, note, hidden, selected, onToggle, onOpenChannel }: Props) {
  // "request" says which filters these results belong to.
  const [result, setResult] = useState<{ request: string; page: VideoPage } | null>(null);
  const [failedRequest, setFailedRequest] = useState<string | null>(null);
  const [retries, setRetries] = useState(0);
  const [isLoadingMore, setIsLoadingMore] = useState(false);
  const moreButton = useRef<HTMLButtonElement>(null);

  const request = `${query}#${version}#${retries}`;
  const hasFailed = failedRequest === request;
  const isCurrent = result?.request === request; // false while the list shows the previous filters
  const isLoading = !isCurrent && !hasFailed;

  useEffect(() => {
    // If the filters change before the answer arrives, the old request is cancelled.
    const controller = new AbortController();
    api<VideoPage>(`/videos?${query}`, { signal: controller.signal })
      .then((page) => setResult({ request, page }))
      .catch(() => {
        if (!controller.signal.aborted) setFailedRequest(request);
      });
    return () => controller.abort();
  }, [query, request]);

  const nextCursor = result?.page.nextCursor;

  async function loadMore() {
    if (!nextCursor || isLoadingMore || isLoading) return;
    setIsLoadingMore(true);
    setFailedRequest(null);
    try {
      const separator = query ? "&" : "";
      const next = await api<VideoPage>(`/videos?${query}${separator}cursor=${encodeURIComponent(nextCursor)}`);
      setResult((current) =>
        // Ignore the page if the filters changed while it was loading.
        current?.request === request
          ? { request, page: { ...next, items: [...current.page.items, ...next.items] } }
          : current,
      );
    } catch {
      setFailedRequest(request);
    } finally {
      setIsLoadingMore(false);
    }
  }

  // Loads the next page by itself when the button is about to appear on the screen.
  useEffect(() => {
    const button = moreButton.current;
    if (!button) return;
    const observer = new IntersectionObserver(([entry]) => entry.isIntersecting && button.click(), {
      rootMargin: "600px",
    });
    observer.observe(button);
    return () => observer.disconnect();
  }, [nextCursor]);

  return (
    <section hidden={hidden} aria-busy={isLoading}>
      {hasFailed && !isCurrent && (
        <p role="alert" className="px-3 py-4 text-sm">
          No se pudieron cargar los videos.{" "}
          <button className="py-2 underline" onClick={() => setRetries((n) => n + 1)}>
            Reintentar
          </button>
        </p>
      )}
      {!result && isLoading && <p className="px-3 py-4 text-sm">Cargando videos…</p>}
      {result && (
        // Old results stay visible, but dimmed, while the new ones arrive.
        <div className={isCurrent ? "" : "opacity-50"}>
          <p role="status" className="px-3 py-1 text-xs text-neutral-600 dark:text-neutral-400">
            {result.page.total === 0
              ? "Ningún video con estos filtros"
              : `${result.page.total} ${result.page.total === 1 ? "video" : "videos"}`}
            {note && ` · ${note}`}
          </p>
          <ul className="divide-y divide-neutral-200 dark:divide-neutral-800">
            {result.page.items.map((video) => (
              <VideoRow
                key={video.id}
                video={video}
                selected={video.id in selected}
                onToggle={onToggle}
                onOpenChannel={onOpenChannel}
              />
            ))}
          </ul>
          {nextCursor && (
            <button ref={moreButton} onClick={loadMore} className="w-full py-4 text-sm underline">
              {isLoadingMore ? "Cargando…" : hasFailed ? "No se pudieron cargar más. Reintentar" : "Mostrar más"}
            </button>
          )}
        </div>
      )}
    </section>
  );
}
