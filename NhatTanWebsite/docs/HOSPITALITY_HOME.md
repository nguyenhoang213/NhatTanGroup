# Hospitality homepage

The homepage now focuses on the owner's hospitality collection: 11 accommodation properties, Café Nhật Tân and Nhà hàng Nhật Tân. Phương Đông remains excluded during renovation. Content is provided in Vietnamese and English, using the existing red, cream and green visual identity and the existing shared header/footer.

The hero shows the actual Lê Trọng Tấn room photograph. Featured properties are Lê Trọng Tấn, Zen Shunga and Sapa Symphony, followed by the full 11-property directory. Café and restaurant have separate panels with the owner's confirmed Facebook links; no unverified photographs or menus are invented. Every photograph uses a local file under `wwwroot/images/properties/`. No photo source labels, star ratings, room availability or review scores are presented.

Default Razor content is `_HospitalityHome.cshtml`, styled by `hospitality-home.css`. Existing published VisualPage designs continue to take precedence; unpublished homepages retain their existing empty state. Studio legacy conversion imports the new default content, and the normal shared layout is retained.

Local review:

- https://localhost:7240/preview/home-vi.html
- https://localhost:7240/preview/home-en.html

The preview's **Áp dụng thiết kế** button authenticates through the existing CMS, saves a version-checked draft in the `home` module and opens the normal CMS preview for publication confirmation. It does not modify the introduction or publish any unrelated drafts. The selected language is imported separately. Static previews and import payloads are excluded from production publish output. `tools/design-studio/export_home_preview.cjs` regenerates them from the verified Razor renders.

Checks run only through `tests/NhatTanWebsite.Tests.csproj`:

- `--hospitality-home`: isolated in-memory render checks at 1440/768/390px, both languages, actual local image loading, CTA navigation, all properties, mobile navigation and single header/footer.
- `--hospitality-home-import`: isolated CMS draft import, CSS survival without the standalone stylesheet, mobile layout, confirmed publication and preservation of the introduction.
- `--hospitality-home-live`: read-only checks of the local preview on the existing host, including Apply button visibility.

Node and Playwright can be selected through `WEBSITE_NODE_EXECUTABLE` and `WEBSITE_PLAYWRIGHT_PACKAGE`; isolated web assemblies through `WEBSITE_TEST_ASSEMBLY`. Results and screenshots are written to `artifacts/hospitality-home/`. No production deployment or Git operations are part of this change.
