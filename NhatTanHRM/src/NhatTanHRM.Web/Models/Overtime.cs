using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public enum OvertimeBand { RegularDay, RestDay, HolidayDay, RegularNight, RegularNightAfterDay, RestNight, HolidayNight }

public sealed class OvertimeRateVersion
{
    public int Id { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public decimal RegularDay { get; set; }
    public decimal RestDay { get; set; }
    public decimal HolidayDay { get; set; }
    public decimal RegularNight { get; set; }
    public decimal RegularNightAfterDay { get; set; }
    public decimal RestNight { get; set; }
    public decimal HolidayNight { get; set; }
    public bool ConfirmedForPayroll { get; set; }
    [MaxLength(450)] public string UpdatedBy { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; }

    public decimal Rate(OvertimeBand band) => band switch
    {
        OvertimeBand.RegularDay => RegularDay, OvertimeBand.RestDay => RestDay, OvertimeBand.HolidayDay => HolidayDay,
        OvertimeBand.RegularNight => RegularNight, OvertimeBand.RegularNightAfterDay => RegularNightAfterDay,
        OvertimeBand.RestNight => RestNight, OvertimeBand.HolidayNight => HolidayNight,
        _ => throw new ArgumentOutOfRangeException(nameof(band))
    };
}

public sealed class CompanyHoliday
{
    public int Id { get; set; }
    [MaxLength(120)] public string Name { get; set; } = "";
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
    public bool IsActive { get; set; } = true;
    [Timestamp] public byte[] Version { get; set; } = [];
}
