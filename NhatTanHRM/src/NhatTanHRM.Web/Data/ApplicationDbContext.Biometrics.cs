using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    public DbSet<EmployeeBiometricTemplate> EmployeeBiometricTemplates => Set<EmployeeBiometricTemplate>();
    public DbSet<BiometricDeviceSync> BiometricDeviceSyncs => Set<BiometricDeviceSync>();
    public DbSet<BiometricOperation> BiometricOperations => Set<BiometricOperation>();
    public DbSet<BiometricDeviceCapability> BiometricDeviceCapabilities => Set<BiometricDeviceCapability>();
    public DbSet<BiometricAudit> BiometricAudits => Set<BiometricAudit>();
    public DbSet<AttendanceDeviceEmployeeMapping> AttendanceDeviceEmployeeMappings => Set<AttendanceDeviceEmployeeMapping>();
    public DbSet<EmployeeAttendanceCard> EmployeeAttendanceCards => Set<EmployeeAttendanceCard>();
    public DbSet<AttendanceCardDeviceSync> AttendanceCardDeviceSyncs => Set<AttendanceCardDeviceSync>();

    private static void ConfigureBiometrics(ModelBuilder builder)
    {
        var card=builder.Entity<EmployeeAttendanceCard>();
        card.HasIndex(x=>new{x.EmployeeId,x.Number}).IsUnique();
        card.HasIndex(x=>x.Number).IsUnique().HasFilter("[IsDeleted] = 0");
        card.HasOne<Employee>().WithMany().HasForeignKey(x=>x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        card.Property(x=>x.RowVersion).IsRowVersion();
        var cardSync=builder.Entity<AttendanceCardDeviceSync>();
        cardSync.HasIndex(x=>new{x.CardId,x.DeviceId}).IsUnique();
        cardSync.HasOne(x=>x.Card).WithMany().HasForeignKey(x=>x.CardId).OnDelete(DeleteBehavior.Restrict);
        cardSync.HasOne<AttendanceDevice>().WithMany().HasForeignKey(x=>x.DeviceId).OnDelete(DeleteBehavior.Restrict);
        cardSync.Property(x=>x.RowVersion).IsRowVersion();
        var binding = builder.Entity<AttendanceDeviceEmployeeMapping>();
        binding.HasIndex(x => new { x.DeviceId, x.EmployeeId }).IsUnique();
        binding.HasIndex(x => new { x.DeviceId, x.NumericId }).IsUnique();
        binding.HasOne<AttendanceDevice>().WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict);
        binding.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        binding.Property(x => x.RowVersion).IsRowVersion();
        binding.ToTable("AttendanceDeviceEmployeeMappings", t => t.HasCheckConstraint("CK_DeviceEmployeeMapping_NumericId",
            "[NumericId] > 0 AND TRY_CONVERT(int,[DeviceEmployeeCode]) IS NOT NULL AND TRY_CONVERT(int,[DeviceEmployeeCode]) = [NumericId] AND [DeviceEmployeeCode] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9]%' AND LEN([DeviceEmployeeCode]) > 0"));
        var fingerprint = builder.Entity<EmployeeBiometricTemplate>();
        fingerprint.ToTable("EmployeeBiometricTemplates", t => t.HasCheckConstraint("CK_EmployeeBiometricTemplates_Slot", "[FingerSlot] BETWEEN 0 AND 10"));
        fingerprint.HasIndex(x => new { x.EmployeeId, x.FingerSlot }).IsUnique();
        fingerprint.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        fingerprint.HasOne<AttendanceDevice>().WithMany().HasForeignKey(x => x.SourceDeviceId).OnDelete(DeleteBehavior.Restrict);
        fingerprint.Property(x => x.RowVersion).IsRowVersion();
        fingerprint.Property(x => x.EncryptedTemplate).HasMaxLength(2097152);
        var sync = builder.Entity<BiometricDeviceSync>();
        sync.HasIndex(x => new { x.TemplateId, x.DeviceId }).IsUnique();
        sync.HasOne(x => x.Fingerprint).WithMany().HasForeignKey(x => x.TemplateId).OnDelete(DeleteBehavior.Restrict);
        sync.HasOne<AttendanceDevice>().WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict);
        sync.Property(x => x.RowVersion).IsRowVersion();
        sync.Property(x => x.EncryptedVerifiedTemplate).HasMaxLength(2097152);
        var operation = builder.Entity<BiometricOperation>();
        operation.HasOne<EmployeeAttendanceCard>().WithMany().HasForeignKey(x=>x.CardId).OnDelete(DeleteBehavior.Restrict);
        operation.HasIndex(x => new { x.ActorUserId, x.ClientRequestId }).IsUnique();
        operation.HasIndex(x => x.LeaseDeviceId).IsUnique().HasFilter("[LeaseDeviceId] IS NOT NULL");
        operation.HasIndex(x => new { x.State, x.CreatedAt });
        operation.HasIndex(x => new { x.ParentOperationId, x.DeviceId, x.Kind }).IsUnique().HasFilter("[ParentOperationId] IS NOT NULL");
        operation.HasIndex(x => new { x.AutoDispatch, x.State, x.NextAttemptAt });
        operation.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        operation.HasOne<AttendanceDevice>().WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict);
        operation.Property(x => x.PendingEncryptedTemplate).HasMaxLength(2097152);
        operation.Property(x => x.RowVersion).IsRowVersion();
        builder.Entity<BiometricDeviceCapability>().HasKey(x => x.DeviceId);
        builder.Entity<BiometricDeviceCapability>().HasOne<AttendanceDevice>().WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<BiometricDeviceCapability>().Property(x => x.RowVersion).IsRowVersion();
        builder.Entity<BiometricAudit>().HasIndex(x => new { x.EmployeeId, x.At });
        builder.Entity<BiometricAudit>().HasIndex(x => x.OperationId);
    }
}
