using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.Validation;

// One-off, explicit import. Never starts the web host, seeds or changes schema.
Console.OutputEncoding = Encoding.UTF8;
if (args.Length != 2 || args[0] is not ("--preview" or "--apply"))
    throw new ArgumentException("Usage: EmployeeRosterImport --preview|--apply <prepared.json>");
var apply = args[0] == "--apply";
var people = JsonSerializer.Deserialize<List<SourceEmployee>>(await File.ReadAllTextAsync(args[1]))
    ?? throw new InvalidOperationException("No input rows.");
var http = new HttpContextAccessor
{
    HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(
        [new Claim(ClaimTypes.Name, "Excel import (user authorized)")], "RosterImport")) }
};
await using var db = new ApplicationDbContextFactory().CreateDbContext([]);
await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
if (pending.Length > 0) throw new InvalidOperationException("Pending migrations: " + string.Join(", ", pending));
var originalAttendance = await db.AttendanceEvents.LongCountAsync();
var originalDevices = await db.AttendanceDevices.LongCountAsync();
var originalAccounts = await db.Users.LongCountAsync();
var originalDefaults = await db.DefaultPermissions.LongCountAsync();
var originalHoang = await db.Employees.AsNoTracking().SingleAsync(e => e.EmployeeID == 1014);
var employees = await db.Employees.Include(e => e.Profile).ToListAsync();
var branches = await db.Branches.ToListAsync();
var positions = await db.Positions.ToListAsync();
var villa = branches.SingleOrDefault(b => Key(b.BranchName) == Key("Biệt Thự"));
var branchCreated = false;
if (people.Any(p => p.BranchId == -1) && villa is null)
{
    villa = new Branch { BranchCode = NextCode(branches.Select(b => b.BranchCode), "CN", 4), BranchName = "Biệt Thự",
        SortOrder = branches.Max(b => b.SortOrder) + 1, isActive = true, WorkScope = BranchWorkScope.Branch };
    Validate(villa, "New villa branch");
    db.Branches.Add(villa);
    branches.Add(villa);
    branchCreated = true;
}
var positionCount = 0;
var added = 0;
var skipped = 0;
var sourceKeys = new HashSet<string>();
var entityCounts = new Dictionary<string, int>();
var decisions = new List<object>();
foreach (var row in people)
{
    var sourceKey = Key(row.Name) + "|" + row.DateOfBirth?.ToString("yyyy-MM-dd") + "|" + row.BranchId;
    if (!sourceKeys.Add(sourceKey)) throw new InvalidOperationException($"Duplicate source identity on row {row.SourceRow}.");
    var existing = employees.Where(e => Key(e.LastName + " " + e.FirstName) == Key(row.Name) &&
        e.DateOfBirth?.Date == row.DateOfBirth?.Date).ToList();
    if (existing.Count > 1) throw new InvalidOperationException($"Ambiguous employee match on row {row.SourceRow}.");
    if (existing.Count == 1)
    {
        if (row.Profile.IdentityNumber is not null && existing[0].Profile?.IdentityNumber is { } oldIdentity && oldIdentity != row.Profile.IdentityNumber)
            throw new InvalidOperationException($"Conflicting identity on row {row.SourceRow}.");
        skipped++;
        decisions.Add(new { row.SourceRow, Result = "Existing employee retained", existing[0].EmployeeCode });
        continue;
    }
    if (row.Profile.IdentityNumber is { } identity && employees.Any(e => e.Profile?.IdentityNumber == identity))
        throw new InvalidOperationException($"Identity number already belongs to another employee on row {row.SourceRow}.");
    if (row.Email is { } email && employees.Any(e => string.Equals(e.Email, email, StringComparison.OrdinalIgnoreCase)))
        throw new InvalidOperationException($"Email already belongs to another employee on row {row.SourceRow}.");
    if (row.PhoneNumber is { } phone && employees.Any(e => e.PhoneNumber == phone))
        throw new InvalidOperationException($"Phone already belongs to another employee on row {row.SourceRow}.");
    var tokens = row.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    var firstIndex = tokens.Length - 1;
    if (tokens[^1].StartsWith('(') && tokens.Length > 2) firstIndex--;
    var employee = new Employee
    {
        EmployeeCode = NextCode(employees.Select(e => e.EmployeeCode), "NV", 6),
        FirstName = string.Join(' ', tokens.Skip(firstIndex)), LastName = string.Join(' ', tokens.Take(firstIndex)),
        Gender = row.Gender, DateOfBirth = row.DateOfBirth, StartDate = row.StartDate,
        PhoneNumber = row.PhoneNumber, Email = row.Email, isActive = true
    };
    if (row.BranchId == -1) employee.Branch = villa!;
    else if (row.BranchId.HasValue)
        employee.Branch = branches.Single(b => b.BranchId == row.BranchId);
    if (!string.IsNullOrWhiteSpace(row.Position))
    {
        var position = positions.SingleOrDefault(p => Key(p.PositionName) == Key(row.Position));
        if (position is null)
        {
            position = new Position { PositionCode = NextCode(positions.Select(p => p.PositionCode), "CV", 4),
                PositionName = row.Position.Trim(), isActive = true };
            Validate(position, $"Position on row {row.SourceRow}");
            db.Positions.Add(position);
            positions.Add(position);
            positionCount++;
        }
        employee.Position = position;
    }
    Validate(employee, $"Employee on row {row.SourceRow}");
    employee.Profile = row.Profile;
    Validate(row.Profile, $"Profile on row {row.SourceRow}");
    foreach (var contact in row.Relatives)
    {
        if (!PartialBirthDateAttribute.TryNormalize(contact.DateOfBirth, out var normalized))
            throw new InvalidOperationException($"Invalid relative birth date on row {row.SourceRow}.");
        contact.DateOfBirth = normalized;
        Validate(contact, $"Relative on row {row.SourceRow}");
        employee.EmergencyContacts.Add(contact);
    }
    foreach (var education in row.Educations)
    {
        Validate(education, $"Education on row {row.SourceRow}");
        employee.Educations.Add(education);
    }
    if (row.BankAccount is not null)
    {
        row.BankAccount.IsPrimary = true;
        Validate(row.BankAccount, $"Bank account on row {row.SourceRow}");
        employee.BankAccounts.Add(row.BankAccount);
    }
    if (row.SocialInsurance is not null)
    {
        Validate(row.SocialInsurance, $"Insurance on row {row.SourceRow}");
        employee.SocialInsurance = row.SocialInsurance;
    }
    db.Employees.Add(employee);
    employees.Add(employee);
    added++;
    decisions.Add(new { row.SourceRow, Result = "New employee", employee.EmployeeCode });
}
foreach (var group in db.ChangeTracker.Entries().Where(e => e.State == EntityState.Added).GroupBy(e => e.Metadata.ClrType.Name))
    entityCounts[group.Key] = group.Count();
