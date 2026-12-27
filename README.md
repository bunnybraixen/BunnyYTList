# BunnyYTList

Tus suscripciones de YouTube en texto compacto, para elegir videos y armar una playlist.

## Desarrollo local

Necesitas Docker Desktop y un cliente OAuth de Google (aplicación web) con esta URI de redirección:
`http://localhost:3000/api/auth/google/callback`

1. Copia `.env.example` a `.env` y completa `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET` y `ALLOWED_EMAILS`.
2. Genera la clave de cifrado y pega el texto largo en `DATA_PROTECTION_CERT`:

   ```bash
   docker compose run --rm api dotnet run --no-launch-profile -- generate-key
   ```

3. Levanta todo y abre http://localhost:3000. La primera vez tarda unos minutos.

   ```bash
   docker compose up
   ```

## Tests

```bash
docker compose run --rm --workdir /src/api.tests api dotnet test
```

```bash
docker compose run --rm --no-deps web npm test
```
