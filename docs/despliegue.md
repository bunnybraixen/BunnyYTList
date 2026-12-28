# Publicar BunnyYTList

Con planes gratuitos, cada parte del `docker-compose.yml` tiene su reemplazo:

| Local | Publicado |
|---|---|
| `web` | Vercel |
| `api` | Render, con `render.yaml` y `api/Dockerfile` |
| `db` | Neon |

Los secretos van solo en Render. Nunca en el código, en un issue ni en un chat.

## 1. Base de datos en Neon

1. En [neon.com](https://neon.com), crea un proyecto en la región **AWS US East 1 (N. Virginia)**,
   cerca de Render.
2. Pulsa **Connect**, desactiva **Connection pooling** y copia los datos.
3. Arma la conexión en el formato de .NET, en una sola línea:

```text
Host=EL_HOST.neon.tech;Database=neondb;Username=neondb_owner;Password=TU_CLAVE;SSL Mode=VerifyFull;GSS Encryption Mode=Disable;Maximum Pool Size=5
```

## 2. Clave de cifrado

Genera una nueva, distinta de la de tu `.env` local:

```bash
docker compose run --rm api dotnet run --no-launch-profile -- generate-key
```

Guárdala en tu gestor de contraseñas. Si la pierdes, solo tendrás que cambiarla y
volver a conectar tu cuenta.

## 3. API en Render

1. En [render.com](https://render.com), elige **New → Blueprint** y conecta este repo.
2. Completa los valores que pide:

| Variable | Valor |
|---|---|
| `ConnectionStrings__Default` | La línea del paso 1 |
| `Google__ClientId` y `Google__ClientSecret` | Los mismos de tu `.env` |
| `AllowedEmails` | Tu correo de Google |
| `PublicUrl` | `https://bunnyytlist.vercel.app` (se corrige en el paso 4 si cambia) |
| `DataProtectionCert` | La clave del paso 2 |

3. Al terminar, copia la dirección del servicio y abre `/api/health` en ella: debe
   cargar una página en blanco, sin error. Las tablas se crean solas al arrancar.

## 4. Sitio en Vercel

1. En [vercel.com](https://vercel.com), elige **Add New → Project** e importa este repo.
2. En **Root Directory** elige `web`.
3. Agrega la variable `API_URL` con la dirección de Render, sin barra al final.
   Por ejemplo, `https://bunnyytlist-api.onrender.com`.
4. Pulsa **Deploy** y copia la dirección que entrega.
5. Si no es `https://bunnyytlist.vercel.app`, corrige `PublicUrl` en Render, sin barra al final.

`API_URL` se lee al compilar: si la cambias, vuelve a desplegar el sitio.

## 5. Google Cloud

1. En **Clientes**, abre tu cliente y agrega la dirección publicada, sin quitar las de `localhost`:
   - Origen: `https://TU_SITIO.vercel.app`
   - URI de redirección: `https://TU_SITIO.vercel.app/api/auth/google/callback`
2. Entra al sitio e inicia sesión. Los cambios de Google pueden tardar unos minutos.

### Evitar que el permiso caduque cada 7 días

Eso pasa solo mientras la app está en **Testing**. Para evitarlo, en **Público** pulsa
**Publicar app**, y después vuelve a iniciar sesión para recibir un permiso nuevo.

- Google mostrará el aviso "Google no verificó esta app". Como la app es tuya, entra
  por **Configuración avanzada → Ir a BunnyYTList**.
- La verificación [no es necesaria](https://support.google.com/cloud/answer/13464323)
  para uso personal con menos de 100 usuarios conocidos.
- Aunque quede publicada, solo entran los correos de `AllowedEmails`.
- Si Google pide una política de privacidad, está en `https://TU_SITIO.vercel.app/privacidad`.

## 6. Instalar en el iPhone

1. Abre el sitio en **Safari**.
2. Pulsa **Compartir → Agregar a inicio**.
3. Abre la app desde el ícono e inicia sesión: puede pedirlo otra vez, porque iOS separa
   la app instalada de Safari.

## Límites de los planes gratuitos

- Render duerme la API tras 15 minutos sin visitas. La primera carga puede tardar cerca
  de un minuto, y la app lo avisa.
- Mientras duerme no sincroniza. Lo hace al despertar, si los datos tienen más de 6 horas.
- Si se duerme mientras crea una playlist, queda incompleta y puedes continuarla con **Reintentar**.
  Deja la app abierta hasta que termine.
- Los datos vencidos se borran al despertar. Si dejas de usar la app, pulsa **Desconectar y
  borrar mis datos** para no guardarlos más de lo que permite YouTube.
- Cada push a `main` vuelve a desplegar la API y el sitio.