if (apply)
{
    // Existing context SaveChanges records individual employee/profile/relative/
    // education/bank audits in the same transaction, with real generated IDs.
    await db.SaveChangesAsync();
    if (await db.AttendanceEvents.LongCountAsync() != originalAttendance || await db.AttendanceDevices.LongCountAsync() != originalDevices ||
        await db.Users.LongCountAsync() != originalAccounts || await db.DefaultPermissions.LongCountAsync() != originalDefaults)
        throw new InvalidOperationException("Protected attendance, devices, accounts or defaults changed.");
    var retained = await db.Employees.AsNoTracking().SingleAsync(e => e.EmployeeID == 1014);
    if (JsonSerializer.Serialize(retained) != JsonSerializer.Serialize(originalHoang))
        throw new InvalidOperationException("Retained Hoang employee changed.");
    db.AuditLogs.Add(new AuditLog { UserName = "Excel import (user authorized)", Action = "Create", EntityName = "EmployeeRosterImport",
        Description = "Import authorized on 2026-12-07 from main roster sheet only; preserve existing employees, attendance and accounts.",
        NewValues = JsonSerializer.Serialize(new { AddedEmployees = added, AddedPositions = positionCount, AddedVillaBranch = branchCreated, SourceRows = decisions }),
        CreatedAt = DateTime.Now });
    await db.SaveChangesAsync();
    await tx.CommitAsync();
}
else await tx.RollbackAsync();
Console.WriteLine(JsonSerializer.Serialize(new { Mode = apply ? "COMMITTED" : "PREVIEW", SourceRows = people.Count,
    AddedEmployees = added, ExistingEmployeesKept = skipped, AddedPositions = positionCount, AddedVillaBranch = branchCreated, EntityCounts = entityCounts }));

static string Key(string value) => string.Join(' ', value.Normalize(NormalizationForm.FormC).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
static string NextCode(IEnumerable<string> existing, string prefix, int width)
{
    var next = existing.Where(c => c.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        .Select(c => int.TryParse(c[prefix.Length..], out var n) ? n : 0).DefaultIfEmpty().Max() + 1;
    return prefix + next.ToString(new string('0', width), CultureInfo.InvariantCulture);
}
static void Validate(object value, string context)
{
    var errors = new List<ValidationResult>();
    if (!Validator.TryValidateObject(value, new ValidationContext(value), errors, true))
        throw new InvalidOperationException(context + ": " + string.Join("; ", errors.Select(e => e.ErrorMessage)));
}
sealed class SourceEmployee
{
    public int SourceRow { get; set; }
    public string Name { get; set; } = "";
    public bool Gender { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public DateTime? StartDate { get; set; }
    public string? Position { get; set; }
    public int? BranchId { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    public EmployeeProfile Profile { get; set; } = new();
    public List<EmployeeEmergencyContact> Relatives { get; set; } = [];
    public List<EmployeeEducation> Educations { get; set; } = [];
    public EmployeeBankAccount? BankAccount { get; set; }
    public EmployeeSocialInsurance? SocialInsurance { get; set; }
}
