using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services
{
    public sealed class ContractStatusWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<ContractStatusWorker> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));

            do
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    var today = DateTime.Today;
                    var tomorrow = today.AddDays(1);
                    var updatedAt = DateTime.UtcNow;

                    await context.EmployeeContracts
                        .Where(contract =>
                            (contract.Status == ContractStatus.Pending && contract.StartDate < tomorrow) ||
                            (contract.Status == ContractStatus.Active && contract.EndDate < today))
                        .ExecuteUpdateAsync(setters => setters
                            .SetProperty(contract => contract.Status, contract =>
                                contract.EndDate < today ? ContractStatus.Expired : ContractStatus.Active)
                            .SetProperty(contract => contract.UpdatedAt, updatedAt), stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Không thể tự động cập nhật trạng thái hợp đồng.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
    }
}
