#!/usr/bin/env bash
# Baut das Image eines Dienstes (api oder web) und lädt es mit Versions-Tag nach ghcr.io (Aufruf aus .github/workflows/release-images.yml).
#   scripts/container-image.sh <api|web> <version> <true|false>   (dritter Wert: auch als latest taggen)
# Ohne weitere Angabe wird nur gebaut. Hochgeladen wird nur mit AISPA_IMAGE_PUSH=true (setzt allein der Workflow release-images.yml).
# Lokal bauen: bash scripts/container-image.sh api 0.0.0-test false
set -euo pipefail

service="${1:?Dienst fehlt (api oder web)}"
version="${2:?Version fehlt}"
latest="${3:-false}"
registry="${AISPA_IMAGE_REGISTRY:-ghcr.io/vompa}"
push="${AISPA_IMAGE_PUSH:-false}"

case "$service" in
  api | web) ;;
  *) echo "Unbekannter Dienst: $service" >&2; exit 2 ;;
esac

image="${registry}/aispa-studio-${service}"
tags=(-t "${image}:${version}")
if [[ "$latest" == "true" ]]; then tags+=(-t "${image}:latest"); fi

# Das Quell-Label verknüpft das Paket in ghcr.io mit dem Repository.
docker build -f "docker/${service}.Dockerfile" \
  --label "org.opencontainers.image.source=https://github.com/vompa/aispa-studio" \
  --label "org.opencontainers.image.version=${version}" \
  --label "org.opencontainers.image.revision=${GITHUB_SHA:-unknown}" \
  --label "org.opencontainers.image.licenses=MIT" \
  "${tags[@]}" .

if [[ "$push" == "true" ]]; then
  docker push "${image}:${version}"
  if [[ "$latest" == "true" ]]; then docker push "${image}:latest"; fi
fi
