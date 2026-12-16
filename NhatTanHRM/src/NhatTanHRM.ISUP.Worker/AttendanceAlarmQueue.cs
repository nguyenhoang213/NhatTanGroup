using System.Threading.Channels;
using Microsoft.Extensions.Options;

namespace NhatTanHRM.ISUP.Worker;

public sealed record RawAttendanceAlarm(uint Type, string Serial, string Payload, DateTimeOffset ReceivedAt);

public sealed class AttendanceAlarmQueue(IOptions<IsupOptions> options)
{
    public Channel<RawAttendanceAlarm> Events { get; } = Channel.CreateBounded<RawAttendanceAlarm>(
        new BoundedChannelOptions(Math.Clamp(options.Value.AlarmQueueCapacity, 32, 100_000))
        { SingleReader = true, SingleWriter = false, FullMode = BoundedChannelFullMode.Wait });
}
