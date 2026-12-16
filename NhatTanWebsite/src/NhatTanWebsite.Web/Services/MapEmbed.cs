using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.WebUtilities;

namespace NhatTanWebsite.Services;

public static class MapEmbed
{
    private static string Input(string? value)
    {
        var input=(value??"").Trim();
        if(input.Length>4000)throw new ArgumentException("Địa chỉ hoặc liên kết bản đồ quá dài.");
        if(input.StartsWith('<'))
            input=new HtmlParser().ParseDocument(input).QuerySelector("iframe")?.GetAttribute("src")??throw new ArgumentException("Hãy dán địa chỉ, liên kết Google Maps hoặc mã nhúng bản đồ.");
        return input;
    }

    private static bool Google(Uri uri)=>uri.Scheme=="https"&&uri.IsDefaultPort&&uri.UserInfo.Length==0&&uri.Host is "www.google.com" or "google.com" or "maps.google.com";
    private static bool Short(Uri uri)=>uri.Scheme=="https"&&uri.IsDefaultPort&&uri.UserInfo.Length==0&&(uri.Host=="maps.app.goo.gl"||uri.Host=="goo.gl"&&uri.AbsolutePath.StartsWith("/maps/",StringComparison.Ordinal));
    private static string Query(string address)=>"https://www.google.com/maps?q="+Uri.EscapeDataString(address)+"&output=embed";

    public static string? Url(string? value)
    {
        var input=Input(value);if(input.Length==0)return null;
        if(!Uri.TryCreate(input,UriKind.Absolute,out var uri))
        {
            if(input.Contains('<')||input.Contains('>')||input.Contains("://"))throw new ArgumentException("Địa chỉ bản đồ không hợp lệ.");
            return Query(input);
        }
        if(Short(uri))throw new ArgumentException("Liên kết bản đồ rút gọn chưa được xác định. Hãy chờ bản đồ tải xong trong trình thiết kế.");
        if(!Google(uri)||!(uri.AbsolutePath=="/"&&uri.Host=="maps.google.com"||uri.AbsolutePath=="/maps"||uri.AbsolutePath.StartsWith("/maps/",StringComparison.Ordinal)))
            throw new ArgumentException("Chỉ nhận liên kết Google Maps. Bạn cũng có thể nhập địa chỉ hoặc tọa độ trực tiếp.");
        var query=QueryHelpers.ParseQuery(uri.Query);
        if(uri.AbsolutePath.TrimEnd('/')=="/maps/embed"&&query.TryGetValue("pb",out var embed)&&embed.ToString().Length>0)
            return "https://www.google.com/maps/embed?pb="+Uri.EscapeDataString(embed.ToString());
        foreach(var key in new[]{"q","query","ll"})
            if(query.TryGetValue(key,out var address)&&address.ToString().Length>0)return Query(address.ToString());
        var coordinates=Regex.Match(Uri.UnescapeDataString(uri.PathAndQuery),@"!3d(-?\d+(?:\.\d+)?)!4d(-?\d+(?:\.\d+)?)");
        if(coordinates.Success)return Coordinate(coordinates.Groups[1].Value,coordinates.Groups[2].Value);
        var place=Regex.Match(uri.AbsolutePath,@"^/maps/place/([^/]+)");
        if(place.Success)return Query(Uri.UnescapeDataString(place.Groups[1].Value).Replace('+',' '));
        coordinates=Regex.Match(uri.AbsolutePath,@"@(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)");
        if(coordinates.Success)return Coordinate(coordinates.Groups[1].Value,coordinates.Groups[2].Value);
        throw new ArgumentException("Liên kết chưa có vị trí. Hãy sao chép link địa điểm hoặc chọn Chia sẻ → Nhúng bản đồ trong Google Maps.");
    }

    private static string Coordinate(string latitude,string longitude)
    {
        if(!double.TryParse(latitude,CultureInfo.InvariantCulture,out var lat)||!double.TryParse(longitude,CultureInfo.InvariantCulture,out var lng)||Math.Abs(lat)>90||Math.Abs(lng)>180)
            throw new ArgumentException("Tọa độ bản đồ không hợp lệ.");
        return Query(latitude+","+longitude);
    }

    public static async Task<string?> Resolve(IHttpClientFactory clients,string? value,CancellationToken cancellationToken)
    {
        var input=Input(value);
        if(!Uri.TryCreate(input,UriKind.Absolute,out var uri)||!Short(uri))return Url(input);
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);timeout.CancelAfter(TimeSpan.FromSeconds(8));
        using var client=clients.CreateClient("WebsiteMapLinks");
        for(var hop=0;hop<5;hop++)
        {
            if(Google(uri))return Url(uri.AbsoluteUri);
            if(!Short(uri))throw new ArgumentException("Liên kết bản đồ chuyển tới địa chỉ không được hỗ trợ.");
            using var response=await client.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
            if(response.StatusCode is HttpStatusCode.Moved or HttpStatusCode.Redirect or HttpStatusCode.RedirectMethod or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
            {
                var location=response.Headers.Location??throw new ArgumentException("Liên kết bản đồ thiếu địa chỉ đích.");
                uri=location.IsAbsoluteUri?location:new Uri(uri,location);continue;
            }
            response.EnsureSuccessStatusCode();
            var html=await response.Content.ReadAsStringAsync(timeout.Token);
            var document=new HtmlParser().ParseDocument(html);
            var canonical=document.QuerySelector("link[rel=canonical]")?.GetAttribute("href")??document.QuerySelector("meta[property='og:url']")?.GetAttribute("content");
            if(Uri.TryCreate(canonical,UriKind.Absolute,out var target)&&Google(target))return Url(target.AbsoluteUri);
            break;
        }
        throw new ArgumentException("Chưa xác định được link rút gọn. Hãy dán link địa điểm đầy đủ hoặc mã Nhúng bản đồ từ Google Maps.");
    }

    public static void Validate(string html)
    {
        foreach(var map in new HtmlParser().ParseDocument(html).QuerySelectorAll("[data-nt-widget=map]"))Url(map.GetAttribute("data-nt-map"));
    }
}
