#!/usr/bin/env bash
# Deterministically assemble the GitHub Pages static showcase bundle (_site/).
# Requires only .NET SDK (with wasm-tools-net10 unless --skip-publish) and Bash.
# Usage: tools/assemble-pages.sh [--output <dir>] [--base-url <url>] [--skip-publish]
set -euo pipefail

output_dir="_site"
base_url="https://peterblazejewicz.github.io/blazejewicz.a2ui"
skip_publish=false
expected_config='{"allowedOrigins":["https://a2ui-project.github.io"]}'

usage() {
  echo "Usage: tools/assemble-pages.sh [--output <dir>] [--base-url <url>] [--skip-publish]"
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --output)
      if [[ $# -lt 2 || -z "${2:-}" ]]; then
        echo "assemble-pages: --output requires a non-empty path" >&2
        exit 2
      fi
      output_dir="$2"
      shift
      ;;
    --base-url)
      if [[ $# -lt 2 || -z "${2:-}" ]]; then
        echo "assemble-pages: --base-url requires a non-empty URL" >&2
        exit 2
      fi
      base_url="$2"
      shift
      ;;
    --skip-publish)
      skip_publish=true
      ;;
    --help|-h)
      usage
      exit 0
      ;;
    *)
      echo "assemble-pages: unknown option: $1" >&2
      usage >&2
      exit 2
      ;;
  esac
  shift
done

# Strip trailing slashes and validate HTTP(S) origin with optional subpath only.
while [[ "$base_url" == */ ]]; do
  base_url="${base_url%/}"
done

url_regex="^https?://[A-Za-z0-9._~:@!\$'()*+,;/-]+$"
if [[ ! "$base_url" =~ $url_regex ]]; then
  echo "assemble-pages: invalid --base-url (must be http(s):// with no query string, fragment, '&', or whitespace): $base_url" >&2
  exit 2
fi

host_and_rest="${base_url#*://}"
host_part="${host_and_rest%%/*}"
if [[ -z "$host_part" ]]; then
  echo "assemble-pages: invalid --base-url (empty host): $base_url" >&2
  exit 2
fi

if [[ -z "$output_dir" || "$output_dir" == "/" ]]; then
  echo "assemble-pages: unsafe output directory: '$output_dir'" >&2
  exit 2
fi

encode_uri_component() {
  local input="$1"
  local LC_ALL=C
  local length="${#input}"
  local encoded=""
  local i ch hex
  for (( i = 0; i < length; i++ )); do
    ch="${input:i:1}"
    case "$ch" in
      [a-zA-Z0-9.~_-]) encoded+="$ch" ;;
      *)
        printf -v hex '%%%02X' "'$ch"
        encoded+="$hex"
        ;;
    esac
  done
  printf '%s' "$encoded"
}

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_root"

