using NhatTanHRM.Services.Biometrics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace NhatTanHRM.ISUP.Worker;

public sealed partial class CmsWorker
{
    internal T BiometricExchange<T>(string deviceId,long generation,string method,string path,string? body,uint timeoutMs,Func<byte[],int,T> parse,int capacity=262144)
    {
        if(!options.Value.BiometricsEnabled)throw new InvalidOperationException("Biometrics disabled.");
        return sessions.WithOnline(deviceId,session=>
        {
            if(session.Generation!=generation)throw new InvalidOperationException("Biometric device session changed.");
            BiometricDeviceTransport.CurrentCancellation.ThrowIfCancellationRequested();
            return RequestCore(session.UserId,method,path,body,timeoutMs,(bytes,count)=>
            {BiometricDeviceTransport.CurrentCancellation.ThrowIfCancellationRequested();return parse(bytes,count);},capacity);
        },BiometricDeviceTransport.CurrentCancellation);
    }
    [StructLayout(LayoutKind.Sequential)]private unsafe struct HttpParam
    {public IntPtr Input;public uint InputSize;public IntPtr Output;public uint OutputSize,ReturnedSize,TimeoutMs;public fixed byte Reserved[28];}
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]private delegate int HttpPassThroughDelegate(int userId,ref HttpParam param);
    private HttpPassThroughDelegate? httpPassThrough;
    internal bool SupportsBinaryFaceTransfer=>httpPassThrough!=null;
    // SDK HTTP passthrough on the same authenticated ISUP session, needed for multipart JPEG bodies.
    // The caller constructs the entire fixed endpoint request; no URL, header or body comes from a browser.
    internal T BiometricImageExchange<T>(string deviceId,long generation,byte[] request,Func<byte[],int,T> parse)
    {
        if(!options.Value.BiometricsEnabled||httpPassThrough==null)throw new InvalidOperationException("Binary face transfer unavailable.");
        return sessions.WithOnline(deviceId,session=>
        {
            if(session.Generation!=generation)throw new InvalidOperationException("Device session changed.");
            if(Marshal.SizeOf<HttpParam>()!=64)throw new PlatformNotSupportedException("ISUP HTTP ABI mismatch.");
            var response=new byte[2097152];var input=Marshal.AllocHGlobal(request.Length);var output=Marshal.AllocHGlobal(response.Length);
            try
            {
                Marshal.Copy(request,0,input,request.Length);Marshal.Copy(response,0,output,response.Length);
                var param=new HttpParam{Input=input,InputSize=(uint)request.Length,Output=output,OutputSize=(uint)response.Length,TimeoutMs=15000};
                if(httpPassThrough(session.UserId,ref param)!=1)throw new InvalidOperationException($"SDK error {lastError?.Invoke()}.");
                if(param.ReturnedSize==0||param.ReturnedSize>response.Length)throw new InvalidOperationException("Invalid binary response length.");
                Marshal.Copy(output,response,0,(int)param.ReturnedSize);return parse(response,(int)param.ReturnedSize);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(request);Marshal.Copy(request,0,input,request.Length);
                CryptographicOperations.ZeroMemory(response);Marshal.Copy(response,0,output,response.Length);
                Marshal.FreeHGlobal(input);Marshal.FreeHGlobal(output);
            }
        },BiometricDeviceTransport.CurrentCancellation);
    }
}
