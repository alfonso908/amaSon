# Imagen de la API de amaSon para Render (u otro alojamiento con Docker).
# Se construye desde la carpeta app-dotnet:  docker build -t amason-api .
# Los secretos (conexión MySQL, Jwt:Key, clave de OpenRouteService) NO van aquí:
# se ponen como variables de entorno en Render.

# 1. Compilar y publicar
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS compilar
WORKDIR /src
COPY global.json ./
COPY src/AmaSon.Shared/AmaSon.Shared.csproj src/AmaSon.Shared/
COPY src/AmaSonApi/AmaSonApi.csproj src/AmaSonApi/
RUN dotnet restore src/AmaSonApi/AmaSonApi.csproj
COPY src/AmaSon.Shared/ src/AmaSon.Shared/
COPY src/AmaSonApi/ src/AmaSonApi/
RUN dotnet publish src/AmaSonApi/AmaSonApi.csproj -c Release -o /app --no-restore

# 2. Imagen final, solo con lo necesario para ejecutar
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=compilar /app .
ENV ASPNETCORE_ENVIRONMENT=Production
USER $APP_UID
ENTRYPOINT ["dotnet", "AmaSonApi.dll"]
