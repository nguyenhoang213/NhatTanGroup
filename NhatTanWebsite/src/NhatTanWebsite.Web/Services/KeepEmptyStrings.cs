using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
namespace NhatTanWebsite.Services;
public sealed class KeepEmptyStrings : IDisplayMetadataProvider
{
    public void CreateDisplayMetadata(DisplayMetadataProviderContext context)
    {if(context.Key.ModelType==typeof(string))context.DisplayMetadata.ConvertEmptyStringToNull=false;}
}
