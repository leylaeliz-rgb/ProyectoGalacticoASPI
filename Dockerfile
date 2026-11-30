# ---------- Etapa 1: compilar (imagen con el SDK, pesada, se descarta) ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Se copia primero solo el .csproj: mientras no cambien las dependencias,
# Docker reutiliza la capa de "dotnet restore" desde la caché.
COPY ProyectoGalactico.csproj ./
RUN dotnet restore

# Ahora sí se copia el resto del código y se publica.
COPY . .
RUN dotnet publish ProyectoGalactico.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- Etapa 2: ejecutar (imagen con solo el runtime, liviana) ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080

# Carpeta de logs de Serilog, con permisos para el usuario no-root de la imagen
RUN mkdir -p /app/logs && chown $APP_UID /app/logs

# Solo se copia el resultado de la publicación, sin código fuente ni SDK
COPY --from=build /app/publish .

USER $APP_UID
EXPOSE 8080

HEALTHCHECK --interval=15s --timeout=5s --start-period=30s --retries=3 \
  CMD bash -c 'exec 3<>/dev/tcp/127.0.0.1/8080 && printf "GET /health HTTP/1.0\r\nHost: localhost\r\n\r\n" >&3 && grep -q Healthy <&3'

ENTRYPOINT ["dotnet", "ProyectoGalactico.dll"]
