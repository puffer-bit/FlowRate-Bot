# The SDK runs on the machine that builds and publishes for the target architecture: an arm64 image is built on x64
# without emulating the compiler
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src
COPY . .
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish Bot/Bot.Worker/Bot.Worker.csproj -c Release -a $TARGETARCH --self-contained false -o /out \
        -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0
# Links the image on ghcr.io to the repository
LABEL org.opencontainers.image.source=https://github.com/puffer-bit/FlowRate-Bot
# SkiaSharp, which prepares the avatar, needs fontconfig and FreeType; the .NET runtime images lack them
RUN apt-get update && apt-get install -y --no-install-recommends libfontconfig1 libfreetype6 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /out .
RUN mkdir -p /data && chown app:app /data
ENV DOTNET_ENVIRONMENT=Production \
    Storage__Directory=/data
USER app
ENTRYPOINT ["dotnet", "FlowRateBot.dll"]
