# Chat.Auth Dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
EXPOSE 5000

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY ["Chat.Domain/Chat.Domain.csproj", "Chat.Domain/"]
COPY ["Chat.Infrastructure/Chat.Infrastructure.csproj", "Chat.Infrastructure/"]
COPY ["Chat.Infrastructure.Mongo/Chat.Infrastructure.Mongo.csproj", "Chat.Infrastructure.Mongo/"]
COPY ["Chat.ServiceDefaults/Chat.ServiceDefaults.csproj", "Chat.ServiceDefaults/"]
COPY ["Chat.Auth/Chat.Auth.csproj", "Chat.Auth/"]
RUN dotnet restore "Chat.Auth/Chat.Auth.csproj"
COPY . .

WORKDIR "/src/Chat.Auth"
RUN dotnet build "Chat.Auth.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Chat.Auth.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS=http://+:5000
ENTRYPOINT ["dotnet", "Chat.Auth.dll"]