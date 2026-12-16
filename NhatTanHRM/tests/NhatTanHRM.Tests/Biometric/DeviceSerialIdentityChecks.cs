using NhatTanHRM.ISUP.Worker;

namespace NhatTanHRM.Tests.Biometric;

internal static class DeviceSerialIdentityChecks
{
    public static void Run(Action<bool,string> check)
    {
        const string full="DS-K1T804AMF20240318V010401ENGR5652825";
        check(DeviceSerialIdentity.Matches("GR5652825",full,"GR5652825",full),"Registered short serial accepts matching full ISUP and native serials");
        check(DeviceSerialIdentity.Matches("GR5652825",full,"GR5652825","GR5652825"),"Short native serial is anchored to the authenticated full ISUP serial");
        check(DeviceSerialIdentity.Matches(full,full,"GR5652825","GR5652825"),"Registered full serial accepts its exact nine-character native identifier");
        check(DeviceSerialIdentity.Matches("K73470958","K73470958",null,"DS-K1T9804BMFK73470958"),"A short registered ISUP serial accepts the corresponding full native representation");
        check(DeviceSerialIdentity.Matches(" gr5652825 ",full,"GR5652825\0","GR5652825"),"Factory serial normalization only removes padding and normalizes letter case");
        check(!DeviceSerialIdentity.Matches("GR5652825",full,"GR5652825","GR5652826"),"A different physical native serial blocks deletion");
        check(!DeviceSerialIdentity.Matches("GR5652825",full,"GR5652825","WRONGMODELR5652825"),"An eight-character partial suffix cannot match the approved identity");
        check(!DeviceSerialIdentity.Matches("GR5652825",full,"GR5652825","OTHERFULLSERIALGR5652825"),"Conflicting full serials remain rejected even when their short suffix agrees");
        check(!DeviceSerialIdentity.Matches("GR5652825","DIFFERENTSESSION123456789",null,full),"Native serial alone cannot bypass a conflicting authenticated session");
        check(!DeviceSerialIdentity.Matches("GR5652825",null,null,full),"Missing registered session identity cannot authorize deletion");
        check(!DeviceSerialIdentity.Matches("GR5652825",full,"GR5652825",""),"Empty native serial is never accepted");
        check(!DeviceSerialIdentity.Matches("R5652825",full,"GR5652825",full),"Truncated stored serial is not treated as an arbitrary suffix");
    }
}
