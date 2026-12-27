"use client";

import { useEffect, useState } from "react";
import { api, ApiError, type Channel } from "@/lib/api";

const errors: Record<string, string> = {
  quota_exceeded: "Se agotó la cuota diaria de YouTube. Se renueva a medianoche, hora del Pacífico.",
  youtube_unavailable: "YouTube no respondió. Intenta de nuevo en unos minutos.",
};

export default function SubscriptionList({ onReconnectNeeded }: { onReconnectNeeded: () => void }) {
  const [channels, setChannels] = useState<Channel[] | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    api<Channel[]>("/subscriptions")
      .then(setChannels)
      .catch((e) => {
        const code = e instanceof ApiError ? e.code : "unknown";
        if (code === "reconnect_required") onReconnectNeeded();
        else setError(errors[code] ?? "No se pudieron cargar tus canales.");
      });
    // Load once, when the list appears.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  if (error) return <p role="alert" className="py-6 text-sm">{error}</p>;
  if (!channels) return <p className="py-6 text-sm">Cargando canales…</p>;
  if (channels.length === 0) return <p className="py-6 text-sm">Esta cuenta no tiene suscripciones.</p>;

  return (
    <section>
      <h2 className="pb-1 text-sm text-neutral-600 dark:text-neutral-400">
        {channels.length} {channels.length === 1 ? "canal" : "canales"}
      </h2>
      <ul className="divide-y divide-neutral-200 dark:divide-neutral-800">
        {channels.map((channel) => (
          <li key={channel.id} className="flex items-center gap-2 py-1.5">
            {/* Tiny remote thumbnail: next/image would add server work for no gain. */}
            {/* eslint-disable-next-line @next/next/no-img-element */}
            {channel.thumbnailUrl && <img src={channel.thumbnailUrl} alt="" width={24} height={24} loading="lazy" referrerPolicy="no-referrer" className="size-6 rounded-full" />}
            <span className="truncate text-sm">{channel.title}</span>
          </li>
        ))}
      </ul>
    </section>
  );
}
