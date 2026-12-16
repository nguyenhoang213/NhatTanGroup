namespace NhatTanWebsite.Services;

public static class HospitalityImages
{
    public static string? For(string module,string title,string slug)
    {
        if(module=="sectors"&&slug=="khach-san")return "/images/properties/le-trong-tan.jpg";
        if(module!="brands")return null;
        var files=new Dictionary<string,string>{["vinh-ngoc"]="vinh-ngoc",["dong-tru"]="dong-tru",["thang-long"]="thang-long",["le-trong-tan"]="le-trong-tan",["zen-shunga"]="zen-shunga",["zenshunga"]="zen-shunga",["vinh-thanh"]="vinh-thanh",["vuon-dao"]="vuon-dao",["sapa-symphony"]="sapa-symphony"};
        foreach(var value in new[]{slug,ContentService.Slug(title)})
        {
            var key=value;
            foreach(var prefix in new[]{"khach-san-","nhat-tan-","hotel-"})if(key.StartsWith(prefix,StringComparison.Ordinal))key=key[prefix.Length..];
            if(key.EndsWith("-hotel",StringComparison.Ordinal))key=key[..^6];
            if(files.TryGetValue(key,out var file))return "/images/properties/"+file+".jpg";
        }
        return null;
    }
}
