using Microsoft.EntityFrameworkCore;

namespace NhatTanHRM.Models.ViewModels;

public sealed record PageInfo(int Page, int PageSize, int Total)
{
    public int Pages => Math.Max(1, (int)(((long)Total + PageSize - 1) / PageSize));
    public int Offset => (Page - 1) * PageSize;
    public static async Task<PageInfo> CreateAsync<T>(IQueryable<T> query, int page, int pageSize, CancellationToken ct)
    {
        pageSize = pageSize is 25 or 50 or 100 ? pageSize : 25;
        var total = await query.CountAsync(ct);
        var pages = Math.Max(1, (int)(((long)total + pageSize - 1) / pageSize));
        return new(Math.Clamp(page, 1, pages), pageSize, total);
    }
}
