using System.Data;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

internal static class Program
{
    private static void Require(bool yes, string message) { if (!yes) throw new InvalidOperationException(message); }
    private static void Print(object result) => Console.WriteLine(JsonSerializer.Serialize(result));
    public static async Task<int> Main(string[] args)
    {
        try
        {
            AccountPlan.Validate();
            if (args.SequenceEqual(["--self-test"]))
            {
                var hasher = new PasswordHasher<ApplicationUser>(); var user = new ApplicationUser();
                var hash = hasher.HashPassword(user, "OfflineOnly!123");
                Require(hasher.VerifyHashedPassword(user, hash, "OfflineOnly!123") != PasswordVerificationResult.Failed, "Identity hasher failed.");
                if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("HRM_ACCOUNT_PLAN")))
                Require(AccountPlan.Rows.Single(r=>r.Login=="longnv").Role=="Ban giám đốc" &&
                    AccountPlan.Rows.Single(r=>r.Login=="trientd").Scope==DataScopeV2.All &&
                    AccountPlan.Rows.Count(r=>r.Scope==DataScopeV2.Self)==8 &&
                    AccountPlan.Rows.Single(r=>r.Login=="trangpt").EmployeeId==1039, "Plan verification failed.");
                Print(new { SelfTest=true, Accounts=AccountPlan.Rows.Length, IdentityHasher=true, NoDatabaseAccess=true }); return 0;
            }
            if (args.Length==2 && args[0]=="--prepare-hashes")
            {
                var password = Environment.GetEnvironmentVariable("HRM_NEW_ACCOUNT_PASSWORD") ?? "";
                Require(password.Length>=8 && password.Any(char.IsUpper) && password.Any(char.IsLower) && password.Any(char.IsDigit), "Password does not meet the existing Identity policy.");
                var hasher = new PasswordHasher<ApplicationUser>();
                var preparedHashes = AccountPlan.Rows.ToDictionary(r=>r.Login, r=>hasher.HashPassword(new ApplicationUser { UserName=r.Login },password));
                Require(preparedHashes.Values.Distinct().Count()==AccountPlan.Rows.Length && preparedHashes.All(p=>hasher.VerifyHashedPassword(new ApplicationUser(),p.Value,password)!=PasswordVerificationResult.Failed), "Password preparation failed.");
                await File.WriteAllTextAsync(args[1],JsonSerializer.Serialize(preparedHashes));
                if (OperatingSystem.IsLinux()) File.SetUnixFileMode(args[1],UnixFileMode.UserRead|UnixFileMode.UserWrite);
                Environment.SetEnvironmentVariable("HRM_NEW_ACCOUNT_PASSWORD",null);
                Print(new { Prepared=preparedHashes.Count, PlaintextSaved=false }); return 0;
            }
            Require(OperatingSystem.IsLinux(), "Database operations run on VPS only.");
            Require(args.Length is 1 or 2 && args[0] is "--check" or "--apply" or "--verify" or "--sidebar", "Use --check, --verify, --sidebar LOGIN, or --apply HASH_FILE.");
            var apply=args[0]=="--apply"; Require(!apply || args.Length==2,"Missing protected hash input.");
            var connection=new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection") ?? "");
            Require(connection.InitialCatalog=="HRM_DB" && connection.DataSource is "127.0.0.1,1433" or "tcp:127.0.0.1,1433" or "localhost,1433" or "tcp:localhost,1433", "Expected existing VPS HRM_DB connection.");
            connection.ApplicationName="NhatTanHRM.RequestedAccountCreation";
            var http=new HttpContextAccessor { HttpContext=new DefaultHttpContext() };
            var services=new ServiceCollection(); services.AddLogging(); services.AddSingleton<IHttpContextAccessor>(http);
            services.AddDbContext<ApplicationDbContext>(o=>o.UseSqlServer(connection.ConnectionString));
            services.AddIdentityCore<ApplicationUser>(o=>{o.Password.RequiredLength=8;o.Password.RequireDigit=true;o.Password.RequireUppercase=true;o.Password.RequireLowercase=true;o.Password.RequireNonAlphanumeric=false;})
                .AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
            await using var provider=services.BuildServiceProvider(); using var scope=provider.CreateScope();
            var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var users=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            using var access=db.SuspendAuthorizationScopeV2();
            Require(!(await db.Database.GetPendingMigrationsAsync()).Any(),"Existing HRM_DB has pending migrations; no change.");
            if (args[0] == "--sidebar")
            {
                Require(args.Length == 2, "Missing login.");
                await using var read = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var account = await users.FindByNameAsync(args[1]);
                Require(account != null, "Account was not found.");
                var state = await new EfAuthorizationStoreV2(db).LoadAsync(account!.Id);
                Require(state != null, "Account authorization state was not found.");
                var sidebar = await new SidebarServiceV2(db, new SidebarSnapshotStore(state!)).BuildAsync(account.Id);
                var memberships = await users.GetRolesAsync(account);
                var authorization = new AuthorizationEngineV2(new SidebarSnapshotStore(state!));
                var allowed = new List<string>();
                foreach (var code in state!.Permissions.Keys.Order())
                    if ((await authorization.CheckAsync(account.Id, code)).Allowed) allowed.Add(code);
                await read.RollbackAsync();
                Print(new { Login = account.UserName, Roles = memberships, Scope = state.Scope?.Kind.ToString(),
                    state.Account.VerifiedSuperAdmin, state.Account.Active, AllowedPermissions = allowed, Sidebar = sidebar, ReadOnly = true });
                return 0;
            }
            var actor=await db.AuthV2SuperAdmin.Where(s=>s.Slot==1).Select(s=>s.UserId).SingleAsync();
            Require(await new AuthorizationEngineV2(new EfAuthorizationStoreV2(db)).IsSuperAdminAsync(actor),"Fixed administrator verification failed.");
            http.HttpContext.User=new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,actor)],"AuthorizedVpsAccountBatch"));
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            if(apply)await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'AuthorizationV2.Configuration',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000; IF @r<0 THROW 51081,'Authorization configuration is busy.',1;");
            var prepared=await Inspect(db,users);
            if(!apply)
            {
                if(args[0]=="--verify")Require(prepared.All(p=>p.Existing!=null),"Not every requested account exists.");
                if(args[0]=="--verify")await Verify(db,prepared);
                Print(new { Mode=args[0], Ready=true, ToCreate=prepared.Count(p=>p.Existing==null), Existing=prepared.Count(p=>p.Existing!=null),
                    Groups=AccountPlan.Rows.GroupBy(r=>new{r.Role,r.Scope}).Select(g=>new{g.Key.Role,Scope=g.Key.Scope.ToString(),Count=g.Count()}),
                    Accounts=prepared.Select(p=>new{p.Row.Login,p.Row.EmployeeCode,p.Row.Role,Scope=p.Row.Scope.ToString(),Existing=p.Existing!=null}) });
                await tx.RollbackAsync();return 0;
            }
            var hashes=JsonSerializer.Deserialize<Dictionary<string,string>>(await File.ReadAllTextAsync(args[1]))!;
            Require(hashes.Count==AccountPlan.Rows.Length && AccountPlan.Rows.All(r=>hashes.TryGetValue(r.Login,out var hash)&&hash.StartsWith("AQAAAA",StringComparison.Ordinal)),"Invalid protected Identity hash input.");
            var existingIds=await db.Users.Select(u=>u.Id).ToArrayAsync();
            var oldState=await ExistingState(db,existingIds);
            var oldRoles=await RoleState(db);
            var count=0;
            foreach(var item in prepared.Where(p=>p.Existing==null))
            {
                var row=item.Row;
                var user=new ApplicationUser { UserName=row.Login, EmployeeID=row.EmployeeId, isActive=true,
                    Email=EmployeeAccountEmailService.Clean(item.Employee.Email),EmailConfirmed=true,
                    CreateAt=DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime,PasswordHash=hashes[row.Login] };
                var result=await users.CreateAsync(user); Require(result.Succeeded,"Identity account creation failed for "+row.Login+": "+string.Join(',',result.Errors.Select(e=>e.Code)));
                result=await users.AddToRoleAsync(user,row.Role); Require(result.Succeeded,"Identity role assignment failed for "+row.Login);
                db.AuthV2UserScopes.Add(new(){UserId=user.Id,Kind=row.Scope,ActorUserId=actor,UpdatedAt=DateTimeOffset.UtcNow});
                var policy=await db.AuthV2PolicyState.SingleAsync(p=>p.Slot==1);
                policy.Version=checked(policy.Version+1);policy.ActorUserId=actor;policy.UpdatedAt=DateTimeOffset.UtcNow;
                db.AuthV2AuditLogs.Add(new(){ActorUserId=actor,EntityKey="AspNetUsers:"+user.Id+":AccountCreated",
                    Reason="AccountCreated:"+user.Id+"; user-requested employee account batch 2026-12-13",
                    BeforeJson="null",AfterJson=JsonSerializer.Serialize(new{user.UserName,user.EmployeeID,user.isActive,Roles=new[]{row.Role},Scope=row.Scope.ToString()}),
                    CreatedAt=DateTimeOffset.UtcNow,PolicyVersion=policy.Version});
                await db.SaveChangesAsync();count++;
            }
            prepared=await Inspect(db,users);await Verify(db,prepared);
            Require(oldState==await ExistingState(db,existingIds),"An existing account changed; rollback.");
            Require(oldRoles==await RoleState(db),"An existing role or role grant changed; rollback.");
            await tx.CommitAsync();
            Print(new { Committed=true,Created=count,Skipped=AccountPlan.Rows.Length-count,Verified=AccountPlan.Rows.Length,ExistingAccountsPreserved=true,ExistingRolesAndGrantsPreserved=true,SuperAdminCreated=0,
                Groups=AccountPlan.Rows.GroupBy(r=>new{r.Role,r.Scope}).Select(g=>new{g.Key.Role,Scope=g.Key.Scope.ToString(),Count=g.Count()}) });
            return 0;
        }
        catch(Exception error)
        {
            Console.Error.WriteLine(error is SqlException sql ? "SQL failure "+sql.Number+"; transaction rolled back if open."
                : error is InvalidOperationException ? error.Message : "Account batch failed ("+error.GetType().Name+"); transaction rolled back if open.");
            return 1;
        }
    }
    private sealed record Prepared(AccountRow Row,Employee Employee,ApplicationUser? Existing);
    private sealed class SidebarSnapshotStore(AuthorizationStateV2 state) : IAuthorizationStoreV2
    {
        public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default) =>
            Task.FromResult<AuthorizationStateV2?>(userId == state.Account.UserId ? state : null);
    }
    private static async Task<List<Prepared>> Inspect(ApplicationDbContext db,UserManager<ApplicationUser> users)
    {
        var list=new List<Prepared>();var emails=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var row in AccountPlan.Rows)
        {
            var employee=await db.Employees.SingleOrDefaultAsync(e=>e.EmployeeID==row.EmployeeId);
            Require(employee is {isActive:true} && employee.EmployeeCode==row.EmployeeCode && AccountPlan.NameKey(employee.LastName+" "+employee.FirstName)==AccountPlan.NameKey(row.Name),"Employee identity mismatch: "+row.Login);
            Require(new ScopeSnapshotV2(row.Scope, employee!.EmployeeID, employee.BranchID, employee.DepartmentID, new HashSet<int>()).IsValid,
                "Employee scope is invalid: "+row.Login);
            var role=await db.Roles.SingleOrDefaultAsync(r=>r.Name==row.Role);
            Require(role!=null && role.NormalizedName!="SUPERADMIN" && !await db.RoleMetadata.AnyAsync(m=>m.RoleId==role.Id&&!m.IsActive) && await db.AuthV2RoleGrants.AnyAsync(g=>g.RoleId==role.Id),"Existing role unavailable: "+row.Role);
            var existing=await users.FindByNameAsync(row.Login);
            var linked=await db.Users.SingleOrDefaultAsync(u=>u.EmployeeID==row.EmployeeId);
            Require(existing==null ? linked==null : existing.EmployeeID==row.EmployeeId && linked?.Id==existing.Id,"Account/employee conflict: "+row.Login);
            if(existing!=null)
            {
                var memberships=await db.UserRoles.Where(r=>r.UserId==existing.Id).Select(r=>r.RoleId).ToArrayAsync();
                var accountScope=await db.AuthV2UserScopes.SingleOrDefaultAsync(s=>s.UserId==existing.Id);
                Require(existing.isActive && memberships.SequenceEqual([role!.Id]) && accountScope?.Kind==row.Scope,"Existing account differs; preserve it: "+row.Login);
            }
            var email=EmployeeAccountEmailService.Clean(employee!.Email);
            if(email!=null)
            {
                Require(System.Net.Mail.MailAddress.TryCreate(email,out _) && emails.Add(email),"Employee email is invalid/duplicated: "+row.Login);
                var normalized=users.NormalizeEmail(email);
                Require(!await db.Users.AnyAsync(u=>u.Id!=(existing==null?"":existing.Id)&&u.NormalizedEmail==normalized),"Email already belongs to another account: "+row.Login);
                Require(!await db.Employees.AnyAsync(e=>e.EmployeeID!=row.EmployeeId && e.Email!=null && e.Email.ToUpper()==normalized),"Email is shared by another employee: "+row.Login);
            }
            list.Add(new(row,employee,existing));
        }
        return list;
    }
    private static async Task Verify(ApplicationDbContext db,List<Prepared> prepared)
    {
        Require(await db.AuthV2SuperAdmin.CountAsync()==1,"Fixed administrator count changed.");
        foreach(var item in prepared)
        {
            var user=item.Existing;Require(user!=null,"Missing requested account: "+item.Row.Login);
            var state=await new EfAuthorizationStoreV2(db).LoadAsync(user!.Id);
            Require(state!=null && state.Account.Active && state.Account.EmployeeActive && state.Account.RoleCount==1 && state.Account.RoleActive && !state.Account.VerifiedSuperAdmin && state.Scope?.IsValid==true && state.Scope.Kind==item.Row.Scope,"Invalid effective authorization state: "+item.Row.Login);
            var engine=new AuthorizationEngineV2(new EfAuthorizationStoreV2(db));
            Require(!(await engine.CheckAsync(user.Id,"Accounts.Edit")).Allowed,"Unexpected account administration grant: "+item.Row.Login);
            Require(!await db.AuthV2UserOverrides.AnyAsync(o=>o.UserId==user.Id),"Unexpected user override: "+item.Row.Login);
        }
    }
    private static async Task<string> ExistingState(ApplicationDbContext db,string[] ids)=>JsonSerializer.Serialize(new {
        Users=await db.Users.AsNoTracking().Where(u=>ids.Contains(u.Id)).OrderBy(u=>u.Id).ToArrayAsync(),
        Roles=await db.UserRoles.AsNoTracking().Where(u=>ids.Contains(u.UserId)).OrderBy(u=>u.UserId).ThenBy(u=>u.RoleId).ToArrayAsync(),
        Scopes=await db.AuthV2UserScopes.AsNoTracking().Where(u=>ids.Contains(u.UserId)).OrderBy(u=>u.UserId).ToArrayAsync(),
        Branches=await db.AuthV2UserScopeBranches.AsNoTracking().Where(u=>ids.Contains(u.UserId)).OrderBy(u=>u.UserId).ThenBy(u=>u.BranchId).ToArrayAsync(),
        Overrides=await db.AuthV2UserOverrides.AsNoTracking().Where(u=>ids.Contains(u.UserId)).OrderBy(u=>u.UserId).ThenBy(u=>u.PermissionId).ToArrayAsync()
    });
    private static async Task<string> RoleState(ApplicationDbContext db)=>JsonSerializer.Serialize(new {
        Roles=await db.Roles.AsNoTracking().OrderBy(r=>r.Id).ToArrayAsync(),
        Metadata=await db.RoleMetadata.AsNoTracking().OrderBy(r=>r.RoleId).ToArrayAsync(),
        Grants=await db.AuthV2RoleGrants.AsNoTracking().OrderBy(r=>r.RoleId).ThenBy(r=>r.PermissionId).ToArrayAsync()
    });
}
