using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace NhatTanMail.Data;

public sealed class MailUser : IdentityUser
{
    [MaxLength(120)] public string DisplayName { get; set; } = "";
    [MaxLength(100)] public string Branch { get; set; } = "";
    [MaxLength(100)] public string Department { get; set; } = "";
    public int QuotaMiB { get; set; } = 1024;
    public bool Disabled { get; set; }
    public bool MailProvisioned { get; set; }
    public string? MailSecret { get; set; }
    public string Signature { get; set; } = "";
    [MaxLength(20)] public string Theme { get; set; } = "light";
    [MaxLength(20)] public string ReadingMode { get; set; } = "page";
    public bool Notifications { get; set; } = true;
    public byte[]? Avatar { get; set; }
    public string? AvatarType { get; set; }
}

public sealed class StoredMail
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [ConcurrencyCheck] public Guid Revision { get; set; } = Guid.NewGuid();
    [MaxLength(450)] public string OwnerId { get; set; } = "";
    [MaxLength(150)] public string Folder { get; set; } = "inbox";
    [MaxLength(150)] public string? PreviousFolder { get; set; }
    public string From { get; set; } = "";
    public string SenderName { get; set; } = "";
    public string To { get; set; } = "";
    public string Cc { get; set; } = "";
    public string Bcc { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Html { get; set; } = "";
    public string MessageId { get; set; } = "";
    public string? ReplyToId { get; set; }
    public string References { get; set; } = "";
    public bool Read { get; set; }
    public bool Starred { get; set; }
    public bool Important { get; set; }
    public DateTimeOffset Date { get; set; } = DateTimeOffset.UtcNow;
    public List<MailFile> Files { get; set; } = [];
}

public sealed class MailFile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StoredMailId { get; set; }
    public string Name { get; set; } = "";
    public string MediaType { get; set; } = "application/octet-stream";
    public byte[] Bytes { get; set; } = [];
}

public sealed class Delivery
{
    public Guid Id { get; set; }
    public Guid DraftId { get; set; }
    [MaxLength(450)] public string OwnerId { get; set; } = "";
    public DateTimeOffset Due { get; set; }
    [MaxLength(20), ConcurrencyCheck] public string Status { get; set; } = "Queued";
    public string? Note { get; set; }
    public DateTimeOffset Updated { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class Contact
{
    public int Id { get; set; }
    [MaxLength(450)] public string OwnerId { get; set; } = "";
    [MaxLength(120)] public string Name { get; set; } = "";
    [MaxLength(254)] public string Email { get; set; } = "";
    [MaxLength(100)] public string Group { get; set; } = "";
}

public sealed class MailRule
{
    public int Id { get; set; }
    [MaxLength(450)] public string OwnerId { get; set; } = "";
    [MaxLength(254)] public string Sender { get; set; } = "";
    [MaxLength(200)] public string Subject { get; set; } = "";
    [MaxLength(150)] public string Target { get; set; } = "";
}

public sealed class MailSetting
{
    public int Id { get; set; }
    [MaxLength(450)] public string OwnerId { get; set; } = "";
    [MaxLength(40)] public string Kind { get; set; } = "";
    [MaxLength(300)] public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}

public sealed class AuditEvent
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
    [MaxLength(256)] public string Actor { get; set; } = "";
    [MaxLength(100)] public string Action { get; set; } = "";
    [MaxLength(500)] public string Target { get; set; } = "";
}

public sealed class MailDb(DbContextOptions<MailDb> options) : IdentityDbContext<MailUser>(options)
{
    public DbSet<StoredMail> Mail => Set<StoredMail>();
    public DbSet<MailFile> Files => Set<MailFile>();
    public DbSet<Delivery> Deliveries => Set<Delivery>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<MailRule> Rules => Set<MailRule>();
    public DbSet<MailSetting> Settings => Set<MailSetting>();
    public DbSet<AuditEvent> Audit => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<StoredMail>().HasIndex(x => new { x.OwnerId, x.Folder, x.Date });
        builder.Entity<Contact>().HasIndex(x => new { x.OwnerId, x.Email }).IsUnique();
        builder.Entity<MailRule>().HasIndex(x => x.OwnerId);
        builder.Entity<Delivery>().HasIndex(x => new { x.Status, x.Due });
        builder.Entity<Delivery>().HasIndex(x => x.DraftId).IsUnique();
        builder.Entity<MailSetting>().HasIndex(x => new { x.OwnerId, x.Kind, x.Key }).IsUnique();
        builder.Entity<AuditEvent>().HasIndex(x => x.At);
    }
}
