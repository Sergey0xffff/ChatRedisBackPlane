# Chat.Server Dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
EXPOSE 5002

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY ["Chat.Domain/Chat.Domain.csproj", "Chat.Domain/"]
COPY ["Chat.Server/Chat.Server.csproj", "Chat.Server/"]
COPY ["Chat.Contracts/Chat.Contracts.csproj", "Chat.Contracts/"]
COPY ["Chat.Infrastructure/Chat.Infrastructure.csproj", "Chat.Infrastructure/"]
COPY ["Chat.Infrastructure.Mongo/Chat.Infrastructure.Mongo.csproj", "Chat.Infrastructure.Mongo/"]
COPY ["Chat.ServiceDefaults/Chat.ServiceDefaults.csproj", "Chat.ServiceDefaults/"]
RUN dotnet restore "Chat.Server/Chat.Server.csproj"
COPY . .

WORKDIR "/src/Chat.Server"
RUN dotnet build "Chat.Server.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Chat.Server.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS=http://+:5002
ENTRYPOINT ["dotnet", "Chat.Server.dll"]