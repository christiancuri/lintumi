# syntax=docker/dockerfile:1
# Build context: the repo root.  docker build -f apps/web/Dockerfile .
ARG NODE_VERSION=26.15.1

# The output is the same for every platform: build it on this one.
FROM --platform=$BUILDPLATFORM node:${NODE_VERSION}-slim AS build
ENV HUSKY=0 CI=1
# The same version as "packageManager" in package.json.
RUN npm install --global pnpm@12.29.0
WORKDIR /repo
COPY package.json pnpm-lock.yaml pnpm-workspace.yaml ./
COPY packages/tsconfig/package.json packages/tsconfig/
COPY packages/common/package.json packages/common/
COPY apps/web/package.json apps/web/
RUN pnpm install --frozen-lockfile --filter @lintumi/web...
COPY packages packages
COPY apps/web apps/web
RUN pnpm --filter @lintumi/common run build && pnpm --filter @lintumi/web run build

FROM caddy:2-alpine
COPY apps/web/Caddyfile /etc/caddy/Caddyfile
COPY --from=build /repo/apps/web/dist /srv
USER 1000:1000
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 \
  CMD wget -qO- http://127.0.0.1:8080/healthz || exit 1
