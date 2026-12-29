FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY BadmintonChatbot.csproj ./
RUN dotnet restore BadmintonChatbot.csproj

COPY src/ ./src/
COPY public/ ./public/
RUN dotnet publish BadmintonChatbot.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish ./
RUN mkdir -p /app/data

ENV PORT=8080
ENV DATA_DIR=/app/data
ENV PUBLIC_DIR=/app/public

EXPOSE 8080

ENTRYPOINT ["dotnet", "BadmintonChatbot.dll"]
