using Microsoft.EntityFrameworkCore.Storage;

namespace NhatTanHRM.Tests.Shared;

// RAM-only fixture: permits exercising the command body; it does not simulate SQL locking or rollback.
internal sealed class MemoryTransactions : IDbContextTransactionManager
{
    private readonly IDbContextTransaction transaction=new MemoryTransaction();
    public IDbContextTransaction? CurrentTransaction=>transaction;
    public IDbContextTransaction BeginTransaction()=>transaction;
    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken=default)=>Task.FromResult(transaction);
    public void CommitTransaction() { }
    public Task CommitTransactionAsync(CancellationToken cancellationToken=default)=>Task.CompletedTask;
    public void RollbackTransaction() { }
    public Task RollbackTransactionAsync(CancellationToken cancellationToken=default)=>Task.CompletedTask;
    public void ResetState() { }
    public Task ResetStateAsync(CancellationToken cancellationToken=default)=>Task.CompletedTask;
    private sealed class MemoryTransaction : IDbContextTransaction
    {
        public Guid TransactionId { get; }=Guid.NewGuid();
        public void Commit() { }
        public Task CommitAsync(CancellationToken cancellationToken=default)=>Task.CompletedTask;
        public void Rollback() { }
        public Task RollbackAsync(CancellationToken cancellationToken=default)=>Task.CompletedTask;
        public void Dispose() { }
        public ValueTask DisposeAsync()=>ValueTask.CompletedTask;
    }
}
