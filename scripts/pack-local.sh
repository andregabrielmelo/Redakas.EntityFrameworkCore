#!/usr/bin/env bash
# Packs this repository's package as <version>-<suffix> into a local feed, to try it in another
# repository before it's published. Usage, from anywhere: scripts/pack-local.sh [suffix]
# (default dev.1). The feed is ~/.nuget/local-feed, or $REDAKAS_LOCAL_FEED.
#
# NuGet keeps every version it restores in its global packages folder and never reads it again
# from the feed, so a version is packed once: for a new try, raise the suffix (dev.2).
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
suffix="${1:-dev.1}"
feed="${REDAKAS_LOCAL_FEED:-$HOME/.nuget/local-feed}"
packages="${NUGET_PACKAGES:-$HOME/.nuget/packages}"

project="$(find "$root/src" -mindepth 2 -maxdepth 2 -name '*.csproj' | head -n 1)"
id="$(basename "$project" .csproj)"
version="$(dotnet msbuild "$project" -getProperty:VersionPrefix)-$suffix"

if [ -d "$packages/${id,,}/$version" ]; then
  echo "$id $version is already in $packages, so a repack would never be used." >&2
  echo "Pass a higher suffix: scripts/pack-local.sh dev.N" >&2
  exit 1
fi

mkdir -p "$feed"
dotnet pack "$project" --configuration Release -p:VersionSuffix="$suffix" --output "$feed"
echo "Packed $id $version into $feed."
