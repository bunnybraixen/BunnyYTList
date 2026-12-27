"use client";

import { useEffect, useState } from "react";
import { api, type Channel } from "@/lib/api";

export default function SubscriptionList() {
  const [channels, setChannels] = useState<Channel[] | "error" | null>(null);

  useEffect(() => {
    api<Channel[]>("/subscriptions")
      .then(setChannels)
      .catch(() => setChannels("error"));
  }, []);

  if (channels === "error")
    return <p role="alert" className="py-6 text-sm">No se pudieron cargar tus canales.</p>;
  if (!channels) return <p className="py-6 text-sm">Cargando canales…</p>;
  if (channels.length === 0) return <p className="py-6 text-sm">Todavía no hay canales guardados.</p>;

  const videoCount = channels.reduce((total, channel) => total + channel.videoCount, 0);

  return (
    <section>
      <h2 className="py-1 text-sm text-neutral-600 dark:text-neutral-400">
        {channels.length} {channels.length === 1 ? "canal" : "canales"} · {videoCount} videos en las últimas 3 semanas
      </h2>
      <ul className="divide-y divide-neutral-200 dark:divide-neutral-800">
        {channels.map((channel) => (
          <li key={channel.id} className="flex items-center gap-2 py-1.5 text-sm">
            {/* Tiny remote thumbnail: next/image would add server work for no gain. */}
            {channel.thumbnailUrl && (
              // eslint-disable-next-line @next/next/no-img-element
              <img
                src={channel.thumbnailUrl}
                alt=""
                width={24}
                height={24}
                loading="lazy"
                referrerPolicy="no-referrer"
                className="size-6 rounded-full"
              />
            )}
            <span className="truncate">{channel.title}</span>
            <span className="ml-auto text-neutral-600 tabular-nums dark:text-neutral-400">{channel.videoCount}</span>
          </li>
        ))}
      </ul>
    </section>
  );
}
