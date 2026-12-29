# Contract: NuGet Package README Packing & Static Pages Image Copy

**Feature**: `010-human-facing-docs-overhaul` | **Date**: 2026-12-29 | **Spec**: [spec.md](../spec.md) (`FR-002`, `FR-009`, `FR-018`)

## 1. Root `Directory.Build.props`

Remove the following elements so non-`src/` projects do not declare a package README and `src/` packages do not receive a duplicate `README.md` archive entry:

- Line 23: `<PackageReadmeFile>README.md</PackageReadmeFile>`
- Lines 27–29:
  ```xml
  <ItemGroup>
    <None Include="$(MSBuildThisFileDirectory)README.md" Pack="true" PackagePath="\" Visible="false" />
  </ItemGroup>
  ```

All other root properties (versioning, license, analyzers, `TreatWarningsAsErrors`, `EnforceCodeStyleInBuild`, `NuGetAuditSuppress`) remain unchanged.

## 2. `src/Directory.Build.props`

Add `<PackageReadmeFile>` and the matching `<None>` pack item scoped exclusively to `src/` library projects:

```xml
<PropertyGroup>
  <GenerateDocumentationFile>true</GenerateDocumentationFile>
  <PackageReadmeFile>README.md</PackageReadmeFile>
</PropertyGroup>

<ItemGroup>
  <None Include="$(MSBuildThisFileDirectory)PackageReadme.md" Pack="true" PackagePath="README.md" Visible="false" />
</ItemGroup>
```

### Archive Verification Requirement

For all 8 packable `src/` packages:
- `lock-step:a2ui` (5): `Blazejewicz.A2Ui.Core`, `Blazejewicz.AgUi.Protocol`, `Blazejewicz.A2Ui.AgUi`, `Blazejewicz.A2Ui.Avalonia`, `Blazejewicz.A2Ui.Blazor`
- Preview Composer (3): `Blazejewicz.A2Ui.Composer`, `Blazejewicz.A2Ui.Composer.Blazor`, `Blazejewicz.A2Ui.Composer.Avalonia`

Each produced `.nupkg` MUST contain **exactly one** entry matching `README.md` (case-insensitive at archive root), and its UTF-8 content MUST match `src/PackageReadme.md` byte-for-byte.

## 3. Static Pages Image Assembly (`tools/assemble-pages.ps1` & `tools/assemble-pages.sh`)

Both scripts MUST keep exact behavioral parity:

1. Create `<outputDir>/images/` alongside `css/`, `blazor-composer/`, `avalonia-composer/`, `playground/`, and `catalogs/basic/v1/`.
2. Copy all files from `site/images/` into `<outputDir>/images/` (`Copy-Item` in PowerShell, `cp` in Bash).
3. Fail fast with a non-zero exit code if `site/images/` is missing.
4. Preserve all existing `{{SITE_BASE_URL_ENCODED}}`, `{{SITE_BASE_URL}}`, and `{{VERSION}}` replacements and GA4 stripping.
