using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;

namespace NhatTanHRM.Services;

// One ordinary EF startup check, shared by all MVC modules. No schema hashes, phase flags or writes.
public sealed record DatabaseStartupStatus(bool Connected,IReadOnlyList<string> PendingMigrations)
{
    public bool Updated=>Connected && PendingMigrations.Count==0;
    public string Message=>!Connected?"Không kết nối được HRM_DB. Kiểm tra SQL Server và ConnectionStrings:DefaultConnection.":
        Updated?"HRM_DB đã cập nhật.":"HRM_DB chưa được cập nhật. Migration còn thiếu: "+string.Join(", ",PendingMigrations)+
        ". Sao lưu database, cập nhật bằng 'dotnet ef database update --project NhatTanHRM', rồi khởi động lại ứng dụng. Không tự áp migration khi F5.";
    public static void RequireHrmDatabase(string? connection)
    {
        if(new SqlConnectionStringBuilder(connection??"").InitialCatalog!="HRM_DB")
            throw new InvalidOperationException("Development và Production chỉ sử dụng database HRM_DB.");
    }
    public static async Task<DatabaseStartupStatus> CheckAsync(string connection,CancellationToken ct=default)
    {
        RequireHrmDatabase(connection);
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options,new HttpContextAccessor());
        if(!await db.Database.CanConnectAsync(ct))return new(false,[]);
        return new(true,(await db.Database.GetPendingMigrationsAsync(ct)).ToArray());
    }
}
