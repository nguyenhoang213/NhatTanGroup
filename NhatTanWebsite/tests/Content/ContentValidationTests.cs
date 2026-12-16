using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NhatTanWebsite.Areas.Admin.Controllers;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Models;
using NhatTanWebsite.Services;

namespace NhatTanWebsite.Tests.Content;

internal static class ContentValidationTests
{
    public static async Task Run(Action<bool, string> check, Action<Action, string> reject)
    {
        foreach (var (json, name) in new[]
        {
            ("{\"Title\":\"Test\",\"Sections\":[null]}", "null section"),
            ("{\"Title\":\"Test\",\"Sections\":[{\"Images\":null}]}", "null section images"),
            ("{\"Title\":\"Test\",\"Sections\":[{\"Entries\":[null]}]}", "null section entry"),
            ("{\"Title\":\"Test\",\"Links\":[null]}", "null menu item"),
            ("{\"Title\":\"Test\",\"Links\":[{\"Children\":null}]}", "null menu children"),
            ("{\"Title\":\"Test\",\"Links\":[{\"Children\":[null]}]}", "null nested menu item")
        })
            reject(() => ContentService.Clean(ContentDocument.Parse(json)), "Reject " + name);

        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new PublicContentCache(memory);
        await using var db = new WebsiteDbContext(new DbContextOptionsBuilder<WebsiteDbContext>()
            .UseInMemoryDatabase("content-validation-" + Guid.NewGuid()).Options, cache);
        foreach (var (sections, links) in new[]
        {
            ("[null]", "[]"),
            ("[{\"Images\":null}]", "[]"),
            ("[{\"Entries\":[null]}]", "[]"),
            ("[]", "[null]"),
            ("[]", "[{\"Children\":null}]"),
            ("[]", "[{\"Children\":[null]}]")
        })
        {
            var controller = new ContentController(db, new ContentService(db, cache), new AllowAuthorization())
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
            };
            var model = new EditContentModel
            {
                TranslationKey = Guid.NewGuid(),
                Document = new ContentDocument { Title = "Invalid input" },
                SectionsJson = sections,
                LinksJson = links
            };
            var result = await controller.Edit(model);
            check(result is ViewResult && !controller.ModelState.IsValid,
                "CMS returns validation error for malformed content " + sections + " / " + links);
        }
        check(!await db.Contents.AnyAsync() && !await db.Revisions.AnyAsync() && !await db.Activity.AnyAsync(),
            "Malformed content creates no content, revision or audit records");
    }

    private sealed class AllowAuthorization : IAuthorizationService
    {
        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, string policyName)
            => Task.FromResult(AuthorizationResult.Success());

        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource,
            IEnumerable<IAuthorizationRequirement> requirements) => Task.FromResult(AuthorizationResult.Success());
    }
}
