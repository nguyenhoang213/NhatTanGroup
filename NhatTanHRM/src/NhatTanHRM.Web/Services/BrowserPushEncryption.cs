using System.Buffers.Binary;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;

namespace NhatTanHRM.Services;

// RFC 8291 / RFC 8188 aes128gcm, using platform ECDH, HKDF and AES-GCM.
public static class BrowserPushEncryption
{
    private static ECParameters PublicParameters(byte[] key)
    {
        if (key.Length != 65 || key[0] != 4) throw new CryptographicException("Invalid push public key.");
        return new() { Curve=ECCurve.NamedCurves.nistP256,Q=new(){X=key[1..33],Y=key[33..65]} };
    }
    public static bool ValidKeys(string? p256dh, string? auth)
    {
        if (string.IsNullOrWhiteSpace(p256dh) || string.IsNullOrWhiteSpace(auth) || p256dh.Length>128 || auth.Length>64) return false;
        try
        {
            using var client=ECDiffieHellman.Create(PublicParameters(WebEncoders.Base64UrlDecode(p256dh)));
            return WebEncoders.Base64UrlDecode(auth).Length==16;
        }
        catch(Exception error) when(error is FormatException or CryptographicException or ArgumentException) { return false; }
    }
    public static byte[] Encrypt(string p256dh,string auth,byte[] plaintext)
    {
        using var sender=ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return Encrypt(p256dh,auth,plaintext,sender,RandomNumberGenerator.GetBytes(16));
    }
    public static byte[] Encrypt(string p256dh,string auth,byte[] plaintext,ECDiffieHellman sender,byte[] salt)
    {
        if (!ValidKeys(p256dh,auth) || salt.Length!=16 || plaintext.Length>3000) throw new CryptographicException("Invalid push encryption input.");
        var clientKey=WebEncoders.Base64UrlDecode(p256dh);
        var authentication=WebEncoders.Base64UrlDecode(auth);
        using var client=ECDiffieHellman.Create(PublicParameters(clientKey));
        var parameters=sender.ExportParameters(false);
        byte[] serverKey=[4,..parameters.Q.X!,..parameters.Q.Y!];
        var shared=sender.DeriveRawSecretAgreement(client.PublicKey);
        var ikm=HKDF.DeriveKey(HashAlgorithmName.SHA256,shared,32,authentication,[.."WebPush: info\0"u8,..clientKey,..serverKey]);
        var key=HKDF.DeriveKey(HashAlgorithmName.SHA256,ikm,16,salt,"Content-Encoding: aes128gcm\0"u8.ToArray());
        var nonce=HKDF.DeriveKey(HashAlgorithmName.SHA256,ikm,12,salt,"Content-Encoding: nonce\0"u8.ToArray());
        byte[] record=[..plaintext,2];
        try
        {
            var output=new byte[86+record.Length+16];
            salt.CopyTo(output,0);BinaryPrimitives.WriteUInt32BigEndian(output.AsSpan(16,4),4096);
            output[20]=65;serverKey.CopyTo(output,21);
            using var aes=new AesGcm(key,16);
            aes.Encrypt(nonce,record,output.AsSpan(86,record.Length),output.AsSpan(86+record.Length,16));
            return output;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(authentication);CryptographicOperations.ZeroMemory(shared);
            CryptographicOperations.ZeroMemory(ikm);CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(nonce);CryptographicOperations.ZeroMemory(record);
        }
    }
}
