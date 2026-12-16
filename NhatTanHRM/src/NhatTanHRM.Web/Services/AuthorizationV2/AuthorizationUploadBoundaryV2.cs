using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticFiles;

namespace NhatTanHRM.Services.AuthorizationV2;

// Preserve historical URLs while preventing static-file delivery from bypassing Identity/resource guards.
public sealed class AuthorizationUploadBoundaryV2(RequestDelegate next)
{
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();
    public async Task InvokeAsync(HttpContext http, ApplicationDbContext db, IAuthorizationStoreV2 store, IWebHostEnvironment environment)
    {
        if (!http.Request.Path.StartsWithSegments("/uploads")) { await next(http); return; }
        http.Response.OnStarting(() => { http.Response.Headers.CacheControl = "private, no-store"; http.Response.Headers["X-Content-Type-Options"] = "nosniff"; return Task.CompletedTask; });
        var actor = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor is null) { http.Response.StatusCode = 401; return; }
        var ct = http.RequestAborted;
        var state = await store.LoadAsync(actor, ct);
        if (state is null) { http.Response.StatusCode = 403; return; }
        using var metadata = db.SuspendAuthorizationScopeV2();
        var path = http.Request.Path.Value!;
        var owner = await db.EmployeeDocuments.IgnoreQueryFilters().Where(d => d.FilePath == path)
            .Select(d => (int?)d.EmployeeID).FirstOrDefaultAsync(ct) ??
            await db.EmployeeProfiles.IgnoreQueryFilters().Where(p => p.AvatarPath == path).Select(p => (int?)p.EmployeeID).FirstOrDefaultAsync(ct);
        var engine = new AuthorizationEngineV2(new RuntimeSnapshotStoreV2(state));
        var allowed = false;
        if (owner.HasValue)
        {
            var resource = await db.Employees.IgnoreQueryFilters().Where(e => e.EmployeeID == owner)
                .Select(e => new AuthorizationResourceV2(e.EmployeeID, e.BranchID, e.DepartmentID)).SingleOrDefaultAsync(ct);
            if (resource is not null)
                allowed = (await engine.AuthorizeAsync(actor, "Employees.View", resource, ct)).Allowed ||
                    owner == state.Account.EmployeeId && (await engine.AuthorizeAsync(actor, "PersonalProfile.View", resource, ct)).Allowed;
        }
        else if (http.Request.Path.StartsWithSegments("/uploads/pending-employee-documents"))
        {
            var request = await db.EmployeeChangeRequests.IgnoreQueryFilters().Where(r => r.Details.Any(d => d.NewValue != null && d.NewValue.Contains(path)))
                .Select(r => new { r.RequestID, r.EmployeeID }).FirstOrDefaultAsync(ct);
            if (request is not null)
            {
                var entry = request.EmployeeID == state.Account.EmployeeId ? EndpointRegistryV2.Find("MyProfile", "RequestDetails", "GET")! :
                    EndpointRegistryV2.Find("EmployeeChangeRequests", "Details", "GET")!;
                var rule = await new EndpointResourceResolverV2(db).ResolveAsync(entry, new Dictionary<string, object?> { ["id"] = request.RequestID }, state.Account, ct);
                allowed = (await new EndpointAuthorizationEvaluatorV2(engine).EvaluateAsync(actor, rule, state.PolicyVersion, ct)).Allowed == true;
            }
        }
        if (!allowed) { http.Response.StatusCode = 404; return; }
        // Uploads are created after publish and therefore are absent from MapStaticAssets.
        // Serve them only after the existing account/resource checks above have succeeded.
        var root = Path.GetFullPath(string.IsNullOrWhiteSpace(environment.WebRootPath)
            ? Path.Combine(environment.ContentRootPath, "wwwroot") : environment.WebRootPath);
        var physical = Path.GetFullPath(Path.Combine(root, path.TrimStart('/')));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!physical.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, comparison) ||
            !File.Exists(physical) || !ContentTypes.TryGetContentType(physical, out var contentType))
        { http.Response.StatusCode = 404; return; }
        await new PhysicalFileResult(physical, contentType) { EnableRangeProcessing = true }
            .ExecuteResultAsync(new ActionContext(http, new RouteData(), new ActionDescriptor()));
    }
}
