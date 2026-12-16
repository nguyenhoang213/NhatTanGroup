# Shared Header and remaining public pages

The collection, hospitality sectors, journal, careers, contact and content-detail pages now share the new hospitality design: cream backgrounds, green headings, champagne accents and red actions. Page heading and contact photographs are served from `wwwroot/images/properties/`; a CMS-selected image still takes priority on cards and details. Unknown properties do not inherit another property's photograph. Photo source labels are not displayed.

Lists have clearer search filters, result counts, styled empty states and pagination. Careers use job rows rather than image cards. The existing brand filter is now applied by the controller. Detail pages retain their content, gallery, related content, booking links and application forms. The contact form retains its validation, antiforgery protection, submission action and configured contact details, map and body copy. No real news, jobs or contact details have been invented or published.

## Header in the CMS

Review the shared topbar at:

- https://localhost:7240/preview/header-vi.html
- https://localhost:7240/preview/header-en.html

Select **Đưa vào Menu → Header** to save the design to the existing `menus/header` document, then confirm publication in the normal CMS preview. Afterwards it is editable under **Menu → Header → Thiết kế**. The Header keeps its dynamic navigation and language widgets; menu links remain in the Header document's link list, and switching language preserves the current page/module. This operation does not modify homepage content. Import requires an authenticated account with menu publication permission. The operation is not automatically run when opening a preview.

The export tool uses the application's own legacy-to-Studio conversion for Header markup and the self-contained `hospitality-header.css`. Source: `_LegacyHeader.cshtml`. The browser importer locates only actual Designer entries in the selected module; unsupported menu documents such as footer social links are excluded.

## Page previews and runtime

The preview index at https://localhost:7240/preview/site-vi.html links to all refreshed page types and their English counterparts. Preview fixtures are explicitly labeled as sample layout content. Their forms do not submit and ephemeral antiforgery inputs are removed from exported snapshots. Preview HTML and import JSON are excluded from production publish output.

`tools/design-studio/export_system_preview.cjs` generates snapshots and the Header import payload from the isolated test renders. Page layouts and controller behavior are source-code changes and require the local application to be rebuilt/restarted to become active. Publishing the Header through the existing CMS does not require a restart. The current agent environment cannot stop the original host or access its Windows SQL encryption facilities; those restrictions have not been bypassed.

The page styles are imported by `signature.css`, so the existing local host can serve their static CSS updates immediately. New Razor markup and filtering behavior require the updated application assembly.

For a code-only local restart without replacing a saved introduction, run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/Update-Local.ps1 -RestartOnly` outside the restricted agent environment. This checks local WEBSITE_DB, rebuilds and restarts the application but does not publish or initialize content. The default mode of that script retains its earlier explicit introduction-publication behavior.

## Validation

All checks run through the existing `tests/NhatTanWebsite.Tests.csproj`:

- `--hospitality-system`: VI/EN list and detail pages at 1440/768/390px, local image loading, page titles, overflow, pagination, job brand filtering, empty search, contact validation and isolated submission.
- `--hospitality-header-import`: real CMS Header import, retained dynamic widgets, publication on public pages, preservation of homepage content, mobile drawer, contextual language switching and reopening editable components in Studio.
- `--hospitality-system-live`: read-only checks of the exported local previews and Header button.

Mutation checks run against the in-memory Testing host and never modify the live WEBSITE_DB. Results, render snapshots and screenshots are in `artifacts/hospitality-system/`. No Git operations, production deployment, migration or normal-startup seeding is part of this work.
