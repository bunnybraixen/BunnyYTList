# Production image. For development, docker-compose.yml uses the Node image directly.

# Stage 1: install everything and compile.
FROM node:24-slim AS build
WORKDIR /app
COPY package*.json ./
RUN npm ci
COPY . .
# Next.js reads the address of the API when it compiles, not when it starts.
ARG API_URL=http://api:8080
ENV API_URL=$API_URL
RUN npm run build

# Stage 2: only what is needed to run.
FROM node:24-slim
WORKDIR /app
ENV NODE_ENV=production HOSTNAME=0.0.0.0
COPY --from=build --chown=node:node /app/.next/standalone ./
COPY --from=build --chown=node:node /app/.next/static ./.next/static
COPY --from=build --chown=node:node /app/public ./public
USER node
EXPOSE 3000
CMD ["node", "server.js"]
