using Microsoft.Extensions.Caching.Memory;
namespace NhatTanWebsite.Services;
public sealed class PublicContentCache(IMemoryCache memory)
{
    private long generation;
    public long Generation=>Volatile.Read(ref generation);
    public void Invalidate()=>Interlocked.Increment(ref generation);
    private string Key(string module,string language)=>$"public:{Volatile.Read(ref generation)}:{module}:{language}";
    public bool TryGet(string module,string language,out List<PublicContent> items)
    {if(memory.TryGetValue<List<PublicContent>>(Key(module,language),out var found)&&found!=null){items=found;return true;}items=[];return false;}
    public void Set(string module,string language,List<PublicContent> items,DateTimeOffset? next,long expectedGeneration)
    {var until=DateTimeOffset.UtcNow.AddSeconds(30);if(next.HasValue&&next<until)until=next.Value;if(until>DateTimeOffset.UtcNow)memory.Set($"public:{expectedGeneration}:{module}:{language}",items,until);}
}
