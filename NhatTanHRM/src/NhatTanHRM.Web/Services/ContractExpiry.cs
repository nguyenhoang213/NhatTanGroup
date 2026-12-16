using NhatTanHRM.Models;

namespace NhatTanHRM.Services
{
    public static class ContractExpiry
    {
        public const int WarningDays = 30;

        public static IQueryable<EmployeeContract> ExpiringWithinWarningPeriod(
            this IQueryable<EmployeeContract> contracts, DateTime today)
        {
            var upperBound = today.AddDays(WarningDays + 1);
            return contracts.Where(contract => contract.Status == ContractStatus.Active &&
                contract.EndDate >= today && contract.EndDate < upperBound);
        }
    }
}
