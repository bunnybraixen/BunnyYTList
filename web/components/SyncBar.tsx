"use client";

import { useEffect, useEffectEvent, useState } from "react";
import { api, errorCode, type SyncStatus } from "@/lib/api";
import { formatDateTime } from "@/lib/dates";
import { errorMessage } from "@/lib/messages";
import { wait } from "@/lib/wait";

type Props = { onSynced: () => void; onReconnectNeeded: () => void };

export default function SyncBar({ onSynced, onReconnectNeeded }: Props) {
  const [status, setStatus] = useState<SyncStatus | null>(null);
  const [failed, setFailed] = useState(false);
  // Every change of "request" starts a new sync. The first one runs only if the data is old.
  const [request, setRequest] = useState({ onlyIfStale: true });

  // Effect Events read the latest props without restarting the effect when they change.
  const synced = useEffectEvent(onSynced);
  const reconnectNeeded = useEffectEvent(onReconnectNeeded);

  useEffect(() => {
    let cancelled = false; // true when the component goes away or another sync starts

    async function run() {
      try {
        await api(`/sync?onlyIfStale=${request.onlyIfStale}`, { method: "POST" });

        setFailed(false);
        let didWait = false;
        while (!cancelled) {
          const current = await api<SyncStatus>("/sync");
          if (cancelled) return;
          setStatus(current);

          if (!current.isRunning) {
            if (current.error === "reconnect_required") reconnectNeeded();
            else if (didWait) synced();
            return;
          }

          didWait = true;
          await wait(1500);
        }
      } catch (e) {
        if (cancelled) return;
        if (errorCode(e) === "reconnect_required") reconnectNeeded();
        else setFailed(true);
      }
    }

    run();
    return () => {
      cancelled = true;
    };
  }, [request]);

  // An installed app is often resumed instead of opened again, so check the data then too.
  useEffect(() => {
    const onVisible = () => {
      if (document.visibilityState === "visible") setRequest({ onlyIfStale: true });
    };
    document.addEventListener("visibilitychange", onVisible);
    return () => document.removeEventListener("visibilitychange", onVisible);
  }, []);

  function syncNow() {
    setFailed(false);
    setStatus((s) => s && { ...s, isRunning: true });
    setRequest({ onlyIfStale: false });
  }

  const isBusy = !failed && (status === null || status.isRunning);
  const error = failed
    ? "No se pudo contactar al servidor."
    : status?.error && !isBusy && errorMessage(status.error, "La sincronización falló.");

  return (
    <section className="border-y border-neutral-200 px-3 text-xs text-neutral-600 dark:border-neutral-800 dark:text-neutral-400">
      <div className="flex items-center justify-between gap-3">
        <span role="status">
          {isBusy
            ? "Sincronizando…"
            : status?.lastSyncedAt
              ? `Actualizado ${formatDateTime(status.lastSyncedAt)}`
              : "Sin sincronizar"}
          {status && ` · Cuota ${status.quotaUsed} de ${status.quotaLimit}`}
        </span>
        <button className="py-2 underline disabled:opacity-50" disabled={isBusy} onClick={syncNow}>
          Sincronizar
        </button>
      </div>
      {error && (
        <p role="alert" className="pb-1 text-red-700 dark:text-red-400">
          {error}
        </p>
      )}
    </section>
  );
}
