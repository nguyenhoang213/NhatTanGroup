using System.Net;
using NhatTanWebsite.Services;

namespace NhatTanWebsite.Tests.VisualBuilder;

internal static class MapEmbedTests
{
    public static async Task Run(Action<bool,string> check,Action<Action,string> reject)
    {
        check(MapEmbed.Url("Hà Nội") is {} address&&Uri.UnescapeDataString(address).Contains("q=Hà Nội&output=embed"),"Map addresses generate an encoded embed search");
        check(MapEmbed.Url("https://www.google.com/maps/search/?api=1&query=21.0285,105.8542") is {} query&&Uri.UnescapeDataString(query).Contains("q=21.0285,105.8542&output=embed"),"Google Maps search links preserve the selected coordinates");
        check(MapEmbed.Url("https://www.google.com/maps/place/Test/@20,100,15z/data=!3d21.0285!4d105.8542") is {} place&&Uri.UnescapeDataString(place).Contains("q=21.0285,105.8542"),"Place coordinates take priority over the map viewport center");
        check(MapEmbed.Url("<iframe src='https://www.google.com/maps/embed?pb=!1m2!3d21.0285!4d105.8542' onload='bad()'></iframe>") is {} embed&&embed.StartsWith("https://www.google.com/maps/embed?pb=")&&!embed.Contains("onload"),"Pasted iframe code extracts only a trusted Google embed URL");
        check(MapEmbed.Url("  ")==null,"An unconfigured map has no arbitrary fallback location");
        reject(()=>MapEmbed.Url("https://www.google.com.evil.invalid/maps?q=test"),"Map URL rejects lookalike hosts");
        reject(()=>MapEmbed.Url("javascript:alert(1)"),"Map URL rejects executable schemes");
        reject(()=>MapEmbed.Url("https://www.google.com:444/maps?q=test"),"Map URL rejects nonstandard ports");
        reject(()=>MapEmbed.Url("https://www.google.com/maps/data=!3d121!4d105"),"Map coordinates enforce geographic bounds");
        reject(()=>MapEmbed.Validate("<div data-nt-widget='map' data-nt-map='https://maps.app.goo.gl/unresolved'></div>"),"Publishing rejects unresolved short map links");
        var factory=new RedirectFactory("https://www.google.com/maps/place/Test/data=!3d21.0285!4d105.8542");
        var resolved=await MapEmbed.Resolve(factory,"https://maps.app.goo.gl/test",CancellationToken.None);
        check(resolved!=null&&Uri.UnescapeDataString(resolved).Contains("q=21.0285,105.8542")&&factory.Requests.Count==1,"Short Google map links resolve to a canonical embed without fetching the final map");
        var blocked=new RedirectFactory("http://127.0.0.1/private");var rejected=false;
        try{await MapEmbed.Resolve(blocked,"https://maps.app.goo.gl/test",CancellationToken.None);}catch(ArgumentException){rejected=true;}
        check(rejected&&blocked.Requests.Count==1,"Map redirects are validated before any request to a non-Google target");
    }

    private sealed class RedirectFactory(string location):IHttpClientFactory
    {
        public List<Uri> Requests{get;}=[];
        public HttpClient CreateClient(string name)=>new(new RedirectHandler(location,Requests));
    }
    private sealed class RedirectHandler(string location,List<Uri> requests):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)
        {
            requests.Add(request.RequestUri!);
            var response=new HttpResponseMessage(HttpStatusCode.Redirect);response.Headers.Location=new Uri(location);
            return Task.FromResult(response);
        }
    }
}
