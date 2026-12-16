using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;
using NhatTanHRM.Data;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.TagHelpers;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class TagHelperCancellationChecks
{
    public static async Task RunAsync(ApplicationDbContext db, Action<string, bool> check)
    {
        async Task<TagHelperOutput> Render(CancellationToken token, IAuthorizationStoreV2 store)
        {
            var http = new DefaultHttpContext { RequestAborted = token };
            http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "user")], "test"));
            var helper = new AuthorizationV2TagHelper(db, store) { ViewContext = new ViewContext { HttpContext = http } };
            var attributes = new TagHelperAttributeList { { "asp-controller", "MyWork" }, { "asp-action", "CopyTask" }, { "asp-route-id", "1" } };
            var context = new TagHelperContext(attributes, new Dictionary<object, object>(), "copy-task");
            var output = new TagHelperOutput("a", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent().SetContent("Copy task")));
            output.Content.SetContent("Copy task");
            await helper.ProcessAsync(context, output);
            return output;
        }

        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var untouched = new CallbackStore(() => throw new InvalidOperationException("Store must not be called"));
        var output = await Render(canceled.Token, untouched);
        check("Aborted Razor request skips authorization IO and suppresses the control", untouched.Calls == 0 && output.TagName is null && output.Content.GetContent() == "");

        using var interrupted = new CancellationTokenSource();
        var interruptedStore = new CallbackStore(() =>
        {
            interrupted.Cancel();
            return Task.FromCanceled<AuthorizationStateV2?>(interrupted.Token);
        });
        output = await Render(interrupted.Token, interruptedStore);
        check("Cancellation during authorization hides the control without completing authorization", interruptedStore.Calls == 1 && output.TagName is null && output.Content.GetContent() == "");

        var unrelatedCancellation = false;
        try { await Render(CancellationToken.None, new CallbackStore(() => throw new TaskCanceledException("Independent cancellation"))); }
        catch (TaskCanceledException) { unrelatedCancellation = true; }
        check("Cancellation with an active HTTP request is not swallowed", unrelatedCancellation);

        var databaseFailure = false;
        try { await Render(CancellationToken.None, new CallbackStore(() => throw new InvalidOperationException("Database failure"))); }
        catch (InvalidOperationException) { databaseFailure = true; }
        check("Actual authorization/database failures still propagate", databaseFailure);
    }

    private sealed class CallbackStore(Func<Task<AuthorizationStateV2?>> load) : IAuthorizationStoreV2
    {
        public int Calls { get; private set; }
        public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default)
        {
            Calls++;
            return load();
        }
    }
}
