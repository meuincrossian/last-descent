#!/usr/bin/env bash
# Publish the WebGL build in Builds/Web to Cloudflare (Workers static assets, config in wrangler.jsonc).
# Needs a one-time `npx wrangler login`. Prints the live URL.
set -euo pipefail
cd "$(dirname "$0")/.."
[ -f Builds/Web/index.html ] || { echo "No web build in Builds/Web (run RemoteRunner.BuildWebGL first)." >&2; exit 1; }
npx --yes wrangler@4 deploy
