# Imagen de la API de amaSon para Render (u otro alojamiento con Docker).
# Se construye desde la raíz: docker build -f app-dotnet/Dockerfile -t amason-api .
# Los secretos (conexión MySQL, Jwt:Key, clave de OpenRouteService) NO van aquí:
# se ponen como variables de entorno en Render.

# 1. Compilar y publicar
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS compilar
WORKDIR /src/app-dotnet
COPY app-dotnet/global.json ./
COPY app-dotnet/src/AmaSon.Shared/AmaSon.Shared.csproj src/AmaSon.Shared/
COPY app-dotnet/src/AmaSonApi/AmaSonApi.csproj src/AmaSonApi/
RUN dotnet restore src/AmaSonApi/AmaSonApi.csproj
COPY app-dotnet/src/AmaSon.Shared/ src/AmaSon.Shared/
COPY app-dotnet/src/AmaSonApi/ src/AmaSonApi/
COPY backend/AmaSon.Infraestructura/Correo/ /src/backend/AmaSon.Infraestructura/Correo/
RUN dotnet publish src/AmaSonApi/AmaSonApi.csproj -c Release -o /app --no-restore

# 2. Imagen final, solo con lo necesario para ejecutar
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=compilar /app .
ENV ASPNETCORE_ENVIRONMENT=Production
USER $APP_UID
ENTRYPOINT ["dotnet", "AmaSonApi.dll"]
