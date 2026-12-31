# Contract: Site Assembly

Covers `tools/assemble-pages.sh` and `tools/assemble-pages.ps1`. Both must do the same and give the same files. Command-line options, publish steps and origin allowlists do not change.

Requirements: FR-004 (site header), FR-005 (version from the build), FR-020 to FR-022 (Composer bar, frame and assembly), SC-011 (same pages on Windows and Linux), SC-014 (version on every page).

## Input files

| File | Content |
| --- | --- |
| `site/index.html` | Landing page, with the marker and placeholders |
| `site/header.html` (new) | The shared header. Never published on its own |
| `site/composer-bar.html` (new) | Wrapper for the Composer page: the header marker and a short note about the teal frame. Never published on its own |
| `site/css/site-shared.css`, `site.css`, `composer.css`, `host-page.css` | See [site-styles.md](site-styles.md) |
| `site/fonts/` (new) | Four WOFF2 files and two licence files |
| `site/favicon.svg` (new) | Tab icon: braces around a line of text and a button, in the light or dark accent colour. Composer keeps its own |

## Header fragment

```html
<header class="site-header">
  <div class="site-header-row">
    <a class="site-name" href="{{ROOT}}">Blazejewicz.A2Ui <code class="site-version">{{VERSION}}</code></a>
    <nav class="site-nav" aria-label="Site">
      <a href="{{ROOT}}">Overview</a>
      <a href="{{ROOT}}playground/">Playground</a>
      <a href="{{ROOT}}composer/">Composer</a>
      <a href="{{ROOT}}#docs">Docs</a>
      <a href="https://github.com/peterblazejewicz/blazejewicz.a2ui">GitHub</a>
    </nav>
  </div>
</header>
```

The marker in a page is `<!-- site-header -->`, on a line of its own.

## Render step

One function per script, used for all five pages in [data-model.md](../data-model.md#22-pages). Its inputs are the page, the root and the name of the current link.

1. Read the page as UTF-8 and turn CRLF into LF.
2. Replace the marker with the fragment. Stop with an error unless the marker is there exactly once.
3. In the fragment, add `aria-current="page"` to the current link, if the page has one.
4. Replace all placeholders.
5. Write UTF-8 without BOM, LF, with one final newline.
6. Delete the page's `.br` and `.gz` copies. For the Playground, `dotnet publish` names them `playground.html.br` and `playground.html.gz`.

`playground/playground.html` is renamed to `playground/index.html` before this step.

## Composer step

Only when a Composer build is included. In this order:

1. Remove analytics, as today.
2. Insert before `</head>`:
   `<link rel="stylesheet" href="../css/site-shared.css">` and `<link rel="stylesheet" href="../css/composer.css">`.
   Publish `composer.css` with `{{SITE_BASE_URL}}` replaced by the base URL.
3. Insert `site/composer-bar.html` directly after the opening `<body …>` tag.
4. Run the render step with root `../` and current link "Composer".
5. Copy the result to `composer/404.html`.

If `</head>` or the opening `<body …>` tag is not found exactly once, the script stops with a non-zero exit code and this message, and does not report success:

```text
assemble-pages: cannot insert the site bar: expected one <body> and one </head> in composer/index.html
```

## Added output

```text
_site/
├── favicon.svg
├── css/site-shared.css
├── css/composer.css
└── fonts/            # 4 WOFF2 files, 2 licence files
```

The Playground and host folders get their own copies of the stylesheets, fonts and icon they use from `dotnet publish`.

## Self-checks

Added to the existing ones, in both scripts. Each failure stops the script:

- `css/site-shared.css` and the four fonts exist. With Composer, `css/composer.css` too.
- Every page in the table has one `class="site-header"`, contains the version, and has no `{{`.
- `composer/404.html` is identical to `composer/index.html`.
- `playground/playground.html` does not exist.

## Tests

| Check | Where |
| --- | --- |
| Header, version, current link, tab icon and no placeholder on every page | `GitHubPagesStaticSiteE2eTests` |
| Bar and frame in the workspace, no frame on Demos, on another page of this site or on another site with the same folder name, bar follows Composer's theme, no page scrollbar at 1280 and 768px wide | `GitHubPagesStaticSiteE2eTests` |
| Both scripts give identical output | By hand on Windows, [quickstart.md](../quickstart.md) scenario 2 |
| Missing insertion point stops the script | By hand, [quickstart.md](../quickstart.md) scenario 3 |
