# Separate design workspaces

Header, Footer, public page bodies, and system layouts use the same GrapesJS Studio. Canvas and draft/current previews show only the owned part. The published website assembles its shared Header and Footer normally. Opening an editor never publishes or initializes content.

Admin entry points:

- `/admin/site-design/shared/header`: Menu / Header only.
- `/admin/site-design/shared/footer`: Footer only.
- `/admin/site-design`: separate cards for those shared parts and the five system layouts: sectors, brands, news, jobs, contact.
- Individual content records, including jobs, open Studio from their module list. Metadata and navigation links remain accessible separately.

System layouts are documents in the `layouts` module, with immutable slot slugs and normal permission, draft, history and publication rules. The listing block renders current CMS records, filters and pagination at request time. The contact block keeps server validation, entered values and antiforgery protection. The detail extras block keeps property information, related content and job applications current. Saving a Studio project strips rendered data from dynamic blocks rather than freezing the data into HTML or project JSON.

No schema migration is needed. There is no database initialization or seed at normal web startup.

## Local activation

The restricted agent environment cannot stop the original local host or use its Windows SQL encryption facilities. New controller and Razor code becomes active after rebuilding and restarting that host from the user's terminal:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/Update-Local.ps1 -RestartOnly
```

This checks local WEBSITE_DB before stopping the old host. `-RestartOnly` does not publish introduction content or initialize the database. It does not deploy to production.

Read-only snapshots are available at `/preview/header-vi.html`, `/preview/footer-vi.html`, and `/preview/layout-{brands,sectors,news,jobs,contact}-vi.html`, with English equivalents. Import buttons check `/admin/designer/capabilities` before writing, so an older running host cannot receive unsupported layouts. Preview snapshots are excluded from publish output.

## Verification

Use the existing `tests/NhatTanWebsite.Tests.csproj` with `--unified-studio`. Tests start a disposable in-memory Testing host, exercise the actual Studio editor and save API, verify isolation in VI/EN, publish and reopen each shared part/layout, verify live listings/search, contact validation/submission, and job application validation. They never write the live WEBSITE_DB. Results and isolated renders are under `artifacts/unified-studio/`.

`tools/design-studio/export_studio_preview.cjs` exports those renders and CMS draft payloads. Run it after regenerating legacy page review snapshots with `export_system_preview.cjs` so Header previews retain the isolated presentation.
