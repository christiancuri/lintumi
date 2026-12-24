# syntax=docker/dockerfile:1
# Build context: the repo root.  docker build -f apps/api/Dockerfile .
ARG NODE_VERSION=26.15.1

FROM node:${NODE_VERSION}-slim AS build
ENV HUSKY=0 CI=1
# The same version as "packageManager" in package.json.
RUN npm install --global pnpm@12.29.0
WORKDIR /repo
# Manifests first: this layer is only made again when dependencies change.
COPY package.json pnpm-lock.yaml pnpm-workspace.yaml ./
COPY packages/tsconfig/package.json packages/tsconfig/
COPY packages/common/package.json packages/common/
COPY apps/api/package.json apps/api/
RUN pnpm install --frozen-lockfile --filter @lintumi/api...
COPY packages packages
COPY apps/api apps/api
RUN pnpm --filter @lintumi/common run build
# A self-contained production tree: workspace packages are copied, not linked.
RUN pnpm --filter @lintumi/api deploy --prod --legacy /out

FROM node:${NODE_VERSION}-slim
ENV NODE_ENV=production PORT=3100 TZ=UTC
WORKDIR /app
COPY --from=build --chown=node:node /out/package.json ./
COPY --from=build --chown=node:node /out/node_modules ./node_modules
COPY --from=build --chown=node:node /out/src ./src
USER node
EXPOSE 3100
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
  CMD ["node", "-e", "fetch(`http://127.0.0.1:${process.env.PORT}/health`).then((r) => process.exit(r.ok ? 0 : 1), () => process.exit(1))"]
CMD ["node", "src/main.ts"]
