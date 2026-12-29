FROM node:24.18.0-bookworm-slim AS build
WORKDIR /src
COPY . .
RUN npm install -g pnpm@12.31.0 && pnpm install --frozen-lockfile
RUN NEXT_TELEMETRY_DISABLED=1 DOCKER_BUILD=1 pnpm build

FROM node:24.18.0-bookworm-slim
WORKDIR /app
ENV NODE_ENV=production HOSTNAME=0.0.0.0 PORT=3000
COPY --from=build --chown=node:node /src/apps/web/.next/standalone ./
COPY --from=build /src/apps/web/.next/static ./apps/web/.next/static
USER node
CMD ["node", "apps/web/server.js"]
