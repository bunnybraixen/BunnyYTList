# BunnyYTList

[English version](README.en.md)

Tus suscripciones de YouTube en texto compacto, para no perderte videos en la
app del celular. Reúne lo publicado en las últimas 3 semanas, lo filtra y crea
una playlist en tu cuenta con los que marques. Lo hice para uso personal y para aprender
C#, .NET y Next.js.

![Lista en modo claro, lista en modo oscuro y confirmación para reemplazar una playlist](docs/screenshot.png)

*Captura con videos ficticios.*

## Qué hace

- Entra con tu cuenta de Google. Solo acepta los correos de una lista configurable.
- Trae los videos de todas tus suscripciones y se sincroniza sola cada 6 horas.
- Filtra por fecha, canal, texto y duración.
- Al tocar un canal, muestra todos sus videos recientes.
- Permite marcar varios videos tocando cualquier parte de la fila.
- Crea una playlist con los videos marcados. Muestra el costo antes de confirmar y
  permite reintentar solo los que fallen.
- Si ya existe una playlist con ese nombre, ofrece reemplazarla.
- Se instala en el iPhone como una app, o se usa desde el navegador. Tiene modo claro y oscuro.

## Arquitectura

```mermaid
flowchart LR
    persona((Persona)) --> web[Frontend<br>Next.js]
    web -->|proxy de /api| api[API<br>ASP.NET Core]
    api --> db[(PostgreSQL)]
    api --> google[Google y YouTube]
```

El navegador solo habla con Next.js y únicamente la API habla con Google, así
que los tokens nunca llegan al navegador.

| Carpeta | Contenido |
|---|---|
| `api/Auth` | Login con Google, lista de correos y cifrado del token |
| `api/Data` | Modelos, `DbContext` y migraciones |
| `api/YouTube` | Cliente de YouTube y conteo de cuota |
| `api/Sync` | Sincronización en segundo plano |
| `api/Videos` | Lista de videos con filtros y paginación |
| `api/Playlists` | Creación de playlists y reintentos |
| `api.tests` | Tests con xUnit |
| `web` | Next.js, TypeScript y Tailwind |

## Cómo ejecutarlo

Necesitas Docker y un cliente OAuth de Google.

### 1. Credenciales de Google

En [Google Cloud](https://console.cloud.google.com):

1. Crea un proyecto y habilita **YouTube Data API v3**.
2. En **Google Auth Platform**, configura la app como externa y agrega tu correo como usuario de prueba.
3. En **Acceso a los datos**, agrega `openid`, `userinfo.email` y `youtube`.
4. Crea un cliente de tipo **Aplicación web** con esta URI de redirección:
   `http://localhost:3000/api/auth/google/callback`

### 2. Configuración

```bash
cp .env.example .env
```

| Variable | Qué poner |
|---|---|
| `GOOGLE_CLIENT_ID` y `GOOGLE_CLIENT_SECRET` | Los del cliente que creaste |
| `ALLOWED_EMAILS` | Correos que pueden entrar, separados por comas |
| `DATA_PROTECTION_CERT` | La clave que genera el comando de abajo |
| `PUBLIC_URL` | La dirección que abres en el navegador |
| `POSTGRES_PASSWORD` | Contraseña de la base local |

```bash
docker compose run --rm api dotnet run --no-launch-profile -- generate-key
```

Copia el texto largo que empieza con `MII` en `DATA_PROTECTION_CERT`. El archivo
`.env` está en `.gitignore` y nunca se sube.

### 3. Levantar

```bash
docker compose up
```

Abre <http://localhost:3000>. La primera vez tarda unos minutos.

### Tests

```bash
docker compose run --rm --workdir /src/api.tests api dotnet test
```

```bash
docker compose run --rm --no-deps web npm test
```

Los de .NET usan un PostgreSQL real, con una base temporal por test. Ninguno
llama a YouTube.

## API

| Endpoint | Descripción |
|---|---|
| `GET /api/auth/login` | Inicia el login con Google |
| `POST /api/auth/logout` | Cierra la sesión |
| `DELETE /api/auth/connection` | Quita el permiso de Google y borra tus datos |
| `GET /api/me` | Usuario actual y si debe volver a conectar |
| `GET /api/subscriptions` | Canales con su cantidad de videos |
| `GET /api/sync` | Estado de la sincronización y cuota usada |
| `POST /api/sync` | Pide una sincronización |
| `GET /api/videos` | Lista con filtros y paginación |
| `POST /api/playlists/preview` | Costo y playlists con el mismo nombre |
| `POST /api/playlists` | Crea una playlist en segundo plano |
| `GET /api/playlists/jobs/{id}` | Avance de la creación |
| `POST /api/playlists/jobs/{id}/retry` | Reintenta lo que falta |

Parámetros de `/api/videos`: `from`, `to`, `channelId`, `q`, `minSeconds` y
`cursor`. Las fechas son días de Chile, ambos incluidos. Por ejemplo:
`/api/videos?from=2026-12-25&to=2026-12-27&minSeconds=181`

## Decisiones técnicas

- **Poca cuota.** No usa `search.list`. Lee la lista de subidas de cada canal y
  se detiene al encontrar un video ya guardado: cerca de 1 unidad por canal.
- **Token cifrado.** El refresh token se guarda cifrado, con una clave que está
  fuera de la base de datos.
- **Sesión segura.** Cookie `HttpOnly` y `SameSite`, `Secure` con HTTPS, y un
  encabezado obligatorio en cada escritura contra CSRF.
- **Un canal con problemas no detiene al resto.** La próxima sincronización lo reintenta.
- **Reemplazo seguro.** Primero crea y llena la playlist nueva, y solo al final borra
  la anterior. Si algo falla, la anterior sigue intacta. También gasta menos cuota
  que vaciarla video por video.
- **Reintentos sin duplicados.** El avance se guarda video a video, y antes de
  reintentar se revisa qué hay ya en la playlist.
- **Paginación con cursor.** No se repiten ni se saltan videos si llega uno nuevo
  mientras lees.
- **Fechas en UTC.** Se muestran y filtran en `America/Santiago`, incluido el
  día en que cambia la hora.
- **Sin capas de más.** Los endpoints usan servicios simples y EF Core directamente.

### Limitaciones conocidas

- YouTube no informa qué videos son Shorts. Se ocultan por duración, así que es aproximado.
- Con la app de Google en modo Testing, el permiso caduca a los 7 días. La guía de despliegue explica cómo evitarlo.
- La cuota que se muestra es un conteo propio. La oficial está en Google Cloud.
- Agregar un video cuesta 50 unidades de las 10.000 diarias: unos 190 videos por día.
- Al reemplazar una playlist, cambia su enlace.
- La búsqueda distingue tildes.
- La app instalada necesita conexión: no guarda videos para verlos sin internet.

## Publicarla

La [guía de despliegue](docs/despliegue.md) explica paso a paso cómo publicarla con los
planes gratuitos de Vercel, Render y Neon, y cómo instalarla en el iPhone.

También puedes usar [tu propio Ubuntu Server](docs/servidor-propio.md), con Docker y Tailscale.

## Uso de los datos

Los datos provienen de la API de YouTube. Los videos se borran a los 21 días de
publicados, y los canales que no se pueden actualizar, antes de los 30, según las
[políticas de YouTube](https://developers.google.com/youtube/terms/developer-policies).
BunnyYTList es un proyecto independiente, sin afiliación ni respaldo de YouTube o Google.

## Autor

BunnyBraixen
