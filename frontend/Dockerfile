# Stage 1: Build Angular 22 (producao)
FROM node:22-alpine AS build
WORKDIR /app

COPY package*.json ./
RUN npm ci

COPY . .
RUN npm run build

# Stage 2: Nginx enxuto servindo SPA
FROM nginx:alpine AS runtime

COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/financeiro-web/browser /usr/share/nginx/html

EXPOSE 80
