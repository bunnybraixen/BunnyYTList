"use client";

import { useEffect, useRef } from "react";
import PlaylistForm from "@/components/PlaylistForm";
import PlaylistProgress from "@/components/PlaylistProgress";
import type { Video } from "@/lib/api";

type Props = {
  videos: Video[];
  jobId: number | null;
  onJobStarted: (id: number) => void;
  onJobClosed: (doneVideoIds: string[]) => void;
  onHide: () => void;
  onReconnectNeeded: () => void;
};

export default function PlaylistDialog({ videos, jobId, onJobStarted, onJobClosed, onHide, onReconnectNeeded }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);

  // <dialog> is native: it traps the focus, closes with Escape and dims the page behind it.
  useEffect(() => dialog.current?.showModal(), []);

  return (
    <dialog
      ref={dialog}
      aria-label="Crear playlist"
      onClose={onHide}
      className="mx-auto mt-auto mb-0 max-h-[90dvh] w-full max-w-2xl overflow-y-auto rounded-t-2xl border border-line bg-surface p-4 pb-[calc(1rem+env(safe-area-inset-bottom))] text-ink shadow-card backdrop:bg-[#120e1f]/60 backdrop:backdrop-blur-xs sm:mb-auto sm:max-w-md sm:rounded-2xl"
    >
      {jobId === null ? (
        <PlaylistForm videos={videos} onCreated={onJobStarted} onCancel={onHide} onReconnectNeeded={onReconnectNeeded} />
      ) : (
        <PlaylistProgress jobId={jobId} onHide={onHide} onClose={onJobClosed} onReconnectNeeded={onReconnectNeeded} />
      )}
    </dialog>
  );
}