# Resolve output_dir against repo_root and reject root, repo root, or any ancestor of repo_root.
case "$output_dir" in
  /*|[A-Za-z]:/*|[A-Za-z]:\\*) abs_output="$output_dir" ;;
  *) abs_output="$repo_root/$output_dir" ;;
esac
parent_part="$(dirname "$abs_output")"
base_part="$(basename "$abs_output")"
if [[ -d "$abs_output" ]]; then
  resolved_output="$(cd "$abs_output" && pwd)"
elif [[ -d "$parent_part" ]]; then
  parent_resolved="$(cd "$parent_part" && pwd)"
  if [[ "$base_part" == "/" || "$base_part" == "." ]]; then
    resolved_output="$parent_resolved"
  else
    resolved_output="${parent_resolved%/}/$base_part"
  fi
else
  resolved_output="${abs_output%/}"
fi
if [[ -z "$resolved_output" || "$resolved_output" == "/" || "$resolved_output" == "$repo_root" || "$repo_root" == "$resolved_output/"* ]]; then
  echo "assemble-pages: refusing unsafe output directory (root, repo root, or ancestor): '$output_dir' (resolved: '$resolved_output')" >&2
  exit 2
fi
output_dir="$resolved_output"

blazor_wwwroot="samples/A2Ui.Blazor.Composer.Host/bin/Release/net10.0/publish/wwwroot"
avalonia_wwwroot="samples/A2Ui.Avalonia.Composer.Host/bin/Release/net10.0-browser/publish/wwwroot"
catalog_src="catalogs/basic/v1/catalog.json"

if [[ "$skip_publish" == false ]]; then
  dotnet publish samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj --configuration Release --tl:off
  dotnet publish samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj --configuration Release --tl:off
fi

if [[ ! -d "$blazor_wwwroot" ]]; then
  echo "assemble-pages: missing Blazor WASM publish output: $blazor_wwwroot" >&2
  exit 1
fi

if [[ ! -d "$avalonia_wwwroot" ]]; then
  echo "assemble-pages: missing Avalonia WASM publish output: $avalonia_wwwroot" >&2
  exit 1
fi

if [[ ! -f "$catalog_src" ]]; then
  echo "assemble-pages: missing upstream catalog file: $catalog_src" >&2
  exit 1
fi

base_url_encoded="$(encode_uri_component "$base_url")"

rm -rf -- "$output_dir"
mkdir -p \
  "$output_dir/css" \
  "$output_dir/blazor-composer" \
  "$output_dir/avalonia-composer" \
  "$output_dir/catalogs/basic/v1"

cp site/css/site.css "$output_dir/css/site.css"

shopt -u patsub_replacement 2>/dev/null || true
{
  while IFS= read -r line || [[ -n "$line" ]]; do
    line="${line//\{\{SITE_BASE_URL_ENCODED\}\}/$base_url_encoded}"
    line="${line//\{\{SITE_BASE_URL\}\}/$base_url}"
    printf '%s\n' "$line"
  done < site/index.html
} > "$output_dir/index.html"

: > "$output_dir/.nojekyll"

cp -R "$blazor_wwwroot/." "$output_dir/blazor-composer/"
cp -R "$avalonia_wwwroot/." "$output_dir/avalonia-composer/"
cp "$catalog_src" "$output_dir/catalogs/basic/v1/catalog.json"

# Lock published origin allowlists to the hosted A2UI Composer origin only;
# source wwwroot/composer-config.json files keep loopback origins for local dev.
printf '%s' "$expected_config" > "$output_dir/blazor-composer/composer-config.json"
printf '%s' "$expected_config" > "$output_dir/avalonia-composer/composer-config.json"
rm -f -- \
  "$output_dir/blazor-composer/composer-config.json.br" \
  "$output_dir/blazor-composer/composer-config.json.gz" \
  "$output_dir/avalonia-composer/composer-config.json.br" \
  "$output_dir/avalonia-composer/composer-config.json.gz"

# Post-assembly self-checks.
fail() {
  echo "assemble-pages: self-check failed: $1" >&2
  exit 1
}

[[ -f "$output_dir/.nojekyll" ]] || fail "missing .nojekyll"
[[ -f "$output_dir/index.html" ]] || fail "missing index.html"
[[ -f "$output_dir/css/site.css" ]] || fail "missing css/site.css"
if grep -q '{{SITE_BASE_URL' "$output_dir/index.html"; then
  fail "unreplaced {{SITE_BASE_URL placeholder in index.html"
fi
[[ -d "$output_dir/blazor-composer/_framework" ]] || fail "missing blazor-composer/_framework"
[[ -d "$output_dir/avalonia-composer/_framework" ]] || fail "missing avalonia-composer/_framework"
cmp -s "$catalog_src" "$output_dir/catalogs/basic/v1/catalog.json" || fail "catalog.json does not match upstream verbatim"

for host_dir in blazor-composer avalonia-composer; do
  actual_cfg="$(< "$output_dir/$host_dir/composer-config.json")"
  [[ "$actual_cfg" == "$expected_config" ]] || fail "$host_dir/composer-config.json mismatch: $actual_cfg"
done

echo "assemble-pages: assembled $output_dir (base URL: $base_url)"
