using Microsoft.AspNetCore.Mvc.Razor;

namespace NhatTanHRM.Services;

public sealed class SystemWorkViewLocations : IViewLocationExpander
{
    public void PopulateValues(ViewLocationExpanderContext context) { }
    public IEnumerable<string> ExpandViewLocations(ViewLocationExpanderContext context, IEnumerable<string> viewLocations) =>
        context.ControllerName == "SystemWork" ? viewLocations.Concat(["/Views/MyWork/{0}.cshtml"]) : viewLocations;
}
