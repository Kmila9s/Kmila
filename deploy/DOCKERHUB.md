![Kmila — Write, simulate and debug HDL without an FPGA](https://github.com/Kmila9s/Kmila/raw/main/docs/assets/banner-en.png)

**[Website](https://kmila.com.mx)** · **[Browser demo](https://kmila.com.mx/demo)** · **[Source code](https://github.com/Kmila9s/Kmila)** · **[User manual](https://github.com/Kmila9s/Documentation/releases)** · [Español ↓](#en-español)

Kmila is a local-first lab for hardware description languages. Write VHDL, simulate it and see what it does: waveforms, an interactive visual FPGA board, the synthesized schematic, step-by-step replay and control-flow diagrams. It also teaches: concept lessons with animated figures, block exercises and auto-graded practice. **No FPGA, no account, no telemetry.**

This image is the **web edition** (Blazor Server). Run it on your laptop, a homelab, a Raspberry Pi or a classroom server, and open it from any browser.

![Kmila web edition](https://github.com/Kmila9s/Kmila/raw/main/docs/assets/screenshot.png)

## Quick start

```bash
docker run -d --name kmila -p 8080:8080 -v kmila-data:/data --restart unless-stopped kmila9s/kmila:latest
```

Then open **http://localhost:8080**.

### With Docker Compose

```yaml
services:
  kmila:
    image: kmila9s/kmila:latest
    container_name: kmila
    ports:
      - "8080:8080"
    volumes:
      - kmila-data:/data
    restart: unless-stopped

volumes:
  kmila-data:
```

```bash
docker compose up -d        # start
docker compose logs -f      # follow logs
docker compose pull && docker compose up -d   # update to the newest release
docker compose down         # stop (your data is kept)
```

## Tags

| Tag | Meaning |
|---|---|
| `latest` | Newest release |
| `3.2.5` | A fixed release; it never changes |

Both platforms, **linux/amd64** and **linux/arm64** (Raspberry Pi 4/5, Apple Silicon, ARM servers), are published under every tag; Docker picks the right one automatically.

## Your data

Everything the app saves lives in the volume mounted at **`/data`**: the SQLite database (projects, progress), imported FPGA, dictionary and library packs, the compiled-library cache and the data-protection keys. It survives restarts, updates and `docker compose down`. To wipe it: `docker volume rm kmila-data` (or `docker compose down -v`).

The container runs as a **non-root** user and includes a health check (`docker ps` shows `healthy` once it is ready, usually within a minute).

## Configuration

| Variable | Default | Purpose |
|---|---|---|
| `ASPNETCORE_URLS` | `http://+:8080` | Address and port inside the container |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` | Trust `X-Forwarded-*` from a reverse proxy |
| `TZ` | unset (UTC) | Time zone for logs and timestamps |

To use another host port, change only the left side: `-p 9000:8080`.

## Behind HTTPS

Kmila's web edition keeps a **WebSocket** (SignalR) open per browser tab, so your reverse proxy **must allow WebSocket upgrades** and long-lived connections. Caddy does it by default:

```yaml
  caddy:
    image: caddy:2
    restart: unless-stopped
    ports: ["80:80", "443:443"]
    command: caddy reverse-proxy --from kmila.example.com --to kmila:8080
```

With Nginx, add `proxy_http_version 1.1;`, `proxy_set_header Upgrade $http_upgrade;` and `proxy_set_header Connection "upgrade";`.

## Build it yourself

The image is built from the public repositories with the recipe in [`deploy/`](https://github.com/Kmila9s/Kmila/tree/main/deploy). The step-by-step guide (Docker Compose from source, native build, systemd service) is at **[kmila.com.mx/download#docker](https://kmila.com.mx/download#docker)**.

## Accuracy

Kmila is checked against **GHDL**: an accuracy bench simulates every case in both simulators and compares the waveforms strictly, and every practice exercise is validated the same way.

---

## En español

Kmila es un laboratorio local para lenguajes de descripción de hardware: escribe VHDL, simúlalo y mira qué hace (formas de onda, tarjeta FPGA visual, esquemático sintetizado, repetición paso a paso y diagramas de flujo), con lecciones, ejercicios por bloques y prácticas con calificación automática. **Sin FPGA, sin cuenta y sin telemetría.** Esta imagen es la **versión web**.

```bash
docker run -d --name kmila -p 8080:8080 -v kmila-data:/data --restart unless-stopped kmila9s/kmila:latest
```

Abre **http://localhost:8080**. Tus datos (proyectos, progreso y paquetes importados) quedan en el volumen **`kmila-data`** montado en `/data`: sobreviven a reinicios y actualizaciones. Para actualizar: `docker pull kmila9s/kmila:latest` y vuelve a crear el contenedor, o `docker compose pull && docker compose up -d`.

Funciona en **amd64 y arm64** (incluida la Raspberry Pi). Guía completa (Compose, compilarla tú mismo desde GitHub, HTTPS): **[kmila.com.mx/download#docker](https://kmila.com.mx/download#docker)**.

---

Kmila is an IPN ESCOM degree project (TT 2026-B059). MIT licensed.
