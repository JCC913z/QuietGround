#!/usr/bin/env bash
set -euo pipefail

project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"

for required in dotnet zip sed; do
    if ! command -v "$required" >/dev/null 2>&1; then
        echo "Missing required command: $required" >&2
        exit 1
    fi
done

version="$(sed -nE 's/.*<Version>([^<]+)<\/Version>.*/\1/p' "$project_dir/QuietGround.csproj")"
plugin_version="$(sed -nE 's/.*const string PluginVersion = "([^"]+)";.*/\1/p' "$project_dir/Plugin.cs")"

if [[ ! "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || [[ "$version" != "$plugin_version" ]]; then
    echo "Version must be x.y.z and match in QuietGround.csproj and Plugin.cs." >&2
    exit 1
fi

dotnet build "$project_dir/QuietGround.csproj" -c Release

dll="$project_dir/bin/Release/netstandard2.1/QuietGround.dll"
if [[ ! -f "$dll" ]]; then
    echo "Build output not found: $dll" >&2
    exit 1
fi

mkdir -p "$project_dir/dist"
staging="$(mktemp -d "$project_dir/dist/.package.XXXXXX")"
trap 'rm -rf -- "$staging"' EXIT

plugin_dir="$staging/content/BepInEx/plugins/QuietGround"
mkdir -p "$plugin_dir"
cp -- "$dll" "$plugin_dir/QuietGround.dll"
cp -- "$project_dir/README.md" "$project_dir/CHANGELOG.md" "$plugin_dir/"
if [[ -f "$project_dir/LICENSE" ]]; then
    cp -- "$project_dir/LICENSE" "$plugin_dir/"
fi

archive="$staging/QuietGround-$version.zip"
(
    cd -- "$staging/content"
    zip -qr "$archive" BepInEx
)
destination="$project_dir/dist/QuietGround-$version.zip"
mv -f -- "$archive" "$destination"
echo "Package ready: $destination"
