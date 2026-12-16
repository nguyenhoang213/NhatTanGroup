# Hospitality introduction

Photo source labels and links were removed from the visible introduction at the owner's request. The hero caption now shows only the property name; missing images display a neutral photography-coming-soon message. The original source URLs remain in the internal photo-source manifest. The local preview and CMS import payload have been regenerated with this change.

The default `/vi/pages/gioi-thieu` and English counterpart now introduce the hospitality collection. Published VisualPage designs retain precedence. The legacy-to-Studio conversion imports the same introduction and suppresses the extra page title and featured image; editing and publishing remain explicit CMS actions.

The owner supplied 12 properties, in order: Vĩnh Ngọc, Đông Trù, Thăng Long, Lê Trọng Tấn, Zen Shunga Hotel, Vĩnh Thanh, Vườn Đào, An Phú, Love Hotel, Sapa Symphony, Red River and Phương Đông. Phương Đông is temporarily excluded at the owner's request because it is under renovation. The displayed collection therefore has 11 accommodation properties, one Café Nhật Tân and one Nhà hàng Nhật Tân.

Owner-confirmed social pages:

- Love Hotel: https://www.facebook.com/nhattanlovehotel
- Café: https://www.facebook.com/cafenhattan
- Restaurant: https://www.facebook.com/nhahangnhattandonganh

Eight properties have photo source references: Vĩnh Ngọc, Đông Trù, Thăng Long, Lê Trọng Tấn, Zen Shunga, Vĩnh Thanh, Vườn Đào and Sapa Symphony. Six are from the official group website. Zen Shunga uses its Airpaz listing and Sapa Symphony its Klook listing. Their original URLs and attribution are recorded in `tools/design-studio/about-photo-sources.json`. The hero references the local Vĩnh Ngọc reception photo. No concept images are presented as property photographs.

At the owner's request, every property image reference now uses `/images/properties/<name>.jpg`, backed by `src/NhatTanWebsite.Web/wwwroot/images/properties/`. External image hosts are no longer added to the Content Security Policy. The original source remains a citation link only. Run `scripts/Import-AboutPhotos.ps1` explicitly to download and validate the JPEGs into that folder; a Playwright-based alternative is `tools/design-studio/download_about_photos.cjs`. Both preserve existing valid files and report failures. The import attempt was blocked by network access restrictions, so no source photo files have been downloaded yet. Missing files use the unavailable-image state. Do not interpret local references as proof that the files are present.

Photos still awaiting verified accessible sources: An Phú, Love Hotel, Red River, café and restaurant. Facebook blocked automated access to the owner-confirmed pages. These remain without attributed property photos; unrelated photographs have not been substituted.

The group website names its Vĩnh Thanh photo “Khách sạn Nhật Tân 2” and associates it with Vĩnh Thanh on the homepage. This should be checked against newer owner photos when available. Booking names may differ across channels; no speculative mapping of VEC or Vĩnh Ngọc II to the owner's property list was made. Prices, review scores and star ratings are not frozen into the page.

Validation: build the existing `tests/NhatTanWebsite.Tests.csproj`, then run it with `--hospitality-about`. This launches a private in-memory Testing host, logs in with ephemeral credentials, publishes fixtures only in memory, checks Vietnamese and English at 1440/768/390px, tests navigation and checks Studio conversion defaults. Set `WEBSITE_NODE_EXECUTABLE` and `WEBSITE_PLAYWRIGHT_PACKAGE` if Node/Playwright are outside the normal executable/module paths. `WEBSITE_TEST_ASSEMBLY` can point to an isolated build. Screenshots and results are written to `artifacts/hospitality-about/`. Remote image requests are deliberately blocked during these checks; they do not establish external image availability.

The requested sentence “Chăm chút từng điểm chạm.” was removed from the admin dashboard.

## Updating the running local website

An additional update attempt built successfully and passed all 10 publication checks, then stopped at the read-only database status check with SQL error 20 (Windows encryption/certificate access unavailable). The original host was not stopped and no SQL publication occurred.

A static local preview is now available immediately on that existing host:

- http://localhost:5240/preview/hospitality-vi.html
- http://localhost:5240/preview/hospitality-en.html

These snapshots were exported from the verified Razor render using `tools/design-studio/export_about_preview.cjs`. They are marked noindex, clearly labeled as previews, and excluded from production publish output. Viewing them does not access SQL or publish CMS content. Run the existing test project with `--hospitality-local-preview` to check HTTP, property count, café/restaurant, responsive styles, Apply button visibility and mobile navigation on the real local host. All 26 checks passed at 1440/390px in both languages; results and screenshots are in `artifacts/hospitality-about/`.

## Applying through the running CMS

The static preview now has an **Áp dụng thiết kế** button and a sibling JSON design payload. It uses existing authenticated CMS routes to locate or create the introduction, saves a version-checked draft with an antiforgery token, then opens the real CMS preview. The user selects **Áp dụng bản nháp** and confirms publication in the existing CMS dialog. The backend is the original running host, so this flow does not depend on the agent's blocked direct SQL connection or a restart. A session and publication permission are required. Anonymous clicks go to login before any write; a GET to the preview never starts an import automatically.

For the original localhost ports, open the preview via `https://localhost:7240/preview/hospitality-vi.html` so the secure Identity cookie is available. Clicking from HTTP first navigates to the HTTPS preview. If login is required, return to the preview and click the button again. The import updates only the selected language; it does not publish unrelated drafts. CSS logical spacing declarations are converted to the properties supported by the existing CMS sanitizer.

Run `tests/NhatTanWebsite.Tests.csproj` with `--hospitality-cms-import` for the isolated end-to-end test. All nine checks passed: real Apply button, retained properties, local image references, sanitized spacing, mobile layout, confirmed publication, anonymous login enforcement, no anonymous writes and no JavaScript errors. This test publishes only in memory; it does not publish content in the real WEBSITE_DB.

Run `./scripts/Update-Local.ps1` from PowerShell under the Windows account that runs the existing local website. It builds the existing test project into an isolated output, runs 10 publication checks, verifies local WEBSITE_DB, identifies the website listening on port 7240, publishes only the VI/EN introduction via an explicit CLI, restarts the host on the original ports and verifies the public introduction returns HTTP 200. Previous introduction drafts and publications remain in CMS revision history. It does not publish the homepage, initialize data or migrate schema.

The CLI `--publish-hospitality-introduction` requires Development and a local SQL Server WEBSITE_DB. It refuses ambiguous documents, pending slug changes and mismatched translation groups. Both languages are published within a database transaction. The corresponding unit checks run with `--hospitality-publication` in the existing test project and never access SQL Server.

During the attempted local update, Windows denied stopping the original website process. A temporary host was started on port 5250 but could not access the Windows SQL encryption facilities; it was then stopped. The original host remains running on ports 7240/5240. Its public introduction returned HTTP 404 because the introduction had not been published. Neither the live database nor the original running process was changed by that attempt. The update script is ready for execution outside the restricted agent environment.
