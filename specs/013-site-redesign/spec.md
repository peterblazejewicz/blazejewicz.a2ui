# Feature Specification: Website Redesign

**Feature Branch**: `feat/website-overhaul`

**Created**: 2026-12-30

**Status**: Draft

**Protocol Versions**: N/A (no wire-protocol changes; the Playground keeps showing v0.9, v0.9.1 and v1.0 examples)

**Affected Scope**: Static site (`site/`) / Samples (`A2Ui.Blazor.Gallery.Client`, `A2Ui.Blazor.Gallery`, `A2Ui.Blazor.Composer.Host`, `A2Ui.Avalonia.Composer.Host`) / Tooling (`tools/assemble-pages.sh`, `tools/assemble-pages.ps1`) / Tests / Docs. No changes under `src/`.

**Upstream References**: `catalogs/basic/v1/examples/flight-status.json` and `login-form.json` (read-only, shown on the site)

**Input**: User description: "Update the GitHub Pages site to match the redesign on the design canvas (https://claude.ai/code/artifact/08515cb0-7ad2-4c1f-9b84-20304764377b) and its hand-off. Match how it looks, using this codebase's own components and conventions. Keep the work pragmatic and modern: minimal ceremony, simple and readable code, reuse where we can, code written for the people who maintain it."

