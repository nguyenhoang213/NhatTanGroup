
namespace NhatTanHRM.Tests.Shared;
// Optional SQL/HTTP fixtures never create a database and must never write HRM_DB.
internal static class IntegrationDatabase
{
    public static void RequireExistingIsolatedDatabase(string name)
    {
        if(!System.Text.RegularExpressions.Regex.IsMatch(name,"^HRM_AuthorizationV2Test_[0-9]{8}_[a-f0-9]{8}$"))
            throw new InvalidOperationException("Integration fixtures require an explicitly supplied existing isolated database; never HRM_DB.");
    }
}
