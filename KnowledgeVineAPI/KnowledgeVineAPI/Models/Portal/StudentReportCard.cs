using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace KnowledgeVineAPI.Models.Portal;

public sealed class StudentReportCard
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public string Title { get; set; } = "";
    public int AcademicYear { get; set; }
    public int Term { get; set; }
    public string Status { get; set; } = "draft";
    public string OriginalFilename { get; set; } = "";
    public long ByteSize { get; set; }
    public string Sha256 { get; set; } = "";
    public int PageCount { get; set; }
    public Guid UploadedByUserId { get; set; }
    public Guid? ActionByUserId { get; set; }
    public Guid? PublishedByUserId { get; set; }
    public DateTime UploadedAt { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime? FirstPublishedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public Guid? ReplacesReportId { get; set; }
    public DateTime? WithdrawnAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public DateTime? CleanupLastAttemptAt { get; set; }
    public string CleanupError { get; set; } = "";
    public int Version { get; set; } = 1;
}

public sealed class StudentReportCardEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReportCardId { get; set; }
    public Guid? ActorUserId { get; set; }
    public string Kind { get; set; } = "";
    public DateTime OccurredAt { get; set; }
    public int SourceVersion { get; set; }
}

public static class StudentReportCardModel
{
    public static void Configure(ModelBuilder b)
    {
        b.Entity<StudentReportCard>(e =>
        {
            e.ToTable("student_report_cards", t =>
            {
                t.HasCheckConstraint("ck_report_content", "char_length(title) BETWEEN 1 AND 120 AND title ~ '[^[:space:]]' AND academic_year BETWEEN 2000 AND 2100 AND term BETWEEN 1 AND 4 AND byte_size BETWEEN 1 AND 10485760 AND page_count BETWEEN 1 AND 50 AND sha256 ~ '^[0-9a-f]{64}$' AND version>0");
                t.HasCheckConstraint("ck_report_state", "status IN ('draft','published','withdrawn','expired') AND expires_at>uploaded_at AND ((published_at IS NULL AND first_published_at IS NULL AND published_by_user_id IS NULL) OR (published_at IS NOT NULL AND first_published_at IS NOT NULL AND published_by_user_id IS NOT NULL AND first_published_at<=published_at AND expires_at=first_published_at+interval '30 days')) AND (status<>'published' OR published_at IS NOT NULL) AND (status<>'withdrawn' OR withdrawn_at IS NOT NULL) AND (deleted_at IS NULL OR (status IN ('withdrawn','expired') AND cleanup_last_attempt_at IS NOT NULL))");
            });
            e.HasKey(x => x.Id); e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.UploadedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.ActionByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.PublishedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<StudentReportCard>().WithMany().HasForeignKey(x => x.ReplacesReportId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Title).HasMaxLength(120); e.Property(x => x.OriginalFilename).HasMaxLength(180);
            e.Property(x => x.Status).HasMaxLength(16); e.Property(x => x.Sha256).HasMaxLength(64);
            e.Property(x => x.CleanupError).HasMaxLength(160);
            e.HasIndex(x => new { x.StudentId, x.AcademicYear, x.Term }).IsUnique()
                .HasFilter("status='published'").HasDatabaseName("ux_report_published_period");
            e.HasIndex(x => x.ExpiresAt); e.HasIndex(x => new { x.StudentId, x.UploadedAt });
            e.Property(x => x.UploadedAt).ValueGeneratedOnAdd();
            e.Property(x => x.PublishedAt).ValueGeneratedOnAddOrUpdate();
            e.Property(x => x.FirstPublishedAt).ValueGeneratedOnAddOrUpdate();
            e.Property(x => x.ExpiresAt).ValueGeneratedOnAddOrUpdate();
            e.Property(x => x.WithdrawnAt).ValueGeneratedOnAddOrUpdate();
            var version = e.Property(x => x.Version).HasDefaultValue(1).IsConcurrencyToken().ValueGeneratedOnAddOrUpdate();
            version.Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
            version.Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        });
        b.Entity<StudentReportCardEvent>(e =>
        {
            e.ToTable("student_report_card_events", t => t.HasCheckConstraint("ck_report_event", "kind IN ('uploaded','published','withdrawn','replaced','title_changed','expired','deleted','cleanup_failed') AND source_version>0"));
            e.HasKey(x => x.Id); e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne<StudentReportCard>().WithMany().HasForeignKey(x => x.ReportCardId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Kind).HasMaxLength(24); e.Property(x => x.OccurredAt).ValueGeneratedOnAdd();
            e.HasIndex(x => new { x.ReportCardId, x.OccurredAt });
        });
    }
}
