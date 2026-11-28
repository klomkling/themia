# Measurement image for the Typst spike. Context = `dotnet publish` output of the spike (framework-dependent).
# Built like the deploy runtime image (ezy-assets docker/api-runtime.Dockerfile): aspnet:10.0 + Google Chrome stable (amd64).
# On an arm64 host build with `--platform linux/amd64` (emulated): absolute times are then indicative only.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG TARGETARCH
RUN apt-get update && apt-get install -y --no-install-recommends wget xz-utils curl ca-certificates time \
    && wget -q -O /tmp/google-chrome.deb https://dl.google.com/linux/direct/google-chrome-stable_current_amd64.deb \
    && apt-get install -y --no-install-recommends /tmp/google-chrome.deb && rm -f /tmp/google-chrome.deb \
    && rm -rf /var/lib/apt/lists/*
# typst v0.15.1 publishes no checksum file: these SHA-256 values are pinned here (cross-checked against the GitHub asset digest).
ENV TYPST_SHA256_amd64=a6d077d0a95eed5a2eba715b2dae06be954f624ccbf85758a03f389ded33118c \
    TYPST_SHA256_arm64=5aa8d74a3d906e60ea12a66ac2f37f8eef1b14cbad7182a745e393a10c23dcee
RUN set -eu; \
    case "$TARGETARCH" in amd64) t=x86_64-unknown-linux-musl; sum=$TYPST_SHA256_amd64;; arm64) t=aarch64-unknown-linux-musl; sum=$TYPST_SHA256_arm64;; *) exit 1;; esac; \
    curl -fsSL -o /tmp/typst.tar.xz "https://github.com/typst/typst/releases/download/v0.15.1/typst-$t.tar.xz"; \
    echo "$sum  /tmp/typst.tar.xz" | sha256sum -c -; \
    tar -xJf /tmp/typst.tar.xz -C /tmp; install -m 0755 "/tmp/typst-$t/typst" /usr/local/bin/typst; rm -rf /tmp/typst*
WORKDIR /app
COPY . .
ENV TYPST_PATH=/usr/local/bin/typst CHROMIUM_PATH=/usr/bin/google-chrome-stable
ENV TYPST_VERSION="typst 0.15.1 (9dfd3a08)"
