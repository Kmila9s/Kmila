# syntax=docker/dockerfile:1
# Kmila.Wasm — static Blazor WebAssembly demo image.
#
# The build context MUST be the repo root: Kmila.Wasm -> Kmila.Shared ->
# ../../../{Core,Debugger,Interpreter,LibraryCompiler,Parser,TimeMachine}. Build with:
#
#   docker build -f App/Kmila/Kmila.Wasm/deploy/Dockerfile -t kmila-wasm:latest .
#
# The result is a ~tiny nginx image serving pure static files — no runtime,
# no volume, no SignalR, no database on the server. Everything runs in the
# visitor's browser and persists in their IndexedDB.

# Multi-arch (linux/amd64 + linux/arm64): the Wasm output is static files, the
# same for every target, so the build stage runs once on the builder's platform
# and only the nginx stage (COPY only, nothing emulated) is per-architecture.

# ── build stage ──────────────────────────────────────────────────────────────
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build

# Blazor WASM relinks a native e_sqlite3 into the wasm (so SQLite runs in the
# browser); that native step needs the wasm-tools workload. It also produces
# the AOT/trimmed, size-optimized assets a public demo wants.
RUN dotnet workload install wasm-tools

# The native wasm relink (e_sqlite3 -> wasm via Emscripten) invokes `python`,
# which the dotnet SDK image doesn't ship. Provide it (as `python`, not just python3).
RUN apt-get update && apt-get install -y --no-install-recommends python3 \
    && ln -sf /usr/bin/python3 /usr/local/bin/python \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /src
COPY . .

# -p:KmilaWasm=true strips the ASP.NET Core server flavor from Kmila.Shared and
# the engine graph (it also auto-trips on the browser-wasm RID, but we pass it
# explicitly). Publish the .csproj, never a .sln, so no MAUI workload is pulled.
RUN dotnet publish "App/Kmila/Kmila.Wasm/Kmila.Wasm.csproj" \
        -c Release -o /app/publish -f net10.0 \
        -p:TargetFrameworks=net10.0 -p:KmilaWasm=true

# ── runtime stage — static file server only ─────────────────────────────────
FROM nginx:alpine AS runtime
ARG VERSION=dev
LABEL org.opencontainers.image.source="https://github.com/Kmila9s/Kmila" \
      org.opencontainers.image.url="https://kmila.com.mx" \
      org.opencontainers.image.licenses="MIT" \
      org.opencontainers.image.version="$VERSION" \
      org.opencontainers.image.title="kmila-wasm" \
      org.opencontainers.image.description="Kmila: learn and debug HDL without an FPGA (static WebAssembly demo)"
COPY --from=build /app/publish/wwwroot /usr/share/nginx/html
COPY App/Kmila/Kmila.Wasm/deploy/nginx.conf /etc/nginx/conf.d/default.conf
EXPOSE 80
# 127.0.0.1, not localhost: that is ::1 for this image's wget, and nginx.conf listens on IPv4 only (it always said "unhealthy").
HEALTHCHECK --interval=30s --timeout=3s --retries=3 \
    CMD wget -qO- http://127.0.0.1/ >/dev/null 2>&1 || exit 1
