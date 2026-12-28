import type { MetadataRoute } from "next";

// What the phone reads to install the app: name, icon and "standalone", which hides the browser bars.
export default function manifest(): MetadataRoute.Manifest {
  return {
    name: "BunnyYTList",
    short_name: "BunnyYTList",
    description: "Tus suscripciones de YouTube en texto compacto",
    lang: "es",
    start_url: "/",
    display: "standalone",
    background_color: "#be123c",
    theme_color: "#be123c",
    icons: [
      { src: "/icons/icon-192.png", sizes: "192x192", type: "image/png" },
      { src: "/icons/icon-512.png", sizes: "512x512", type: "image/png" },
      // "maskable" lets Android cut the icon into a circle. The drawing fits inside it.
      { src: "/icons/icon-512.png", sizes: "512x512", type: "image/png", purpose: "maskable" },
    ],
  };
}
