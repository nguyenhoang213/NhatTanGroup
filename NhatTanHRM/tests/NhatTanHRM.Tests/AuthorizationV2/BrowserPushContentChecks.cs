using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class BrowserPushContentChecks
{
    public static void Run(Action<string,bool> check)
    {
        // Public RFC 8291 Appendix A interoperability test vector, not deployment keys.
        const string clientKey="BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
        const string auth="BTBZMqHH6r4Tts7J_aSIgg";
        var serverPublic=WebEncoders.Base64UrlDecode("BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8");
        using var sender=ECDiffieHellman.Create(new ECParameters {Curve=ECCurve.NamedCurves.nistP256,
            Q=new(){X=serverPublic[1..33],Y=serverPublic[33..65]},D=WebEncoders.Base64UrlDecode("yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw")});
        var encrypted=BrowserPushEncryption.Encrypt(clientKey,auth,WebEncoders.Base64UrlDecode("V2hlbiBJIGdyb3cgdXAsIEkgd2FudCB0byBiZSBhIHdhdGVybWVsb24"),sender,
            WebEncoders.Base64UrlDecode("DGv6ra1nlYgDCS1FRnbzlw"));
        check("Push encryption matches independent RFC 8291 ciphertext including authentication tag",WebEncoders.Base64UrlEncode(encrypted[86..])=="8pfeW0KbunFT06SuDKoJH9Ql87S1QUrdirN6GcG7sFz1y1sqLgVi1VhjVkHsUoEsbI_0LpXMuGvnzQ");
        check("Push encrypted record declares the P-256 key and standard record size",encrypted[16]==0&&encrypted[17]==0&&encrypted[18]==16&&encrypted[19]==0&&encrypted[20]==65&&encrypted[21]==4);
        check("Push accepts browser encryption keys and rejects malformed keys",BrowserPushEncryption.ValidKeys(clientKey,auth)&&!BrowserPushEncryption.ValidKeys("bad",auth)&&!BrowserPushEncryption.ValidKeys(clientKey,"bad"));
        var second=BrowserPushEncryption.Encrypt(clientKey,auth,"Private summary"u8.ToArray());
        var third=BrowserPushEncryption.Encrypt(clientKey,auth,"Private summary"u8.ToArray());
        check("Every push gets fresh encryption material",!second.SequenceEqual(third)&&!Encoding.UTF8.GetString(second).Contains("Private summary"));
        var notification=new Notification {Id=14,UserId="recipient",Title="Công việc mới",Message="<b>Kiểm tra thiết bị</b>\n trước 17:00."};
        var content=BrowserPushContent.From(notification,1);
        check("Push summary contains the actual title and readable message",content.Title==notification.Title&&content.Body=="Kiểm tra thiết bị trước 17:00.");
        check("Push summary opens the recipient notification center without bypassing POST read actions",content.Url=="/Notifications"&&content.UserId=="recipient"&&content.Id==14);
        check("Several pending pushes retain a real summary and indicate the remaining count",BrowserPushContent.From(notification,3).Body.EndsWith("Còn 2 thông báo mới"));
        notification.Message=string.Concat(Enumerable.Repeat("🙂",250));
        check("Push summaries are bounded without splitting Unicode runes",BrowserPushContent.From(notification,1).Body.EnumerateRunes().Count()==181);
    }
}
