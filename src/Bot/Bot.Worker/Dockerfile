# The SDK runs on the machine that builds and publishes for the target architecture: an arm64 image is built on x64
# without emulating the compiler
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src
COPY . .
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish Bot/Bot.Worker/Bot.Worker.csproj -c Release -a $TARGETARCH --self-contained false -o /out \
        -p:UseAppHost=false

# yt-dlp for the links of YouTube, VK and the like (Music:YtDlp), and Deno, which yt-dlp needs for YouTube: standalone
# builds for the target architecture, fetched on the build machine. "latest" or a release tag, such as
# --build-arg YTDLP_VERSION=2026.11.20; yt-dlp follows the sites, so a newer image is the fix when one breaks
FROM --platform=$BUILDPLATFORM debian:bookworm-slim AS tools
ARG TARGETARCH
ARG YTDLP_VERSION=latest
ARG DENO_VERSION=latest
RUN apt-get update && apt-get install -y --no-install-recommends ca-certificates curl unzip \
    && rm -rf /var/lib/apt/lists/*
RUN set -eu; \
    case "$TARGETARCH" in \
        amd64) ytdlp=yt-dlp_linux; deno=deno-x86_64-unknown-linux-gnu.zip ;; \
        arm64) ytdlp=yt-dlp_linux_aarch64; deno=deno-aarch64-unknown-linux-gnu.zip ;; \
        *) echo "no yt-dlp for $TARGETARCH" >&2; exit 1 ;; \
    esac; \
    release() { [ "$2" = latest ] && echo "https://github.com/$1/releases/latest/download" \
        || echo "https://github.com/$1/releases/download/$2"; }; \
    mkdir /tools; \
    curl -fsSL -o /tools/yt-dlp "$(release yt-dlp/yt-dlp "$YTDLP_VERSION")/$ytdlp"; \
    curl -fsSL -o /tmp/deno.zip "$(release denoland/deno "$DENO_VERSION")/$deno"; \
    unzip -q /tmp/deno.zip -d /tools; \
    chmod 755 /tools/yt-dlp /tools/deno

FROM mcr.microsoft.com/dotnet/runtime:10.0
# Links the image on ghcr.io to the repository
LABEL org.opencontainers.image.source=https://github.com/puffer-bit/FlowRate-Bot
# SkiaSharp, which prepares the avatar, needs fontconfig and FreeType; the .NET runtime images lack them
RUN apt-get update && apt-get install -y --no-install-recommends libfontconfig1 libfreetype6 \
    && rm -rf /var/lib/apt/lists/*
COPY --from=tools /tools/ /usr/local/bin/
WORKDIR /app
COPY --from=build /out .
RUN mkdir -p /data && chown app:app /data
ENV DOTNET_ENVIRONMENT=Production \
    Storage__Directory=/data
USER app
ENTRYPOINT ["dotnet", "FlowRateBot.dll"]
