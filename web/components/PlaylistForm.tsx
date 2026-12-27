"use client";

import { useState } from "react";
import { api, errorCode, type PlaylistJob, type PlaylistPreview, type Video } from "@/lib/api";
import { errorMessage } from "@/lib/messages";
import { primaryButton, secondaryButton } from "@/lib/styles";

type Props = {
  videos: Video[];
  onCreated: (jobId: number) => void;
  onCancel: () => void;
  onReconnectNeeded: () => void;
};

const field =
  "mt-1 h-11 w-full rounded-lg border border-neutral-300 bg-transparent px-3 text-base dark:border-neutral-700 dark:bg-neutral-900";

const count = (n: number) => `${n} ${n === 1 ? "video" : "videos"}`;

// Two steps: name and privacy first, then the cost and what will be deleted. Only the second one creates anything.
export default function PlaylistForm({ videos, onCreated, onCancel, onReconnectNeeded }: Props) {
  const [name, setName] = useState("BunnyList");
  const [privacy, setPrivacy] = useState("private");
  const [preview, setPreview] = useState<PlaylistPreview | null>(null);
  const [replaceId, setReplaceId] = useState(""); // "" keeps the existing ones
  const [isBusy, setIsBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // Shared by both steps: blocks the buttons and shows the error.
  async function run(action: () => Promise<void>) {
    setIsBusy(true);
    setError(null);
    try {
      await action();
    } catch (e) {
      const code = errorCode(e);
      if (code === "reconnect_required") onReconnectNeeded();
      else setError(errorMessage(code, "Algo falló. Intenta de nuevo."));
    } finally {
      setIsBusy(false);
    }
  }

  const loadPreview = () =>
    run(async () => {
      const result = await api<PlaylistPreview>("/playlists/preview", {
        method: "POST",
        body: { name, videoCount: videos.length },
      });
      setReplaceId(result.sameName.length === 1 ? result.sameName[0].id : "");
      setPreview(result);
    });

  const create = () =>
    run(async () => {
      const job = await api<PlaylistJob>("/playlists", {
        method: "POST",
        body: { name, privacy, videoIds: videos.map((v) => v.id), replacePlaylistId: replaceId || null },
      });
      onCreated(job.id);
    });

  const alert = error && (
    <p role="alert" className="text-sm text-red-700 dark:text-red-400">
      {error}
    </p>
  );

  if (!preview)
    return (
      <form
        className="flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault();
          loadPreview();
        }}
      >
        <h2 className="text-lg font-semibold">Crear playlist con {count(videos.length)}</h2>
        <label className="text-sm">
          Nombre
          <input required maxLength={150} value={name} onChange={(e) => setName(e.target.value)} className={field} />
        </label>
        <label className="text-sm">
          Privacidad
          <select value={privacy} onChange={(e) => setPrivacy(e.target.value)} className={field}>
            <option value="private">Privada: solo tú</option>
            <option value="unlisted">Oculta: quien tenga el enlace</option>
            <option value="public">Pública</option>
          </select>
        </label>
        {alert}
        <div className="grid grid-cols-2 gap-3">
          <button type="button" className={secondaryButton} onClick={onCancel}>
            Cancelar
          </button>
          <button className={primaryButton} disabled={isBusy || videos.length === 0}>
            {isBusy ? "Revisando…" : "Continuar"}
          </button>
        </div>
      </form>
    );

  const cost = preview.cost + (replaceId ? preview.replaceCost : 0);
  const quotaLeft = Math.max(0, preview.quotaLimit - preview.quotaUsed);

  return (
    <div className="flex flex-col gap-4">
      <h2 className="text-lg font-semibold break-words">
        ¿Crear “{name.trim()}” con {count(videos.length)}?
      </h2>

      {preview.sameName.length > 0 && (
        <fieldset className="flex flex-col gap-1 text-sm">
          <legend className="pb-1">Ya tienes una playlist con ese nombre:</legend>
          {preview.sameName.map((playlist) => (
            <Option key={playlist.id} value={playlist.id} selected={replaceId} onSelect={setReplaceId}>
              Reemplazarla: se borrará la que tiene {count(playlist.videoCount)}
            </Option>
          ))}
          <Option value="" selected={replaceId} onSelect={setReplaceId}>
            Conservarla y crear otra con el mismo nombre
          </Option>
          {replaceId && (
            <p className="pt-1 text-red-700 dark:text-red-400">
              La anterior se borra al final, cuando la nueva esté lista. No se puede deshacer y su enlace dejará de
              funcionar.
            </p>
          )}
        </fieldset>
      )}

      <p className="text-sm">
        Costo estimado: <strong>{cost}</strong> unidades. Hoy quedan unas {quotaLeft}.
        {cost > quotaLeft && " No alcanza para todos: podrás agregar los que falten cuando se renueve la cuota."}
      </p>

      {alert}
      <div className="grid grid-cols-2 gap-3">
        <button className={secondaryButton} disabled={isBusy} onClick={() => setPreview(null)}>
          Atrás
        </button>
        <button className={primaryButton} disabled={isBusy} onClick={create}>
          {isBusy ? "Creando…" : replaceId ? "Reemplazar" : "Crear"}
        </button>
      </div>
    </div>
  );
}

type OptionProps = { value: string; selected: string; onSelect: (value: string) => void; children: React.ReactNode };

function Option({ value, selected, onSelect, children }: OptionProps) {
  return (
    <label className="flex min-h-11 items-center gap-3 rounded-lg border border-neutral-300 px-3 py-2 has-checked:border-rose-700 dark:border-neutral-700">
      <input
        type="radio"
        name="replace"
        checked={selected === value}
        onChange={() => onSelect(value)}
        className="size-4 shrink-0 accent-rose-600"
      />
      {children}
    </label>
  );
}
