using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
namespace NhatTanAccounting.Services;
// HTML number inputs and pasted grids post invariant decimals even in a Vietnamese UI.
public class DecimalBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext c)=>c.Metadata.ModelType==typeof(decimal)||c.Metadata.ModelType==typeof(decimal?)?new DecimalBinder():null;
}
public class DecimalBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext c)
    {
        var v=c.ValueProvider.GetValue(c.ModelName);if(v==ValueProviderResult.None)return Task.CompletedTask;
        c.ModelState.SetModelValue(c.ModelName,v);
        if(string.IsNullOrWhiteSpace(v.FirstValue)&&c.ModelType==typeof(decimal?)){c.Result=ModelBindingResult.Success(null);return Task.CompletedTask;}
        if(decimal.TryParse(v.FirstValue,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingWhite|NumberStyles.AllowTrailingWhite,CultureInfo.InvariantCulture,out var value))c.Result=ModelBindingResult.Success(value);
        else c.ModelState.TryAddModelError(c.ModelName,"Số không hợp lệ. Dùng dấu chấm cho phần thập phân, không dùng dấu phân cách hàng nghìn.");
        return Task.CompletedTask;
    }
}
