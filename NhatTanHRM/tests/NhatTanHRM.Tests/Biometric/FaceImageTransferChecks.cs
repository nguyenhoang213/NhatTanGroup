using System.Net;
using Microsoft.Extensions.Options;
using NhatTanHRM.ISUP.Worker;

namespace NhatTanHRM.Tests.Biometric;

public static class FaceImageTransferChecks
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now=DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow()=>Now;
    }
    public static async Task Run(Action<bool,string> check)
    {
        var root=Path.Combine(Path.GetTempPath(),"hrm-face-url-tests-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            foreach(var bad in new[]{"http://localhost:7662","file:///tmp/","http://user:password@192.0.2.1","http://192.0.2.1/path","http://192.0.2.1/?key=x"})
            {
                try{FaceImageLeaseStore.ValidateBaseUrl(bad);throw new Exception("Unsafe image base accepted");}
                catch(InvalidOperationException){check(true,"Invalid image base rejected without exposing its value");}
            }
            var clock=new Clock();
            var store=new FaceImageLeaseStore(root,FaceImageLeaseStore.ValidateBaseUrl("http://192.0.2.1:7662"),clock);
            byte[] jpeg=[255,216,1,2,3,255,217];
            foreach(var prefix in new[]{"","Content-Type:multipart/form-data;boundary=fixture\r\n","Content-Type: multipart/form-data; boundary=fixture\r\n\r\n"})
            {
                var head=System.Text.Encoding.UTF8.GetBytes(prefix+"--fixture\r\nContent-Type: application/json\r\n\r\n{\"MatchList\":[{\"FPID\":\"synthetic\",\"modelData\":\"AQIDBA==\"}]}\r\n--fixture\r\nContent-Type: image/jpeg\r\n\r\n");
                var tail=System.Text.Encoding.UTF8.GetBytes("\r\n--fixture--\r\n");
                var reply=head.Concat(jpeg).Concat(tail).ToArray();
                using var frame=NhatTanHRM.Services.Biometrics.FacePayload.Parse(reply,reply.Length);
                check(frame.Format=="FaceJpeg"&&frame.Data!.SequenceEqual(jpeg),"Face search reads the JPEG part following the JSON metadata");
            }
            var first=new Uri(store.Publish(jpeg));var second=new Uri(store.Publish(jpeg));
            string Token(Uri url)=>Path.GetFileNameWithoutExtension(url.AbsolutePath);
            check(first!=second && Token(first).Length==64,"Each image receives a distinct random 256-bit URL");
            check(store.Read(Token(first))!.SequenceEqual(jpeg),"Image URL reads the exact saved JPEG");
            check(store.Read("../private")==null&&store.Read(new string('A',64))==null,"Traversal and unknown bearer tokens do not expose files");
            clock.Now=clock.Now.AddMinutes(3);
            check(store.Read(Token(first))==null,"Expired image is inaccessible before the cleanup timer runs");
            store.Sweep();check(!Directory.EnumerateFiles(root).Any(),"Expired JPEG files are removed");
            store.Publish(jpeg);
            var restarted=new FaceImageLeaseStore(root,new Uri(first.GetLeftPart(UriPartial.Authority)));
            restarted.Sweep();check(!Directory.EnumerateFiles(root).Any(),"Unowned JPEGs from an interrupted process are removed on startup");
            for(var i=0;i<128;i++)restarted.Publish(jpeg);
            try{restarted.Publish(jpeg);throw new Exception("Unbounded temporary photos");}
            catch(NhatTanHRM.Services.RequestRuleException){check(true,"Temporary JPEG count is bounded");}
            restarted.Clear();

            // Exercise the actual anonymous download endpoint with synthetic bytes only.
            var reservation=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0);
            reservation.Start();var port=((IPEndPoint)reservation.LocalEndpoint).Port;reservation.Stop();
            var options=Options.Create(new IsupOptions{BiometricsEnabled=true,FaceImageBaseUrl=$"http://192.0.2.1:{port}",FaceImageListenUrl=$"http://127.0.0.1:{port}"});
            using var transfer=new FaceImageTransfer(options,root);
            await transfer.StartAsync(default);
            try
            {
                var publicUrl=new Uri(transfer.Publish(jpeg));
                using var http=new HttpClient();
                var local=$"http://127.0.0.1:{port}"+publicUrl.PathAndQuery;
                using var response=await http.GetAsync(local);
                check(response.IsSuccessStatusCode&&(await response.Content.ReadAsByteArrayAsync()).SequenceEqual(jpeg),"HTTP endpoint serves only the leased JPEG");
                check(response.Content.Headers.ContentType?.MediaType=="image/jpeg"&&response.Headers.CacheControl?.NoStore==true,"Image response has JPEG type and disables caching");
                check((await http.GetAsync($"http://127.0.0.1:{port}/biometric-face/{new string('A',64)}.jpg")).StatusCode==HttpStatusCode.NotFound,"Unknown image URL returns 404");
                check((await http.GetAsync($"http://127.0.0.1:{port}/")).StatusCode==HttpStatusCode.NotFound,"HTTP server has no folder listing or unrelated endpoints");
            }
            finally{await transfer.StopAsync(default);}
            check(!Directory.EnumerateFiles(root).Any(),"Stopping image server removes temporary JPEGs");
        }
        finally{Directory.Delete(root,true);}
    }
}
