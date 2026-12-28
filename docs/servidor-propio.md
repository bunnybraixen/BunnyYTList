# Publicar BunnyYTList en tu Ubuntu Server

Los tres contenedores corren en tu servidor, y Tailscale les da una dirección HTTPS que
solo abren tus propios dispositivos:

```text
iPhone ──Tailscale (HTTPS)──> servidor ──> web:3000 ──> api ──> db
```

No abres puertos en el router ni necesitas un dominio. A cambio, el iPhone debe tener
Tailscale conectado. Ejecuta todo **en el servidor**, salvo que se indique otra cosa.

## 1. Docker

```bash
docker compose version
```

Si no lo encuentra, instálalo con la [guía oficial para Ubuntu](https://docs.docker.com/engine/install/ubuntu/)
(sección "Install using the apt repository"). Si Docker pide permisos, antepón `sudo`
a los comandos `docker` de esta guía.

## 2. Tailscale

```bash
curl -fsSL https://tailscale.com/install.sh | sh
```

```bash
sudo tailscale up
```

Abre el enlace que muestra e inicia sesión. Luego, en la
[página DNS de la consola](https://login.tailscale.com/admin/dns), activa **MagicDNS** y
**HTTPS Certificates**. El nombre del servidor quedará en un registro público de
certificados: si revela algo personal, cámbialo antes.

En el iPhone, instala Tailscale desde la App Store y entra con la misma cuenta.

```bash
tailscale status --json | grep -m1 DNSName
```

Tu dirección es ese nombre sin el punto final, por ejemplo `https://servidor.tail1234.ts.net`.

## 3. Descargar el código

El repo es privado, así que el servidor necesita una clave de solo lectura:

```bash
ssh-keygen -t ed25519 -f ~/.ssh/bunnyytlist -N ""
```

```bash
cat ~/.ssh/bunnyytlist.pub
```

Copia esa línea en GitHub: repo → **Settings → Deploy keys → Add deploy key**, sin marcar
**Allow write access**. Después:

```bash
git clone -c core.sshCommand="ssh -i ~/.ssh/bunnyytlist" git@github.com:bunnybraixen/BunnyYTList.git
```

```bash
cd BunnyYTList
```

## 4. Configuración

```bash
cp .env.example .env && chmod 600 .env
```

Genera una contraseña para la base:

```bash
openssl rand -hex 24
```

```bash
nano .env
```

| Variable | Valor |
|---|---|
| `GOOGLE_CLIENT_ID` y `GOOGLE_CLIENT_SECRET` | Los mismos del `.env` de tu computador |
| `ALLOWED_EMAILS` | Tu correo de Google |
| `PUBLIC_URL` | La dirección del paso 2, con `https://` y sin barra al final |
| `POSTGRES_PASSWORD` | La contraseña recién generada. Ponla antes del primer arranque |

Deja `DATA_PROTECTION_CERT` vacía. Estos dos comandos la generan y la guardan. Ejecútalos
una sola vez: cambiar la clave obliga a volver a conectar la cuenta.

```bash
sed -i '/^DATA_PROTECTION_CERT=/d' .env
```

```bash
printf '\nDATA_PROTECTION_CERT=%s\n' "$(docker compose -f docker-compose.prod.yml run --rm --no-deps -T api generate-key | grep '^MII')" >> .env
```

El segundo tarda unos minutos, porque compila la API. `grep` descarta los mensajes de la
compilación y deja solo la clave. Comprueba que se guardó, sin mostrarla; debe responder `1`:

```bash
grep -c '^DATA_PROTECTION_CERT=MII' .env
```

## 5. Google Cloud

En **Clientes**, abre tu cliente y agrega, sin quitar las de `localhost`:

- Origen: `https://servidor.tail1234.ts.net`
- URI de redirección: `https://servidor.tail1234.ts.net/api/auth/google/callback`

Usa tu dirección real. Google no necesita llegar a tu servidor: es tu navegador el que
vuelve a esa dirección.

Para que el permiso no caduque cada 7 días, sigue
[esta sección](despliegue.md#evitar-que-el-permiso-caduque-cada-7-días).

## 6. Levantar

```bash
docker compose -f docker-compose.prod.yml up -d --build
```

```bash
curl -i http://localhost:3000/api/health
```

Debe responder `200 OK`. Ahora publícala dentro de tu red de Tailscale:

```bash
sudo tailscale serve --bg 3000
```

Abre tu dirección en el iPhone, con Tailscale conectado, e inicia sesión. Para instalarla,
en Safari pulsa **Compartir → Agregar a inicio**.

La app y `tailscale serve` vuelven a arrancar solos si el servidor se reinicia.

## Mantenimiento

Actualizar a la última versión:

```bash
git pull && docker compose -f docker-compose.prod.yml up -d --build
```

Ver los mensajes de la API:

```bash
docker compose -f docker-compose.prod.yml logs api --tail 50
```

Apagarla, sin perder los datos:

```bash
docker compose -f docker-compose.prod.yml down
```

No agregues `-v` a ese comando: borraría la base. Si ocurriera, basta con volver a iniciar
sesión y sincronizar. Las playlists están en YouTube.
