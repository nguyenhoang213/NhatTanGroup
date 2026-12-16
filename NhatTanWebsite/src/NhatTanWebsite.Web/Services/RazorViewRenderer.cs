using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace NhatTanWebsite.Services;

public sealed class RazorViewRenderer(ICompositeViewEngine views, ITempDataProvider tempData)
{
    public async Task<string> Render(ActionContext context, string path, object model)
    {
        var result = views.GetView(null, path, false);
        if (!result.Success) throw new InvalidOperationException("Không tìm thấy view " + path);
        await using var output = new StringWriter();
        var data = new ViewDataDictionary(new EmptyModelMetadataProvider(), context.ModelState) { Model = model };
        await result.View.RenderAsync(new ViewContext(context, result.View, data,
            new TempDataDictionary(context.HttpContext, tempData), output, new HtmlHelperOptions()));
        return output.ToString();
    }
}
