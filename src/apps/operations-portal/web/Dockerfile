FROM node:26.15.1-alpine AS build
WORKDIR /web
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM nginxinc/nginx-unprivileged:1.30.6-alpine
# Links the published image to this repo, so that its workflows can update it
LABEL org.opencontainers.image.source=https://github.com/davidderf/downs-shipping-demo
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --chmod=755 write-config.sh /docker-entrypoint.d/40-write-config.sh
COPY --from=build /web/dist /usr/share/nginx/html
# The startup script runs as nginx and replaces only this file
COPY --from=build --chown=nginx:nginx /web/dist/config.js /usr/share/nginx/html/config.js
EXPOSE 8080
