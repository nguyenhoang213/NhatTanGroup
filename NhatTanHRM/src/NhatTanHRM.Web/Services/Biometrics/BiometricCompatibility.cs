using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public static class BiometricCompatibility
{
    public static bool Allows(EmployeeBiometricTemplate sample,BiometricDeviceCapability capability)
    {
        if(sample.FingerSlot==0)
            return capability.FaceEnrollmentSupported && (sample.DataFormat=="FaceJpeg" ||
                capability.FaceModelSupported && sample.CompatibilityKey==capability.CompatibilityKey);
        // The operator permits fingerprint transfer across models. The destination
        // must still support enrollment and the slot, and every write needs readback.
        return sample.DataFormat=="Fingerprint" && capability.EnrollmentSupported &&
            sample.FingerSlot>=capability.FingerMin && sample.FingerSlot<=capability.FingerMax;
    }
}
