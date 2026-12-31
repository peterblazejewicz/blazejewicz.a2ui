#!/usr/bin/env bash
# Deterministically assemble the GitHub Pages static showcase bundle (_site/).
# Requires only .NET SDK (with wasm-tools-net10 unless --skip-publish) and Bash.
# Usage: tools/assemble-pages.sh [--output <dir>] [--base-url <url>] [--skip-publish] [--composer-dist <dir>] [--build-composer]
set -euo pipefail

output_dir="_site"
base_url="https://peterblazejewicz.github.io/blazejewicz.a2ui"
skip_publish=false
composer_dist=""
build_composer=false
hosted_composer_origin="https://a2ui-project.github.io"

usage() {
  echo "Usage: tools/assemble-pages.sh [--output <dir>] [--base-url <url>] [--skip-publish] [--composer-dist <dir>] [--build-composer]"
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
    --composer-dist)
      if [[ $# -lt 2 || -z "${2:-}" ]]; then
        echo "assemble-pages: --composer-dist requires a non-empty path" >&2
        exit 2
      fi
      composer_dist="$2"
      shift
      ;;
    --build-composer)
      build_composer=true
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

url_regex="^https?://[][A-Za-z0-9._~:@!\$'()*+,;/-]+$"
if [[ ! "$base_url" =~ $url_regex ]]; then
  echo "assemble-pages: invalid --base-url (must be http(s):// with no query string, fragment, '&', or whitespace): $base_url" >&2
  exit 2
fi

scheme="${base_url%%://*}"
host_and_rest="${base_url#*://}"
host_part="${host_and_rest%%/*}"
if [[ -z "$host_part" ]]; then
  echo "assemble-pages: invalid --base-url (empty host): $base_url" >&2
  exit 2
fi
pages_origin="${scheme}://${host_part}"
if [[ "$host_and_rest" == */* ]]; then
  base_path="/${host_and_rest#*/}"
  while [[ "$base_path" == */ ]]; do
    base_path="${base_path%/}"
  done
else
  base_path=""
fi

if [[ "$pages_origin" == "$hosted_composer_origin" ]]; then
  expected_config="{\"allowedOrigins\":[\"${hosted_composer_origin}\"]}"
else
  expected_config="{\"allowedOrigins\":[\"${pages_origin}\",\"${hosted_composer_origin}\"]}"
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

read_msbuild_property() {
  local file="$1"
  local name="$2"
  local value
  value="$(sed -n "s/.*<$name>\([^<]*\)<\/$name>.*/\1/p" "$file" | head -n 1 | tr -d '[:space:]')"
  if [[ -z "$value" ]]; then
    echo "assemble-pages: could not read <$name> from $file" >&2
    exit 1
  fi
  printf '%s' "$value"
}

version_prefix="$(read_msbuild_property Directory.Build.props VersionPrefix)"
composer_csproj="src/A2Ui.Composer/A2Ui.Composer.csproj"
composer_version="$(read_msbuild_property "$composer_csproj" VersionPrefix)"
composer_version+="-$(read_msbuild_property "$composer_csproj" VersionSuffix)"

blazor_wwwroot="samples/A2Ui.Blazor.Composer.Host/bin/Release/net10.0/publish/wwwroot"
avalonia_wwwroot="samples/A2Ui.Avalonia.Composer.Host/bin/Release/net10.0-browser/publish/wwwroot"
playground_wwwroot="samples/A2Ui.Blazor.Gallery.Client/bin/Release/net10.0/publish/wwwroot"
catalog_src="catalogs/basic/v1/catalog.json"

if [[ "$skip_publish" == false ]]; then
  rm -rf -- "$blazor_wwwroot" "$avalonia_wwwroot" "$playground_wwwroot"
  dotnet publish samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj --configuration Release --tl:off
  dotnet publish samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj --configuration Release --tl:off
  dotnet publish samples/A2Ui.Blazor.Gallery.Client/A2Ui.Blazor.Gallery.Client.csproj --configuration Release --tl:off
  dotnet build samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj --configuration Release --tl:off
fi

[[ -d "$blazor_wwwroot" ]] || { echo "assemble-pages: missing Blazor WASM publish output: $blazor_wwwroot" >&2; exit 1; }
[[ -d "$avalonia_wwwroot" ]] || { echo "assemble-pages: missing Avalonia WASM publish output: $avalonia_wwwroot" >&2; exit 1; }
[[ -d "$playground_wwwroot" ]] || { echo "assemble-pages: missing Playground WASM publish output: $playground_wwwroot" >&2; exit 1; }

resolved_composer_dist=""
if [[ -n "$composer_dist" ]]; then
  [[ -f "$composer_dist/index.html" ]] || { echo "assemble-pages: --composer-dist missing index.html: $composer_dist" >&2; exit 1; }
  resolved_composer_dist="$composer_dist"
elif [[ "$build_composer" == true ]]; then
  expected_node_major="$(tr -d '[:space:]' < .nvmrc)"
  actual_node_major="$(node -p 'process.versions.node.split(".")[0]')"
  if [[ "$actual_node_major" != "$expected_node_major" ]]; then
    echo "assemble-pages: Node.js ${expected_node_major}.x is required to build Composer (found $(node -v))." >&2
    exit 2
  fi
  pin_repo="$(node -p 'JSON.parse(require("fs").readFileSync("tests/composer-pin.json","utf8")).repository')"
  pin_commit="$(node -p 'JSON.parse(require("fs").readFileSync("tests/composer-pin.json","utf8")).commit')"
  composer_dir="$repo_root/.composer-src"
  if [[ ! -d "$composer_dir/.git" ]]; then
    rm -rf -- "$composer_dir"
    git clone --no-checkout "$pin_repo" "$composer_dir"
  fi
  current_head="$(git -C "$composer_dir" rev-parse HEAD 2>/dev/null || true)"
  if [[ "$current_head" != "$pin_commit" || ! -f "$composer_dir/package.json" ]]; then
    git -C "$composer_dir" cat-file -e "${pin_commit}^{commit}" 2>/dev/null || git -C "$composer_dir" fetch origin "$pin_commit"
    git -C "$composer_dir" checkout --force --detach "$pin_commit"
  fi
  (
    cd "$composer_dir"
    corepack yarn install --immutable
    corepack yarn workspace a2ui-bridge build
    for ws in ng-basic-catalog lit-basic-catalog react-basic-catalog react-slack-catalog; do
      corepack yarn workspace "$ws" build
    done
    corepack yarn --cwd shell ng build "--base-href=${base_path}/composer/" --output-path=dist/a2ui-composer-pages
  )
  resolved_composer_dist="$composer_dir/shell/dist/a2ui-composer-pages/browser"
  [[ -f "$resolved_composer_dist/index.html" ]] || { echo "assemble-pages: built Composer dist missing index.html: $resolved_composer_dist" >&2; exit 1; }
elif [[ -f "$repo_root/.composer-src/shell/dist/a2ui-composer-pages/browser/index.html" ]]; then
  resolved_composer_dist="$repo_root/.composer-src/shell/dist/a2ui-composer-pages/browser"
fi

base_url_encoded="$(encode_uri_component "$base_url")"

# Print a text file without carriage returns, a byte order mark or trailing newlines.
read_text() {
  local text
  text="$(tr -d '\r' < "$1")" || return
  printf '%s' "${text#$'\xef\xbb\xbf'}"
}

# Write one page of the site: insert the shared header, mark the current link and fill in the
# placeholders. Source and output can be the same file.
render_page() {
  local source="$1"
  local output="$2"
  local root="$3"
  local current_link="$4"
  local marker="<!-- site-header -->"
  local html header

  html="$(read_text "$source")"
  if [[ "$html" != *"$marker"* || "${html#*"$marker"}" == *"$marker"* ]]; then
    echo "assemble-pages: expected exactly one $marker marker in $source" >&2
    exit 1
  fi

  header="$(read_text site/header.html)"
  if [[ -n "$current_link" ]]; then
    # A slash inside the pattern would end it early in the bash 3.2 that macOS ships.
    local link=">$current_link</a>"
    header=${header/"\"$link"/"\" aria-current=\"page\"$link"}
  fi

  html=${html/"$marker"/"$header"}
  html=${html//"{{ROOT}}"/"$root"}
  html=${html//"{{SITE_BASE_URL_ENCODED}}"/"$base_url_encoded"}
  html=${html//"{{SITE_BASE_URL}}"/"$base_url"}
  html=${html//"{{VERSION}}"/"$version_prefix"}
  html=${html//"{{COMPOSER_VERSION}}"/"$composer_version"}
  printf '%s\n' "$html" > "$output"

  # The compressed copies from `dotnet publish` still hold the page without its header.
  rm -f -- "$output.br" "$output.gz"
}

# Put the site's stylesheets and bar on the Composer page. The bar still holds the header marker.
insert_site_bar() {
  local page="$1"
  local html bar head_end body_start
  html="$(read_text "$page")"
  bar="$(read_text site/composer-bar.html)"
  head_end="$(grep -o '</head>' <<< "$html" || true)"
  body_start="$(grep -oE '<body[^>]*>' <<< "$html" || true)"
  if [[ "$head_end" != "</head>" || -z "$body_start" || "$body_start" == *$'\n'* ]]; then
    echo "assemble-pages: cannot insert the site bar: expected one <body> and one </head> in composer/index.html" >&2
    exit 1
  fi

  html=${html/"$head_end"/"<link rel=\"stylesheet\" href=\"../css/site-shared.css\">"$'\n'"<link rel=\"stylesheet\" href=\"../css/composer.css\">"$'\n'"$head_end"}
  html=${html/"$body_start"/"$body_start"$'\n'"$bar"}
  printf '%s\n' "$html" > "$page"
}

[[ -d "site/images" ]] || { echo "assemble-pages: missing site/images directory: site/images" >&2; exit 1; }

rm -rf -- "$output_dir"
mkdir -p \
  "$output_dir/css" \
  "$output_dir/fonts" \
  "$output_dir/images" \
  "$output_dir/blazor-composer" \
  "$output_dir/avalonia-composer" \
  "$output_dir/playground" \
  "$output_dir/catalogs/basic/v1"

cp site/favicon.svg "$output_dir/"
cp site/css/site-shared.css site/css/site.css "$output_dir/css/"
cp -R site/fonts/. "$output_dir/fonts/"
cp -R site/images/. "$output_dir/images/"

render_page site/index.html "$output_dir/index.html" "./" "Overview"

: > "$output_dir/.nojekyll"

cp -R "$blazor_wwwroot/." "$output_dir/blazor-composer/"
cp -R "$avalonia_wwwroot/." "$output_dir/avalonia-composer/"
cp -R "$playground_wwwroot/." "$output_dir/playground/"
mv "$output_dir/playground/playground.html" "$output_dir/playground/index.html"
rm -f -- "$output_dir/playground/playground.html.br" "$output_dir/playground/playground.html.gz"
render_page "$output_dir/playground/index.html" "$output_dir/playground/index.html" "../" "Playground"
for host_dir in blazor-composer avalonia-composer; do
  render_page "$output_dir/$host_dir/index.html" "$output_dir/$host_dir/index.html" "../" ""
done

dotnet run --no-build --configuration Release --project samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj -- --export-examples "$output_dir/playground/examples.json"

if [[ -n "$resolved_composer_dist" ]]; then
  mkdir -p "$output_dir/composer"
  cp -R "$resolved_composer_dist/." "$output_dir/composer/"
  node -e '
    const fs = require("fs");
    const p = process.argv[1];
    let html = fs.readFileSync(p, "utf8");
    html = html.replace(/<script\b[^>]*googletagmanager\.com\/gtag\/js[^>]*>[\s\S]*?<\/script>/gi, "");
    html = html.replace(/<script\b(?![^>]*\s+src\s*=)[^>]*>(?:(?!<\/script>)[\s\S])*(?:gtag\s*\(|dataLayer)(?:(?!<\/script>)[\s\S])*<\/script>/gi, "");
    fs.writeFileSync(p, html, "utf8");
  ' "$output_dir/composer/index.html"
  sed "s|{{SITE_BASE_URL}}|$base_url|g" site/css/composer.css > "$output_dir/css/composer.css"
  insert_site_bar "$output_dir/composer/index.html"
  render_page "$output_dir/composer/index.html" "$output_dir/composer/index.html" "../" "Composer"
  cp "$output_dir/composer/index.html" "$output_dir/composer/404.html"
  if grep -Eiq 'googletagmanager\.com|google-analytics\.com|gtag[[:space:]]*\(' "$output_dir/composer/index.html"; then
    echo "assemble-pages: self-check failed: GA4 reference remained in composer/index.html" >&2
    exit 1
  fi
fi

cp "$catalog_src" "$output_dir/catalogs/basic/v1/catalog.json"

clean_host_artifacts() {
  local host_dir="$1"
  local host_slug="$2"
  find "$host_dir" -type f -name '*.br' -delete
  local fw_dir="$host_dir/_framework"
  local wasms=()
  while IFS= read -r -d '' f; do
    wasms+=("$f")
  done < <(find "$fw_dir" -maxdepth 1 -type f -name 'dotnet.native.*.wasm' -print0)

  if [[ "${#wasms[@]}" -gt 1 ]]; then
    local manifest=""
    [[ -f "$fw_dir/blazor.boot.json" ]] && manifest+="$(< "$fw_dir/blazor.boot.json")"
    [[ -f "$fw_dir/dotnet.boot.js" ]] && manifest+="$(< "$fw_dir/dotnet.boot.js")"
    local keep=""
    for w in "${wasms[@]}"; do
      if [[ "$manifest" == *"$(basename "$w")"* ]]; then
        keep="$w"
        break
      fi
    done
    if [[ -z "$keep" ]]; then
      keep="$(ls -t "${wasms[@]}" | head -n 1)"
    fi
    for w in "${wasms[@]}"; do
      if [[ "$w" != "$keep" ]]; then
        rm -f -- "$w" "${w}.gz"
      fi
    done
  fi

  local count
  count="$(find "$fw_dir" -maxdepth 1 -type f -name 'dotnet.native.*.wasm' | wc -l | tr -d '[:space:]')"
  if [[ "$count" != "1" ]]; then
    echo "assemble-pages: self-check failed: expected exactly 1 dotnet.native.*.wasm in $host_slug/_framework, found $count" >&2
    exit 1
  fi
}

clean_host_artifacts "$output_dir/blazor-composer" "blazor-composer"
clean_host_artifacts "$output_dir/avalonia-composer" "avalonia-composer"

# Lock published origin allowlists to the Pages origin and hosted A2UI Composer origin;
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
for stylesheet in site-shared.css site.css; do
  [[ -f "$output_dir/css/$stylesheet" ]] || fail "missing css/$stylesheet"
done
font_count="$(find "$output_dir/fonts" -maxdepth 1 -type f -name '*.woff2' | wc -l | tr -d '[:space:]')"
[[ "$font_count" == "4" ]] || fail "expected 4 WOFF2 files in fonts/, found $font_count"
png_count="$(find "$output_dir/images" -maxdepth 1 -type f -name '*.png' | wc -l | tr -d '[:space:]')"
[[ "$png_count" -gt 0 ]] || fail "missing PNG assets in images/"
site_pages=(index.html playground/index.html blazor-composer/index.html avalonia-composer/index.html)
if [[ -n "$resolved_composer_dist" ]]; then
  [[ -f "$output_dir/css/composer.css" ]] || fail "missing css/composer.css"
  cmp -s "$output_dir/composer/index.html" "$output_dir/composer/404.html" || fail "composer/404.html does not match composer/index.html"
  site_pages+=(composer/index.html)
fi
for page in "${site_pages[@]}"; do
  [[ -f "$output_dir/$page" ]] || fail "missing $page"
  [[ "$(grep -o 'class="site-header"' "$output_dir/$page" | wc -l)" -eq 1 ]] || fail "expected exactly one site header in $page"
  grep -qF "<code class=\"site-version\">$version_prefix</code>" "$output_dir/$page" || fail "missing version in $page"
  if grep -qF '{{' "$output_dir/$page"; then
    fail "unreplaced placeholder in $page"
  fi
done
[[ ! -e "$output_dir/playground/playground.html" ]] || fail "unexpected playground/playground.html"
[[ -f "$output_dir/playground/examples.json" ]] || fail "missing playground/examples.json"
[[ -d "$output_dir/blazor-composer/_framework" ]] || fail "missing blazor-composer/_framework"
[[ -d "$output_dir/avalonia-composer/_framework" ]] || fail "missing avalonia-composer/_framework"
cmp -s "$catalog_src" "$output_dir/catalogs/basic/v1/catalog.json" || fail "catalog.json does not match upstream verbatim"

for host_dir in blazor-composer avalonia-composer; do
  actual_cfg="$(< "$output_dir/$host_dir/composer-config.json")"
  [[ "$actual_cfg" == "$expected_config" ]] || fail "$host_dir/composer-config.json mismatch: $actual_cfg"
  br_count="$(find "$output_dir/$host_dir" -type f -name '*.br' | wc -l | tr -d '[:space:]')"
  [[ "$br_count" == "0" ]] || fail "unexpected .br sidecar(s) in $host_dir"
done

echo "assemble-pages: assembled $output_dir (base URL: $base_url, version: $version_prefix, composer: $([[ -n "$resolved_composer_dist" ]] && echo included || echo skipped))"
