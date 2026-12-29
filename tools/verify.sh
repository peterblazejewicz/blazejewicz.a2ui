#!/usr/bin/env bash
# Verification gate for Blazejewicz.A2Ui.
# Runs format check, Release build, and Tier 0/1 tests by default.
# Usage: tools/verify.sh [--e2e] [--visual] [--wasm] [--no-restore]
set -euo pipefail

run_e2e=false
run_visual=false
run_wasm=false
no_restore=false

usage() {
  echo "Usage: tools/verify.sh [--e2e] [--visual] [--wasm] [--no-restore]"
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --e2e)
      run_e2e=true
      ;;
    --visual)
      run_visual=true
      ;;
    --wasm)
      run_wasm=true
      ;;
    --no-restore)
      no_restore=true
      ;;
    --help|-h)
      usage
      exit 0
      ;;
    *)
      echo "verify: unknown option: $1" >&2
      usage >&2
      exit 2
      ;;
  esac
  shift
done

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_root"

step() {
  local name="$1"
  shift
  if "$@"; then
    echo "verify: ${name}: ok"
  else
    echo "verify: ${name}: FAILED" >&2
    exit 1
  fi
}

step "format (A2Ui.slnx)" dotnet format A2Ui.slnx --verify-no-changes

build_args=(build A2Ui.slnx --configuration Release --tl:off)
if [[ "$no_restore" == true ]]; then
  build_args+=(--no-restore)
fi
step "build (A2Ui.slnx Release)" dotnet "${build_args[@]}"

step "test Tier 0/1 (A2Ui.slnx)" \
  dotnet test A2Ui.slnx --configuration Release --no-build -- --filter-not-trait Category=E2E --filter-not-trait Category=Visual --ignore-exit-code 8

if [[ "$run_visual" == true ]]; then
  step "test Tier 2 Avalonia Visual" \
    dotnet test tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj --configuration Release --no-build -- --filter-trait Category=Visual
fi

if [[ "$run_e2e" == true ]]; then
  step "test Tier 2 Blazor E2E" \
    dotnet test tests/A2Ui.Blazor.E2E.Tests/A2Ui.Blazor.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E
fi

if [[ "$run_wasm" == true ]]; then
  step "format (A2Ui.Wasm.slnx)" dotnet format A2Ui.Wasm.slnx --verify-no-changes
  step "publish Blazor WASM Composer host" \
    dotnet publish samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj --configuration Release --tl:off
  step "publish Avalonia WASM Composer host" \
    dotnet publish samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj --configuration Release --tl:off
  step "build WASM E2E tests" \
    dotnet build tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --tl:off
  step "test Tier 3 WASM E2E" \
    dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E --filter-not-trait Layer=PagesStaticSite
fi

echo "verify: all steps passed"
