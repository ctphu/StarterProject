#!/usr/bin/env bash
# Prints the image reference (image@sha256:...) of the API container that is
# running in an environment right now - or nothing if there is none.
set -euo pipefail
ENVIRONMENT="${1:-}"
case "$ENVIRONMENT" in
  staging|production) ;;
  *) echo "usage: running-image.sh <staging|production>" >&2; exit 2 ;;
esac
cid="$(docker ps -q \
  --filter "label=com.docker.compose.project=devopslab-$ENVIRONMENT" \
  --filter "label=com.docker.compose.service=api" \
  --filter "label=com.docker.compose.oneoff=False" | head -n 1)"
[ -n "$cid" ] || exit 0
img="$(docker inspect --format '{{.Config.Image}}' "$cid")"
if [[ "$img" =~ ^[^@[:space:]]+@sha256:[0-9a-f]{64}$ ]]; then
  printf '%s\n' "$img"
  exit 0
fi
img_id="$(docker inspect --format '{{.Image}}' "$cid")"
digest="$(docker image inspect --format '{{range .RepoDigests}}{{println .}}{{end}}' "$img_id" \
  | grep -E '^[^@[:space:]]+@sha256:[0-9a-f]{64}$' | head -n 1 || true)"
if [ -n "$digest" ]; then
  printf '%s\n' "$digest"
fi