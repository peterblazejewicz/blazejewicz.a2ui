#!/usr/bin/env bash
# Cached same-OS before/after visual diff wrapper for Blazejewicz.A2Ui.
# Uses a single warm reusable git worktree under .visual-cache/worktree/ and pure .NET A2Ui.VisualDiff.
set -euo pipefail

base_ref="HEAD"
renderer="auto"
filter=""
fail_on_diff=false
refresh_base=false
out_path=".visual-cache/report/index.html"

usage() {
  echo "Usage: tools/visual-diff.sh [--base <ref>] [--renderer avalonia|blazor|all] [--filter <pattern>] [--fail-on-diff] [--refresh-base] [--out <path>]"
}

require_value() {
  if [[ "$2" -lt 2 ]]; then
    echo "visual-diff: missing value for $1" >&2
    usage >&2
    exit 2
  fi
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --base)
      require_value "$1" "$#"
      base_ref="$2"
      shift
      ;;
    --renderer)
      require_value "$1" "$#"
      renderer="$2"
      shift
      ;;
    --filter)
      require_value "$1" "$#"
      filter="$2"
      shift
      ;;
    --fail-on-diff)
      fail_on_diff=true
      ;;
    --refresh-base)
      refresh_base=true
      ;;
    --out)
      require_value "$1" "$#"
      out_path="$2"
      shift
      ;;
    --help|-h)
      usage
      exit 0
      ;;
    *)
      echo "visual-diff: unknown option: $1" >&2
      usage >&2
      exit 2
      ;;
  esac
  shift
done

if [[ "$renderer" != "auto" && "$renderer" != "avalonia" && "$renderer" != "blazor" && "$renderer" != "all" ]]; then
  echo "visual-diff: invalid --renderer value '$renderer' (expected avalonia, blazor, or all)" >&2
  exit 2
fi

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_root"

