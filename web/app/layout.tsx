import type { Metadata, Viewport } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "BunnyYTList",
  description: "Tus suscripciones de YouTube en texto compacto",
  appleWebApp: { title: "BunnyYTList", statusBarStyle: "default" },
  robots: { index: false }, // a personal app has no place in search engines
};

export const viewport: Viewport = {
  colorScheme: "light dark",
  themeColor: [
    { media: "(prefers-color-scheme: light)", color: "#ffffff" },
    { media: "(prefers-color-scheme: dark)", color: "#0a0a0a" },
  ],
  viewportFit: "cover", // use the whole iPhone screen; the env(safe-area-*) paddings avoid the notch
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="es">
      <body className="bg-white pr-[env(safe-area-inset-right)] pl-[env(safe-area-inset-left)] text-neutral-900 dark:bg-neutral-950 dark:text-neutral-100">
        {children}
      </body>
    </html>
  );
}