**Design source**: [design-handoff.md](./design-handoff.md) holds the exact copy, colours, sizes and states. This spec says what must be true and cites hand-off sections (for example, "hand-off 5.2") instead of repeating them. Where the two differ, this spec wins; the differences are listed under [Assumptions](#differences-from-the-hand-off).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Understand the project from the landing page (Priority: P1)

A .NET developer opens the landing page to decide whether the library is worth trying. They see what A2UI is, watch three real messages become a screen, compare the two renderers, and find out how to install it and what its limits are.

**Why this priority**: This is the entry point to everything else, and it brings in the shared look (colours, fonts, header) that the other pages reuse. It is useful even if nothing else ships.

**Independent Test**: Assemble the site, open the landing page in light and dark at the listed widths, and compare it with the canvas artboards "Landing, light", "Landing, dark" and "Landing, phone".

**Acceptance Scenarios**:

1. **Given** a first-time visitor on a desktop screen, **When** the page opens, **Then** the headline, the one-paragraph explanation, the "Open the Playground" and "Get started" actions and the "Pre-1.0 and not on nuget.org yet" note are visible without scrolling.
2. **Given** the visitor scrolls down, **When** they read the page, **Then** the sections appear in this order with the copy from hand-off 5: hero, "Three messages, one screen", "Same JSON, two renderers", Install, "Read the docs", footer.
3. **Given** the "Three messages, one screen" section, **When** the visitor compares it with the v1.0 Flight Status example in the Playground, **Then** the message names, their order and the values shown are the same.
4. **Given** a visitor copies the install steps, **When** they follow them on a clean package cache, **Then** the package restores, because both feeds are configured and no command uses `--source`.
5. **Given** a visitor uses a screen reader, **When** they read the page, **Then** the hero diagram is announced once as a single figure, each small surface picture in "Three messages, one screen" is announced at most once, and the links that open each renderer in Composer have distinct names that include the renderer.
6. **Given** the visitor's system is set to dark, **When** the page opens, **Then** the dark palette is used, with no theme button and no script on the page.
7. **Given** the text about Blazor Hybrid, accessibility, download size and release status, **When** it is compared with `docs/getting-started.md`, `docs/architecture.md` and `docs/composer-dx.md`, **Then** the page claims nothing those documents do not support.
8. **Given** a phone-width screen, **When** the page opens, **Then** the diagram and the file paths are hidden, the content is in one column, the footer facts are two by two, and the page does not scroll sideways.

---

### User Story 2 - Try examples in the Playground workbench (Priority: P2)

A developer opens the Playground, picks an example, steps through its messages one at a time, and looks at the JSON, data model, events, telemetry and host code beside the rendered result.

**Why this priority**: The Playground is the strongest proof that the library works. It is also the largest change, so it follows the shared look from User Story 1.

**Independent Test**: Open the Playground, and run the pick, step, edit, share and inspect flow in light and dark. Then open the hosted gallery at `/server`, `/wasm` and `/auto` and confirm the same flow works there.

**Acceptance Scenarios**:

1. **Given** a visitor opens the Playground without a share link, **When** loading finishes, **Then** Flight Status (v1.0) is selected and visible in the list, all its messages are applied, and the JSON tab is open.
2. **Given** an example with three messages, **When** the visitor chooses the second message, **Then** the surface shows the result of exactly the first two messages, whether they moved forward or back, and the counter reads "2 of 3 messages applied".
3. **Given** the version select, **When** it opens, **Then** it offers "v1.0 (36)", "v0.9 and v0.9.1 (43)" and "All (79)" with counts taken from the loaded examples, and v1.0 is selected.
4. **Given** the version select is on "v0.9 and v0.9.1 (43)" or "All (79)", **When** examples share a name, **Then** each row shows its protocol version, and rows from the minimal example set also say "minimal", so no two rows look the same.
5. **Given** the visitor chooses "Custom catalog sample" or "Kitchen sink, all 18 components" in the list, **When** they then choose any other example, **Then** that example is shown and the special entry is no longer active.
6. **Given** the visitor types invalid JSON and chooses "Render JSON", **When** parsing fails, **Then** the message appears next to the editor, their text is kept, and the last good surface stays.
7. **Given** a valid share link, **When** it is opened, **Then** the shared surface is shown and stays after the examples finish loading. **Given** a bad or oversized link, **Then** the error is shown and stays, and no empty surface area appears.
8. **Given** the visitor chooses "Copy share link", **When** the browser allows copying, **Then** "Link copied" is announced; **When** it does not, **Then** the link is shown so it can be copied by hand.
9. **Given** the hosted gallery, **When** it opens in any render mode, **Then** it uses the new layout and keeps its own heading, "Render modes" navigation and mode badge. It does not show the "Your JSON is not sent to a server" note. **When** `/wasm-stream` opens, **Then** its stream still renders and its text and controls are readable in the new styles.
10. **Given** any example is shown, **When** the visitor switches the preset or the theme, **Then** the surface changes to that look, and the example, applied messages and edited JSON stay as they were.
11. **Given** a narrow screen, **When** the Playground opens, **Then** examples, surface and inspector stack in that order and the examples list scrolls inside its own area.
12. **Given** an example is shown, **When** the visitor moves through the inspector tabs with the arrow, Home and End keys, **Then** each tab shows its content from hand-off 6.3, and Data model, Events and Telemetry match what has been applied and done so far.

---

### User Story 3 - Know whose work is on screen in Composer (Priority: P3)

A visitor opens Composer from this site. A bar at the top says which site they are on and links back, and a labelled teal frame shows which part of the screen is this project's renderer.

**Why this priority**: Composer is another project's app hosted on this site, and today nothing tells visitors that. The bar and the frame depend on each other, because the bar's text mentions the frame, so they ship together.

**Independent Test**: Assemble the site with Composer included, open each renderer in the workspace, switch Composer's theme, then open the Demos page.

**Acceptance Scenarios**:

1. **Given** Composer is open, **When** the visitor looks at the top of the page, **Then** the site bar shows the project name, version and site links with Composer marked as current, plus the sentence explaining the teal frame.
2. **Given** either of this site's renderers is loaded in the workspace, **When** the preview shows, **Then** it has the teal frame and the label "Blazor renderer by Blazejewicz.A2Ui" or "Avalonia renderer by Blazejewicz.A2Ui".
3. **Given** the Demos page, or a renderer that is not one of this project's two hosts, **When** previews show, **Then** none of them has the frame.
4. **Given** the visitor uses Composer's own theme button, **When** the theme changes, **Then** the bar and the frame change with it, whatever the system theme is.
5. **Given** any window size, **When** Composer is open, **Then** it fills the space below the bar exactly and the page has no second scrollbar.
6. **Given** a nested address such as `/composer/demos` is opened directly, **When** it loads, **Then** the bar is there and its links work.

---

### User Story 4 - Get a useful page when opening a renderer host directly (Priority: P4)

Someone follows a "Direct host" link and lands on a renderer page meant to run inside Composer. The page explains this and points them to Composer or the Playground.

**Why this priority**: It is the smallest and least visited surface, and the current notice already covers the basics.

**Independent Test**: Open `/blazor-composer/` and `/avalonia-composer/` directly in light and dark, then load each inside Composer and confirm nothing changed there.

**Acceptance Scenarios**:

1. **Given** either host address is opened directly, **When** the page loads, **Then** it shows the site header, the explanation, links to Composer and the Playground, and the address options table from hand-off 8, and the renderer does not start downloading.
2. **Given** either host runs inside Composer, **When** a surface renders, **Then** none of the new page content shows, rendering and size reports are as before, and the download stays within its current budget.

---

### Edge Cases

- What happens when an example or pasted JSON has many messages? The message buttons wrap onto more lines. There is no separate mode for long lists; the longest built-in example has six messages.
- What happens when no example matches the filter? The list says "No example matches that name."
- What happens when the examples fail to load? The existing error message is shown in place of the surface.
- What happens when all messages are reset, or only `createSurface` is applied? The surface area shows the matching hint from hand-off 6.2, not a blank box.
- What happens when a new Composer version removes the place where the bar is inserted? Assembling the site fails with a clear message instead of publishing without the bar.
- What happens when a new Composer version renames the elements the frame relies on? An automated check fails, because the frame would otherwise disappear silently.
- What happens when the site is assembled without Composer? It still succeeds, as today.
- What happens when a contributor runs the Playground or a host page locally, without the assembled site? The host pages work with no console errors. The Playground says that it could not load the examples, because only the assembled site has `examples.json`, and that missing file is its one console error. The kitchen sink, the custom catalog sample and pasted JSON still work.
- What happens in Windows contrast themes? Selected rows, tabs and messages can still be told apart. No automated test covers this, so it is checked by hand in the maintainer's review (SC-012, canvas match).

## Requirements *(mandatory)*

### Functional Requirements

#### Shared look

- **FR-001 (shared look)**: The landing page, Playground, Composer site bar and host pages MUST use the colours, type, spacing and shapes in hand-off 4, in both light and dark.
- **FR-002 (one definition)**: Site colours, font declarations and header styling MUST each be defined in one place and reused by every surface. A surface only decides whether light or dark applies; it does not repeat the values.
- **FR-003 (self-hosted fonts)**: Inter and JetBrains Mono MUST be served from the site itself, include the characters in "Błażejewicz", and ship with their licence files and a `NOTICE` entry.
- **FR-004 (site header)**: The landing page, Playground, Composer page and host pages MUST show the same project name and links (Overview, Playground, Composer, Docs, GitHub) with the current page marked, as in hand-off 5.1. On narrow screens the links wrap; there is no menu button. The hosted gallery does not get this header, because Overview and Composer do not exist there.
- **FR-005 (version from the build)**: The header on every page of the assembled site MUST show the version taken from the build. No page may contain a hand-typed library version, including the Composer bridge version in the install section, or show an unreplaced placeholder.
- **FR-006 (nothing external)**: The landing page, Playground and host pages MUST NOT request anything from another origin, and MUST keep their current content security policies unchanged. The only exception is images, audio and video that a chosen example, pasted JSON or an opened share link points to. The landing page MUST stay free of scripts and inline styles.

#### Landing page

- **FR-007 (landing content)**: The landing page MUST contain the sections, copy, links and footer in hand-off 5, and the sentence under "Same JSON, two renderers" from the canvas: "Each one runs in the browser and on the desktop, and draws all 18 Basic Catalog v1 components."
- **FR-008 (illustrations)**: The hero diagram and the surface pictures in the three-message section MUST follow the constitution's "Landing page illustrations" rule: they are drawn in the page, add no image files, are not presented as screenshots, and are announced to assistive technology at most once each. The messages and values in both places MUST come from the v1.0 Flight Status example. The four existing captures MUST still show how each renderer really looks, and no captures are added.
- **FR-009 (claims we can back up)**: Statements about Blazor Hybrid, accessibility, download size and release status MUST stay within the limits in hand-off 5.2 and 5.4. In particular, WCAG 2.2 AA is claimed for the web renderer only, and no Hybrid platform is described as tested.
- **FR-010 (install steps)**: The install section MUST match the local-feed setup in `docs/getting-started.md` and MUST NOT use `--source`.

#### Playground

- **FR-011 (workbench layout)**: The Playground MUST show examples, surface and inspector as three columns that wrap and stack as space runs out (hand-off 6 and 10).
- **FR-012 (example list)**: Visitors MUST be able to filter examples by name and protocol version, and choose the Kitchen sink and Custom catalog sample from the same list. Rows that share a name MUST be distinguishable. The selected row MUST be visible on load without moving the page.
- **FR-013 (message stepping)**: Visitors MUST be able to jump to any message, go to the next one, and reset. The surface MUST always match exactly the number of messages applied, and the counter MUST be announced to assistive technology.
- **FR-014 (inspector)**: The inspector MUST offer JSON, Data model, Events, Telemetry and Host code tabs, with JSON open first and the content in hand-off 6.3. Tabs MUST work with the arrow, Home and End keys.
- **FR-015 (edit and share)**: Visitors MUST be able to render edited JSON and copy a share link. Failures MUST leave their text and the last good surface in place.
- **FR-016 (preset and theme)**: Visitors MUST be able to switch between "Fluent 2" and "Composer look", and between light and dark.
- **FR-017 (keep earlier Playground rules)**: The rules from spec 011 (docs onboarding fixes) MUST still hold for the Playground and gallery headings, and for share links or their errors surviving the example load. Its rule for the first example changes: the Playground and the hosted gallery MUST open with the v1.0 Flight Status example instead of Login Form.
- **FR-018 (hosted gallery)**: The hosted gallery at `/server`, `/wasm` and `/auto` MUST work in the new layout and keep its own heading, render-mode navigation and mode badge. The streaming demo at `/wasm-stream`, which shares its styles, MUST stay readable and working.
- **FR-019 (showcase captures unchanged)**: The test page that captures the showcase screenshots shares the gallery's stylesheet. The new fonts and colours MUST NOT change what it captures.

#### Composer page

- **FR-020 (site bar)**: Composer on this site MUST have the bar in hand-off 7.1. The bar MUST follow Composer's own theme, and its styles and Composer's MUST NOT affect each other.
- **FR-021 (preview frame)**: This site's two renderers MUST have the labelled teal frame in Composer's main workspace, and only there (hand-off 7.2).
- **FR-022 (added at assembly)**: The bar and frame MUST be added when the site is assembled, without editing Composer's source or the renderer hosts. Both assemble scripts MUST give the same result, include the not-found page, and stop with a clear error if the bar cannot be inserted.
- **FR-023 (frame check)**: An automated browser check MUST confirm that the bar and frame show in the workspace and that the frame does not show on the Demos page.

#### Host pages

- **FR-024 (direct-open page)**: Both host pages, opened directly, MUST show the content in hand-off 8 without starting the renderer.
- **FR-025 (embedded hosts unchanged)**: Inside Composer, both hosts MUST look and behave as they do today and stay within their current download budgets.

#### Quality and upkeep

- **FR-026 (accessible)**: All new page content MUST meet WCAG 2.2 AA and work by keyboard, with the focus, landmark, heading and skip-link rules in hand-off 9. Automated accessibility checks cover only the hosted gallery today; they MUST also cover the landing page, Playground and both host pages.
- **FR-027 (responsive)**: Pages MUST work from 320px wide and at 200% zoom. Only code, tables and tab rows may scroll sideways, never the page.
- **FR-028 (no motion)**: State changes in the site's own pages and controls MUST be instant, with no transitions or entrance animations. Rendered library components keep the transitions in their own styles.
- **FR-029 (plain, reusable code)**: The work MUST extend the existing pages, workspace component, scripts and shared gallery code, and MUST NOT add a framework, a CSS or JavaScript build step, or a runtime dependency. Markup, styles, handlers and state that the redesign makes unused MUST be removed in the same change.
- **FR-030 (tests keep their purpose)**: Where a control changes, its test MUST be updated to check the same behaviour through the new control. Removing a test is acceptable only when the behaviour itself is gone.
- **FR-031 (docs stay true)**: Docs that describe the changed controls or the site assembly MUST be updated, at least `docs/composer-dx.md` and `samples/A2Ui.Blazor.Gallery/README.md`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: On a 1280 by 900 screen, a first-time visitor can see what the project does, which two UI frameworks it supports, that it is pre-1.0, and how to try it, without scrolling.
- **SC-002**: The landing page, Playground and Composer can be reached from every page of the site in one click.
- **SC-003**: When opened, the landing page, Playground and both host pages make zero requests to other sites and report zero errors in the browser console, and "Błażejewicz" shows in the site font with no substituted letters.
- **SC-004**: Text has a contrast of at least 4.5:1, and the borders of inputs, selects and text areas at least 3:1, in both themes (disabled controls are exempt, as in WCAG 2.2), and automated accessibility checks report zero violations on the landing page, Playground and both host pages.
- **SC-005**: At 320, 390, 768, 1024, 1280 and 1440px wide, and at 200% zoom, the landing page, Playground and host pages do not scroll sideways, and every control on them can be used with the keyboard alone.
- **SC-006**: For all 79 examples, choosing any message shows the same surface as applying the messages up to it one by one.
- **SC-007**: All valid share links open the shared surface, and all bad or oversized ones show an error that stays visible.
- **SC-008**: In Composer, the teal frame shows on both of this site's renderers in the workspace, on none of the Demos previews, and on no renderer other than this project's two hosts.
- **SC-009**: Changing a site colour in one place updates every surface that uses it.
- **SC-010**: The showcase screenshots are the same before and after the redesign, and both renderers stay within their current download budgets inside Composer.
- **SC-011**: Assembling the site on Windows and on Linux gives the same pages.
- **SC-012**: Each page matches its canvas artboards in a side-by-side review by the maintainer, and no state change in the site's own controls is animated. The canvas has light and dark artboards for the landing page, Playground and Composer. It has only a light one for the host pages, so in dark they are compared with the colours in hand-off 4.
- **SC-013**: All repository and static-site checks pass, every behaviour that still exists keeps a test, and a search of the docs and the site's code finds no leftovers of the removed controls.
- **SC-014**: Every page of the assembled site shows the same version as the build, and none shows an unreplaced placeholder.

## Assumptions

### Differences from the hand-off

These points were checked against the canvas and the repository. This spec takes the choice given here:

- **No special mode for long message lists.** The hand-off suggests hiding the message buttons above eight messages and adding "Apply all". No built-in example has more than six, and wrapping buttons handle pasted JSON, so the extra mode is left out.
- **One header size.** The canvas shows the project name at 16px on the landing page and 17px elsewhere. The shared header uses 17px everywhere.
- **The Playground opens with Flight Status.** The hand-off and the canvas show Login Form. See the maintainer's decisions below.
- **Inter inside rendered components applies to the Playground and gallery workspace only, for both presets.** The hand-off limits it to Fluent 2, but the Composer preset sets no font, so "Composer look" would fall back to Segoe UI. The hand-off also says "on the website", but the hosts inside Composer must stay unchanged, so they keep the library's font. The capture test page is excluded for the same reason (FR-019, showcase captures unchanged).
- **The Composer stylesheet does not repeat colour values.** The CSS in hand-off 7.2 sets three site colours again for Composer's light and dark themes. FR-002 (one definition) applies instead: that stylesheet only decides whether light or dark applies.
- **Example media still loads from other sites.** Hand-off 14 says no request leaves the site from the Playground. That holds when it opens, but some of the 79 examples link to images, audio or video on other sites, and the unchanged content security policy allows them (FR-006, nothing external).
- **Quiet button borders are intended.** Secondary buttons keep the light border from the canvas, which is below 3:1. Their text label identifies them, so the 3:1 rule covers inputs, selects and text areas only (SC-004, contrast).
- **Two more pages share the gallery stylesheet.** The hand-off does not mention `/wasm-stream` or the capture test page. Both are covered here.
- **Host code tab shows the Blazor snippets only**, with a link to the Avalonia setup, as on the canvas. The Avalonia snippets stay in the shared code, because the Avalonia gallery and the docs checks use them.

### Decisions by the maintainer (2026-12-30)

These settle the open points in hand-off 13 and the ones found while planning:

- **AI transparency note**: the base text only. It does not say "and reviewed by the maintainer".
- **Start theme**: the Playground starts in light, as today, and does not follow the system theme.
- **First example**: Flight Status instead of Login Form, in the Playground and the hosted gallery. Login Form opens with three validation errors, and Flight Status is the example the landing page explains. This replaces the first-example rule of spec 011 (docs onboarding fixes).
- **Font**: Inter inside rendered components for both presets.
- **Titles**: "Your JSON" after rendering edited JSON, "Shared JSON" after opening a share link.
- **Error for JSON that creates no surface**: "The JSON has no createSurface message, so there is nothing to show."

### Other assumptions

- The frame recognises this project's hosts by their full address on this site, filled in at assembly. Folder names alone (`/blazor-composer/`, `/avalonia-composer/`) are not enough, because any page on another site could use them and get this project's label. A copy of the hosts on another site gets no label in this Composer.
- Composer keeps its own fonts, which it loads from Google, and its own colours. The "nothing external" rule does not cover the Composer page.
- The local Composer proxy (`tools/composer-dev.mjs`) does not get the bar or frame, because they exist only in the assembled site.
- The Avalonia desktop gallery is not redesigned, so the two galleries will no longer look alike.
- Out of scope: design tokens, library component styles, `src/`, Composer's source, a Blazor Hybrid sample, and the read-only upstream folders.