cache_root="$repo_root/.visual-cache"
worktree_dir="$cache_root/worktree"
current_dir="$cache_root/current"
if [[ "$out_path" != /* ]]; then
  report_path="$repo_root/$out_path"
else
  report_path="$out_path"
fi

if [[ "$base_ref" == -* ]] || ! base_sha="$(git rev-parse --verify --end-of-options "${base_ref}^{commit}" 2>/dev/null)"; then
  echo "visual-diff: unable to resolve git commit for --base '$base_ref'" >&2
  exit 2
fi
base_sha7="${base_sha:0:7}"

effective_renderer="$renderer"
if [[ "$effective_renderer" == "auto" ]]; then
  has_avalonia=false
  has_blazor=false
  has_shared=false
  while IFS= read -r file; do
    [[ -z "$file" ]] && continue
    if [[ "$file" =~ ^(src/A2Ui\.Avalonia/|tests/A2Ui\.Avalonia) ]]; then
      has_avalonia=true
    elif [[ "$file" =~ ^(src/A2Ui\.Blazor/|tests/A2Ui\.Blazor|samples/A2Ui\.Blazor) ]]; then
      has_blazor=true
    else
      has_shared=true
    fi
  done < <(git diff --name-only "$base_sha")

  if [[ "$has_shared" == true || ( "$has_avalonia" == true && "$has_blazor" == true ) || ( "$has_avalonia" == false && "$has_blazor" == false ) ]]; then
    effective_renderer="all"
  elif [[ "$has_avalonia" == true ]]; then
    effective_renderer="avalonia"
  else
    effective_renderer="blazor"
  fi
fi

if [[ "$effective_renderer" == "all" ]]; then
  renderers=("avalonia" "blazor")
else
  renderers=("$effective_renderer")
fi

for r in "${renderers[@]}"; do
  if [[ "$r" == "avalonia" ]]; then
    required_path="tests/A2Ui.Avalonia.VisualTests/ThemeShowcaseCaptureTests.cs"
  else
    required_path="tests/A2Ui.Blazor.E2E.Tests/Suites/ThemeShowcaseCaptureE2eTests.cs"
  fi
  if ! git cat-file -e "${base_sha}:${required_path}" 2>/dev/null; then
    echo "visual-diff: base commit $base_sha7 predates '$required_path'; choose a base commit that includes Milestone 8 visual capture tests." >&2
    exit 2
  fi
done

build_and_capture() {
  local root="$1"
  local target_renderer="$2"
  local output_dir="$3"
  local apply_filter="$4"
  local disable_servers="$5"

  local capture_out="$output_dir/$target_renderer"
  rm -rf "$capture_out"
  mkdir -p "$capture_out"

  local proj
  if [[ "$target_renderer" == "avalonia" ]]; then
    proj="$root/tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj"
  else
    proj="$root/tests/A2Ui.Blazor.E2E.Tests/A2Ui.Blazor.E2E.Tests.csproj"
  fi

  local build_args=(build "$proj" --configuration Release --tl:off)
  if [[ "$disable_servers" == true ]]; then
    # Isolate the nested worktree build from the parent repository's .globalconfig so Roslyn does not report MultipleGlobalAnalyzerKeys.
    local isolate_targets="$cache_root/worktree-isolate.targets"
    local parent_global_config="$repo_root/.globalconfig"
    cat > "$isolate_targets" <<'EOF'
<Project>
  <Target Name="_ExcludeParentGlobalConfig" BeforeTargets="CoreCompile">
    <ItemGroup>
      <GlobalAnalyzerConfigFiles Remove="$(A2UiVisualDiffParentGlobalConfig)" />
      <EditorConfigFiles Remove="$(A2UiVisualDiffParentGlobalConfig)" />
    </ItemGroup>
  </Target>
</Project>
EOF
    build_args+=(
      --disable-build-servers
      -p:UseSharedCompilation=false
      "-p:CustomAfterMicrosoftCommonTargets=$isolate_targets"
      "-p:A2UiVisualDiffParentGlobalConfig=$parent_global_config"
    )
  fi
  dotnet "${build_args[@]}"

  if [[ "$apply_filter" == true && -n "$filter" ]]; then
    A2UI_VISUAL_CAPTURE_DIR="$capture_out" A2UI_VISUAL_FILTER="$filter" \
      dotnet test "$proj" --configuration Release --no-build -- --filter-trait Layer=VisualCapture
  else
    A2UI_VISUAL_CAPTURE_DIR="$capture_out" env -u A2UI_VISUAL_FILTER \
      dotnet test "$proj" --configuration Release --no-build -- --filter-trait Layer=VisualCapture
  fi
}

base_cache_dir="$cache_root/$base_sha7"
needs_base=()
for r in "${renderers[@]}"; do
  marker="$base_cache_dir/$r/.complete"
  if [[ "$refresh_base" == true || ! -f "$marker" ]]; then
    needs_base+=("$r")
  fi
done

if [[ ${#needs_base[@]} -gt 0 ]]; then
  mkdir -p "$cache_root"
  if [[ ! -e "$worktree_dir/.git" ]]; then
    rm -rf "$worktree_dir"
    git worktree add --detach "$worktree_dir" "$base_sha"
  else
    wt_sha="$(git -C "$worktree_dir" rev-parse HEAD)"
    if [[ "$wt_sha" != "$base_sha" ]]; then
      git -C "$worktree_dir" checkout --detach --force "$base_sha"
      git -C "$worktree_dir" clean -fd
    fi
  fi

  for r in "${needs_base[@]}"; do
    echo "visual-diff: capturing base ($base_sha7) for renderer '$r'..."
    build_and_capture "$worktree_dir" "$r" "$base_cache_dir" false true
    printf '%s' "$base_sha" > "$base_cache_dir/$r/.complete"
  done
else
  echo "visual-diff: reusing warm base cache for $base_sha7 (${renderers[*]})"
fi

for r in "${renderers[@]}"; do
  echo "visual-diff: capturing working tree for renderer '$r'..."
  build_and_capture "$repo_root" "$r" "$current_dir" true false
done

diff_proj="$repo_root/tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj"
dotnet build "$diff_proj" --configuration Release --tl:off

diff_args=(
  run --project "$diff_proj" --no-build -c Release --
  --before "$base_cache_dir"
  --after "$current_dir"
  --out "$report_path"
  --base-sha "$base_sha7"
  --renderer "$effective_renderer"
)
if [[ -n "$filter" ]]; then
  diff_args+=(--filter "$filter")
fi
if [[ "$fail_on_diff" == true ]]; then
  diff_args+=(--fail-on-diff)
fi

dotnet "${diff_args[@]}"
