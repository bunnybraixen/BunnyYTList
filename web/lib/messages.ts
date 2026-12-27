// Text for each error code of the backend.
const messages: Record<string, string> = {
  quota_exceeded: "Se agotó la cuota diaria de YouTube. Se renueva a medianoche, hora del Pacífico.",
  youtube_unavailable: "YouTube no respondió. Intenta de nuevo en unos minutos.",
  reconnect_required: "Google pide que vuelvas a conectar tu cuenta.",
  video_unavailable: "El video fue borrado o es privado.",
  playlist_not_found: "La playlist ya no existe en YouTube. Déjalo así y crea otra.",
  channel_required: "Tu cuenta no tiene un canal de YouTube, y hace falta uno para crear playlists.",
  already_running: "Ya se está creando otra playlist. Espera a que termine.",
  invalid_name: "Escribe un nombre de hasta 150 caracteres, sin < ni >.",
  invalid_video_count: "Puedes agregar hasta 200 videos por playlist.",
  invalid_replacement: "La playlist que ibas a reemplazar cambió. Vuelve atrás y revisa.",
};

export const errorMessage = (code: string, fallback: string) => messages[code] ?? fallback;
