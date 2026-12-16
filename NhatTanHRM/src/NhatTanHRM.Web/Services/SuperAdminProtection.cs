namespace NhatTanHRM.Services;

public static class SuperAdminProtection
{
    public static bool CanDelete(bool targetIsSuperAdmin) => !targetIsSuperAdmin;
}
