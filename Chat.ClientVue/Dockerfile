# Chat.ClientVue Dockerfile
FROM node:22-alpine AS build
WORKDIR /app
COPY Chat.ClientVue/package*.json ./
RUN npm ci
COPY Chat.ClientVue/ .
RUN npm run build

FROM nginx:alpine AS final
COPY --from=build /app/dist /usr/share/nginx/html
COPY Chat.Client/nginx.conf /etc/nginx/conf.d/default.conf
EXPOSE 80

