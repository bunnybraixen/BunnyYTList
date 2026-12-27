import type { Metadata, Viewport } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "BunnyYTList",
  description: "Tus suscripciones de YouTube en texto compacto",
};

export const viewport: Viewport = {
  colorScheme: "light dark",
  viewportFit: "cover", // use the whole iPhone screen; the env(safe-area-*) paddings avoid the notch
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="es">
      <body className="bg-white text-neutral-900 dark:bg-neutral-950 dark:text-neutral-100">
        {children}
      </body>
    </html>
  );
}
