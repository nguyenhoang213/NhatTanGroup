using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
namespace NhatTanHRM.Data;
public static class RoleMetadataModel
{
 public static void Configure(ModelBuilder builder)
 {
        builder.Entity<RoleMetadata>(entity =>
        {
            entity.ToTable("RoleMetadata");
            entity.HasKey(item => item.RoleId);
            entity.Property(item => item.Code).HasMaxLength(80).IsRequired();
            entity.Property(item => item.Description).HasMaxLength(500).IsRequired();
            entity.Property(item => item.IsActive).HasDefaultValue(true);
            entity.Property(item => item.CreatedByUserId).HasMaxLength(450);
            entity.Property(item => item.UpdatedByUserId).HasMaxLength(450);
            entity.HasIndex(item => item.Code).IsUnique();
            entity.HasOne<IdentityRole>().WithOne().HasForeignKey<RoleMetadata>(item => item.RoleId).OnDelete(DeleteBehavior.Cascade);
        });
 }
}
