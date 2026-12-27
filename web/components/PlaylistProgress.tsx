"use client";

import { useEffect, useEffectEvent, useState } from "react";
import { api, ApiError, type PlaylistJob } from "@/lib/api";
import { errorMessage } from "@/lib/messages";
import { primaryButton, secondaryButton } from "@/lib/styles";
import { wait } from "@/lib/wait";

type Props = {
  jobId: number;
  onHide: () => void;
  onClose: (doneVideoIds: string[]) => void;
  onReconnectNeeded: () => void;
};

export default function PlaylistProgress({ jobId, onHide, onClose, onReconnectNeeded }: Props) {
  const [job, setJob] = useState<PlaylistJob | null>(null);
  const [hasFailed, setHasFailed] = useState(false);
  const [attempt, setAttempt] = useState(0); // changes to start asking again

  const closed = useEffectEvent(() => onClose([]));
  const reconnectNeeded = useEffectEvent(onReconnectNeeded);

  useEffect(() => {
    let cancelled = false;

    async function follow() {
      try {
        while (!cancelled) {
          const current = await api<PlaylistJob>(`/playlists/jobs/${jobId}`);
          if (cancelled) return;
          setJob(current);
          if (current.error === "reconnect_required") reconnectNeeded();
          if (current.status !== "running") return;
          await wait(1000);
        }
      } catch (e) {
        if (cancelled) return;
        // The job is from another account or was deleted.
        if (e instanceof ApiError && e.status === 404) closed();
        else setHasFailed(true);
      }
    }

    follow();
    return () => {
      cancelled = true;
    };
  }, [jobId, attempt]);

  async function retry() {
    setHasFailed(false);
    try {
      setJob(await api<PlaylistJob>(`/playlists/jobs/${jobId}/retry`, { method: "POST" }));
      setAttempt((n) => n + 1);
    } catch {
      setHasFailed(true);
    }
  }

  if (hasFailed)
    return (
      <div className="flex flex-col gap-4">
        <p role="alert">No se pudo contactar al servidor. Lo ya agregado no se pierde.</p>
        <button
          className={primaryButton}
          onClick={() => {
            setHasFailed(false);
            setAttempt((n) => n + 1);
          }}
        >
          Ver estado
        </button>
      </div>
    );

  if (!job) return <p className="py-6">Cargando…</p>;

  const added = job.items.filter((item) => item.status === "added");
  const missing = job.items.filter((item) => item.status !== "added");
  // These are finished, well or badly: nothing else can be done with them.
  const done = job.items.filter((item) => item.status === "added" || item.error === "video_unavailable");

  return (
    <div className="flex flex-col gap-4">
      <h2 role="status" className="text-lg font-semibold break-words">
        {job.status === "running" && `Creando “${job.name}”…`}
        {job.status === "completed" && (added.length > 0 ? `“${job.name}” está lista` : "No se pudo agregar ningún video")}
        {job.status === "incomplete" && `“${job.name}” quedó incompleta`}
      </h2>

      <div>
        <progress
          aria-label="Videos agregados"
          max={job.items.length}
          value={added.length}
          className="h-2 w-full accent-rose-600"
        />
        <p className="text-sm">
          {added.length} de {job.items.length} videos agregados
        </p>
      </div>

      {job.error && (
        <p role="alert" className="text-sm text-red-700 dark:text-red-400">
          {errorMessage(job.error, "Algo falló.")}
        </p>
      )}

      {job.status !== "running" && missing.length > 0 && (
        <div className="text-sm">
          <h3 className="font-medium">No se agregaron:</h3>
          <ul className="max-h-48 list-disc overflow-y-auto pl-5">
            {missing.map((item) => (
              <li key={item.videoId}>
                {item.title}
                <span className="text-neutral-600 dark:text-neutral-400">
                  {" — "}
                  {item.status === "pending" ? "Quedó pendiente." : errorMessage(item.error ?? "", "Falló.")}
                </span>
              </li>
            ))}
          </ul>
        </div>
      )}

      {job.status !== "running" && job.oldPlaylistPending && (
        <p className="text-sm">
          La playlist anterior sigue en tu cuenta
          {job.status === "incomplete" ? ". Se borrará cuando la nueva esté completa." : ", sin cambios."}
        </p>
      )}

      {job.playlistId && job.status !== "running" && (
        <a
          href={`https://www.youtube.com/playlist?list=${encodeURIComponent(job.playlistId)}`}
          target="_blank"
          rel="noreferrer"
          className={job.status === "completed" ? primaryButton : secondaryButton}
        >
          Abrir en YouTube
        </a>
      )}

      {job.status === "running" && (
        <button className={secondaryButton} onClick={onHide}>
          Seguir en segundo plano
        </button>
      )}
      {job.status === "incomplete" && job.error !== "playlist_not_found" && (
        <button className={primaryButton} onClick={retry}>
          Reintentar lo que falta ({job.retryCost} unidades)
        </button>
      )}
      {job.status !== "running" && (
        <button className={secondaryButton} onClick={() => onClose(done.map((item) => item.videoId))}>
          {job.status === "completed" ? "Listo" : "Dejarlo así"}
        </button>
      )}
    </div>
  );
}
