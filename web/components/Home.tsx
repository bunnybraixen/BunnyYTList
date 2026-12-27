"use client";

import { useEffect, useState } from "react";
import SubscriptionList from "@/components/SubscriptionList";
import SyncBar from "@/components/SyncBar";
import { api, ApiError, type Me } from "@/lib/api";

const loginErrors: Record<string, string> = {
  not_allowed: "Ese correo no está en la lista de personas autorizadas.",
  missing_permission: "Falta el permiso de YouTube. Márcalo en la pantalla de Google.",
  login_failed: "No se pudo iniciar sesión. Intenta de nuevo.",
};

type Session = Me | "loading" | "anonymous" | "error";

export default function Home({ loginError }: { loginError?: string }) {
  const [session, setSession] = useState<Session>("loading");
  const [syncCount, setSyncCount] = useState(0);

  useEffect(() => {
    api<Me>("/me")
      .then(setSession)
      .catch((e) =>
        setSession(e instanceof ApiError && e.status === 401 ? "anonymous" : "error"),
      );
  }, []);

  async function logout() {
    try {
      await api("/auth/logout", "POST");
      setSession("anonymous");
    } catch {
      alert("No se pudo cerrar la sesión. Intenta de nuevo.");
    }
  }

  async function disconnect() {
    if (!confirm("Se quitará el permiso de Google y se borrarán tus datos de esta app. ¿Continuar?")) return;
    try {
      await api("/auth/connection", "DELETE");
      setSession("anonymous");
    } catch {
      alert("No se pudo desconectar. Intenta de nuevo.");
    }
  }

  if (session === "loading") return <p className="p-4 text-sm">Cargando…</p>;

  if (session === "error")
    return <p className="p-4 text-sm">El servidor no responde. Recarga la página en unos segundos.</p>;

  if (session === "anonymous")
    return (
      <main className="mx-auto flex min-h-dvh max-w-sm flex-col justify-center gap-4 p-6">
        <h1 className="text-2xl font-semibold">BunnyYTList</h1>
        <p className="text-sm">Tus suscripciones de YouTube en texto compacto.</p>
        {loginError && (
          <p role="alert" className="text-sm text-red-700 dark:text-red-400">
            {loginErrors[loginError] ?? loginErrors.login_failed}
          </p>
        )}
        <LoginLink>Entrar con Google</LoginLink>
      </main>
    );

  return (
    <main className="mx-auto max-w-2xl p-3">
      <header className="flex items-center justify-between gap-3 pb-2">
        <h1 className="font-semibold">BunnyYTList</h1>
        <div className="flex min-w-0 items-center gap-3 text-sm">
          <span className="truncate text-neutral-600 dark:text-neutral-400">{session.email}</span>
          <button className="py-2 underline" onClick={logout}>
            Salir
          </button>
        </div>
      </header>

      {session.needsReconnect ? (
        <div className="flex flex-col gap-3 py-6">
          <p className="text-sm">El permiso de Google caducó. Vuelve a conectar tu cuenta para seguir.</p>
          <LoginLink>Volver a conectar</LoginLink>
        </div>
      ) : (
        <>
          <SyncBar
            onSynced={() => setSyncCount((count) => count + 1)}
            onReconnectNeeded={() => setSession({ ...session, needsReconnect: true })}
          />
          {/* A new key makes React create the list again, so it loads the new data. */}
          <SubscriptionList key={syncCount} />
        </>
      )}

      <footer className="py-6 text-sm">
        <button className="py-2 text-red-700 underline dark:text-red-400" onClick={disconnect}>
          Desconectar y borrar mis datos
        </button>
      </footer>
    </main>
  );
}

// A normal link and not a fetch: the browser itself has to travel to Google.
function LoginLink({ children }: { children: React.ReactNode }) {
  return (
    <a
      href="/api/auth/login"
      className="rounded-lg bg-neutral-900 px-4 py-3 text-center font-medium text-white dark:bg-neutral-100 dark:text-neutral-900"
    >
      {children}
    </a>
  );
}
