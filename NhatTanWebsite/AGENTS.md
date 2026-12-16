# NhatTanWebsite

Independent ASP.NET Core MVC application. No project references, configuration imports, files or database connections from NhatTanHRM. Only WEBSITE_DB is permitted for SQL Server. Never migrate or seed at web startup. Explicit CLI initialization only. All new work stays in this directory. No production deployment or Git operations without user instruction.

Use only `tests/NhatTanWebsite.Tests.csproj` for all tests. Organize test cases and shared fixtures in module folders within that project. Do not create a separate test project for any module.

Application source is in `src/NhatTanWebsite.Web/`, project `src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj`. Keep tests, docs, tools, scripts, deployment, artifacts and logs at workspace root. Preserve the existing assembly name, Identity user-secrets ID and App_Data when reorganizing. Database initialization and schema migration require explicit CLI commands; never run them at web startup.
