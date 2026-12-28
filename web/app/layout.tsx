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
    { media: "(prefers-color-scheme: light)", color: "#f5f3fa" },
    { media: "(prefers-color-scheme: dark)", color: "#120e1f" },
  ],
  viewportFit: "cover", // use the whole iPhone screen; the env(safe-area-*) paddings avoid the notch
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="es">
      <body className="pr-[env(safe-area-inset-right)] pl-[env(safe-area-inset-left)] font-sans text-ink">
        {children}
      </body>
    </html>
  );
}
