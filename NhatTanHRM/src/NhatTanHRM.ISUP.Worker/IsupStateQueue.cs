using System.Threading.Channels;

namespace NhatTanHRM.ISUP.Worker;

public sealed record IsupState(string DeviceId, int UserId, bool Online, DateTimeOffset SeenAt,
    string? Serial = null, string? Model = null, string? Firmware = null, bool SeenOnly = false);

public sealed class IsupStateQueue
{
    public Channel<IsupState> Events { get; } = Channel.CreateUnbounded<IsupState>(new UnboundedChannelOptions
    { SingleReader = true, SingleWriter = false });
}
