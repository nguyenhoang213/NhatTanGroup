using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace NhatTanHRM.Tests.Shared;
internal sealed class RetiredAuthorizationSqlGuard : DbCommandInterceptor
{
 private static void Inspect(DbCommand command)
 {
  if(System.Text.RegularExpressions.Regex.IsMatch(command.CommandText,@"\[(Permissions|RolePermissions|UserPermissions|RoleDataScopes|RoleDataScopeBranches|UserDataScopes|UserDataScopeBranches|PermissionAuditLogs)\]",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
    throw new InvalidOperationException("Runtime attempted retired authorization SQL.");
 }
 public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand c,CommandEventData e,InterceptionResult<DbDataReader> r){Inspect(c);return r;}
 public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand c,CommandEventData e,InterceptionResult<DbDataReader> r,CancellationToken ct=default){Inspect(c);return ValueTask.FromResult(r);}
 public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand c,CommandEventData e,InterceptionResult<int> r,CancellationToken ct=default){Inspect(c);return ValueTask.FromResult(r);}
}
