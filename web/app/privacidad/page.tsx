import type { Metadata } from "next";
import Link from "next/link";

export const metadata: Metadata = { title: "Privacidad · BunnyYTList" };

const link = "font-semibold text-accent underline underline-offset-2";

export default function PrivacyPage() {
  return (
    <main className="mx-auto flex max-w-2xl flex-col gap-4 p-4 pt-[calc(1rem+env(safe-area-inset-top))] text-sm leading-6">
      <Link href="/" className={link}>
        ‹ Volver
      </Link>
      <h1 className="text-xl font-extrabold">Privacidad</h1>
      <p>
        BunnyYTList es una app personal que usa los servicios de la API de YouTube. Solo pueden entrar los correos
        que autoriza quien la administra. Al usarla aceptas los{" "}
        <a className={link} href="https://www.youtube.com/t/terms">
          Términos del Servicio de YouTube
        </a>
        . Google explica cómo trata tus datos en su{" "}
        <a className={link} href="https://policies.google.com/privacy">
          Política de Privacidad
        </a>
        .
      </p>

      <h2 className="font-bold">Qué guarda</h2>
      <ul className="list-disc pl-5">
        <li>Tu correo y el identificador de tu cuenta de Google, para reconocerte.</li>
        <li>El permiso que entrega Google, cifrado. Nunca llega al navegador.</li>
        <li>Los canales a los que estás suscrito y sus videos de las últimas 3 semanas.</li>
        <li>Las playlists que pediste crear, durante menos de 30 días, para poder reintentar.</li>
      </ul>
      <p>
        Usa una cookie para mantener tu sesión y guarda en tu navegador los videos marcados y tus preferencias. No
        tiene publicidad ni analítica.
      </p>

      <h2 className="font-bold">Para qué lo usa</h2>
      <p>
        Para mostrarte los videos y para crear o reemplazar playlists cuando tú lo confirmas. No comparte tus datos
        con nadie más que con Google y con los servicios donde está alojada la app.
      </p>

      <h2 className="font-bold">Cómo borrar todo</h2>
      <p>
        El botón “Desconectar y borrar mis datos”, al final de la lista, quita el permiso y borra tus datos en el
        momento. También puedes quitar el permiso desde{" "}
        <a className={link} href="https://myaccount.google.com/permissions">
          tu cuenta de Google
        </a>
        ; en ese caso, los datos de YouTube se borran en menos de 30 días.
      </p>
    </main>
  );
}
