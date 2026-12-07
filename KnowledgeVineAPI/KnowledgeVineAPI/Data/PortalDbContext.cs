using System.Text.RegularExpressions;
using KnowledgeVineAPI.Models.Portal;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace KnowledgeVineAPI.Data;

public sealed class PortalDbContext(DbContextOptions<PortalDbContext> options)
    : IdentityDbContext<PortalUser, IdentityRole<Guid>, Guid>(options)
{
    // Keep runtime and design-time models identical, without enabling optional passkey storage.
    protected override Version SchemaVersion => IdentitySchemaVersions.Version2;

    public DbSet<Student> Students => Set<Student>();
    public DbSet<ParentStudent> ParentStudents => Set<ParentStudent>();
    public DbSet<DailyUpdate> DailyUpdates => Set<DailyUpdate>();
    public DbSet<DailyUpdateWorkingCopy> WorkingCopies => Set<DailyUpdateWorkingCopy>();
    public DbSet<ParentNotificationPreference> NotificationPreferences => Set<ParentNotificationPreference>();
    public DbSet<PortalPushSubscription> PushSubscriptions => Set<PortalPushSubscription>();
    public DbSet<PortalNotificationOutbox> NotificationOutbox => Set<PortalNotificationOutbox>();
    public DbSet<PortalNotificationDelivery> NotificationDeliveries => Set<PortalNotificationDelivery>();
    public DbSet<StudentTeacher> StudentTeachers => Set<StudentTeacher>();
    public DbSet<DailyUpdateRevision> DailyUpdateRevisions => Set<DailyUpdateRevision>();
    public DbSet<ParentFeedSeen> ParentFeedSeen => Set<ParentFeedSeen>();
    public DbSet<ParentNoteShareMail> ParentNoteShareMails => Set<ParentNoteShareMail>();
    public DbSet<ParentNoteShareEnabled> ParentNoteShareEnabled => Set<ParentNoteShareEnabled>();
    public DbSet<WeeklyReminder> WeeklyReminders => Set<WeeklyReminder>();
    public DbSet<ParentMessage> ParentMessages => Set<ParentMessage>();
    public DbSet<PortalAgreement> PortalAgreements => Set<PortalAgreement>();
    public DbSet<PortalProfileChange> ProfileChanges => Set<PortalProfileChange>();

    public DbSet<PhotoPost> PhotoPosts => Set<PhotoPost>();
    public DbSet<PhotoAsset> PhotoAssets => Set<PhotoAsset>();
    public DbSet<PhotoPermission> PhotoPermissions => Set<PhotoPermission>();
    public DbSet<PhotoEvent> PhotoEvents => Set<PhotoEvent>();
    public DbSet<StudentReportCard> ReportCards => Set<StudentReportCard>();
    public DbSet<StudentReportCardEvent> ReportCardEvents => Set<StudentReportCardEvent>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<PortalUser>(b =>
        {
            b.ToTable("users", t => t.HasCheckConstraint("ck_users_names", "first_name ~ '[^[:space:]]' AND last_name ~ '[^[:space:]]'"));
            b.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
            b.Property(x => x.LastName).HasMaxLength(100).IsRequired();
            b.Property(x => x.Email).IsRequired();
            b.Property(x => x.PhoneNumber).HasColumnType("text");
            b.Property(x => x.IsActive).HasDefaultValue(true);
            b.HasIndex(x => x.NormalizedEmail).IsUnique().HasDatabaseName("ux_users_normalized_email");
            ConfigureTimestamps(b.Property(x => x.CreatedAt), b.Property(x => x.UpdatedAt));
        });
        builder.Entity<IdentityRole<Guid>>(b =>
        {
            b.ToTable("roles");
            b.HasData(Role(PortalRoles.AdminId, PortalRoles.Admin),
                Role(PortalRoles.TeacherId, PortalRoles.Teacher), Role(PortalRoles.ParentId, PortalRoles.Parent));
        });
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");
        builder.Entity<IdentityUserLogin<Guid>>(b =>
        {
            b.ToTable("user_logins");
            b.Property(x => x.LoginProvider).HasMaxLength(256);
            b.Property(x => x.ProviderKey).HasMaxLength(256);
        });
        builder.Entity<IdentityUserToken<Guid>>(b =>
        {
            b.ToTable("user_tokens");
            b.Property(x => x.LoginProvider).HasMaxLength(256);
            b.Property(x => x.Name).HasMaxLength(256);
        });
        builder.Entity<Student>(b =>
        {
            b.ToTable("students", t => t.HasCheckConstraint("ck_students_names", "first_name ~ '[^[:space:]]' AND last_name ~ '[^[:space:]]'"));
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
            b.Property(x => x.LastName).HasMaxLength(100).IsRequired();
            b.Property(x => x.IsActive).HasDefaultValue(true);
            ConfigureTimestamps(b.Property(x => x.CreatedAt), b.Property(x => x.UpdatedAt));
        });
        builder.Entity<StudentTeacher>(b =>
        {
            b.ToTable("student_teachers");
            b.HasKey(x => new { x.StudentId, x.TeacherUserId });
            b.HasOne<Student>().WithMany(s => s.Teachers).HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.TeacherUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.AssignedByUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.TeacherUserId);
            b.HasIndex(x => x.AssignedByUserId);
            b.Property(x => x.CreatedAt).HasDefaultValueSql("clock_timestamp()");
        });
        builder.Entity<ParentStudent>(b =>
        {
            b.ToTable("parent_students");
            b.HasKey(x => new { x.ParentUserId, x.StudentId });
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.ParentUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.LinkedByUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.StudentId);
            b.HasIndex(x => x.LinkedByUserId);
            b.Property(x => x.CreatedAt).HasDefaultValueSql("clock_timestamp()");
        });
        builder.Entity<DailyUpdate>(b =>
        {
            b.ToTable("daily_updates", t =>
            {
                t.HasCheckConstraint("ck_daily_updates_status", "status IN ('draft', 'shared')");
                t.HasCheckConstraint("ck_daily_updates_note", "char_length(note_text) <= 2000 AND (status = 'draft' OR note_text ~ '[^[:space:]]' OR cardinality(potty_checks)>0 OR changes_visits IS NOT NULL OR potty_notes ~ '[^[:space:]]' OR breakfast IS NOT NULL OR snack IS NOT NULL OR lunch IS NOT NULL OR cardinality(moods)>0 OR nap_status IS NOT NULL)");
                t.HasCheckConstraint("ck_daily_updates_care", """
                    cardinality(potty_checks)<=4 AND coalesce(array_ndims(potty_checks),1)=1
                    AND potty_checks <@ ARRAY['dry','wet','bm','toilet']::text[] AND array_position(potty_checks,NULL) IS NULL
                    AND (changes_visits IS NULL OR changes_visits BETWEEN 0 AND 99)
                    AND char_length(potty_notes)<=300
                    AND (breakfast IS NULL OR breakfast IN ('all','some','little_none'))
                    AND (snack IS NULL OR snack IN ('all','some','little_none'))
                    AND (lunch IS NULL OR lunch IN ('all','some','little_none'))
                    AND cardinality(moods)<=5 AND coalesce(array_ndims(moods),1)=1
                    AND moods <@ ARRAY['happy','calm','tired','upset','other']::text[] AND array_position(moods,NULL) IS NULL
                    AND char_length(mood_other)<=120 AND ('other'=ANY(moods) OR mood_other !~ '[^[:space:]]')
                    AND (nap_status IS NULL OR nap_status IN ('no_nap','slept'))
                    AND (nap_start IS NULL OR nap_start ~ '^([01][0-9]|2[0-3]):[0-5][0-9]$')
                    AND (nap_end IS NULL OR nap_end ~ '^([01][0-9]|2[0-3]):[0-5][0-9]$')
                    AND (nap_status IS NOT DISTINCT FROM 'slept' OR (nap_start IS NULL AND nap_end IS NULL))
                    AND (nap_start IS NULL OR nap_end IS NULL OR nap_end>nap_start)
                    AND (status='draft' OR ((nap_start IS NULL)=(nap_end IS NULL)))
                    """);
                t.HasCheckConstraint("ck_daily_updates_shared_at", "status = 'draft' OR shared_at IS NOT NULL");
                t.HasCheckConstraint("ck_daily_updates_version", "version > 0");
                t.HasCheckConstraint("ck_daily_updates_release_at", "(shared_at IS NULL AND release_at IS NULL) OR (shared_at IS NOT NULL AND release_at IS NOT NULL AND release_at >= shared_at)");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.PublicationEpoch).HasDefaultValue(1).ValueGeneratedOnAddOrUpdate();
            b.Property(x => x.NoteText).HasColumnType("text").IsRequired();
            b.Property(x => x.PottyChecks).HasColumnType("text[]").HasDefaultValueSql("ARRAY[]::text[]").IsRequired();
            b.Property(x => x.ChangesVisits);
            b.Property(x => x.PottyNotes).HasMaxLength(300).HasDefaultValue("").IsRequired();
            b.Property(x => x.Breakfast).HasMaxLength(16);
            b.Property(x => x.Snack).HasMaxLength(16);
            b.Property(x => x.Lunch).HasMaxLength(16);
            b.Property(x => x.Moods).HasColumnType("text[]").HasDefaultValueSql("ARRAY[]::text[]").IsRequired();
            b.Property(x => x.MoodOther).HasMaxLength(120).HasDefaultValue("").IsRequired();
            b.Property(x => x.NapStatus).HasMaxLength(16);
            b.Property(x => x.NapStart).HasMaxLength(5);
            b.Property(x => x.NapEnd).HasMaxLength(5);
            b.Property(x => x.Status).HasMaxLength(16).HasDefaultValue(DailyUpdateStatuses.Draft).IsRequired();
            b.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.StudentId, x.UpdateDate }).IsUnique().HasDatabaseName("ux_daily_updates_student_date");
            b.HasIndex(x => x.CreatedByUserId);
            b.HasIndex(x => x.UpdatedByUserId);
            ConfigureTimestamps(b.Property(x => x.CreatedAt), b.Property(x => x.UpdatedAt));
            b.Property(x => x.SharedAt).ValueGeneratedOnAddOrUpdate();
            b.Property(x => x.ReleaseAt).ValueGeneratedOnAddOrUpdate();
            var version = b.Property(x => x.Version).HasDefaultValue(1).IsConcurrencyToken().ValueGeneratedOnAddOrUpdate();
            version.Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
            version.Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        });
        builder.Entity<ParentFeedSeen>(b =>
        {
            b.ToTable("parent_feed_seen");
            b.HasKey(x => new { x.ParentUserId, x.StudentId });
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.ParentUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.StudentId);
            b.Property(x => x.LastSeenAt).IsRequired();
        });
        builder.Entity<ParentNoteShareMail>(b =>
        {
            b.ToTable("parent_note_share_mail");
            b.HasKey(x => x.DailyUpdateId);
            b.HasOne<DailyUpdate>().WithMany().HasForeignKey(x => x.DailyUpdateId).OnDelete(DeleteBehavior.Restrict);
            b.Property(x => x.SentAt).IsRequired();
        });
        builder.Entity<ParentNoteShareEnabled>(b =>
        {
            b.ToTable("parent_note_share_enabled", t => t.HasCheckConstraint("ck_parent_note_share_enabled_singleton", "id = 1"));
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.EnabledAt).IsRequired();
        });
        builder.Entity<DailyUpdateRevision>(b =>
        {
            b.ToTable("daily_update_revisions", t => {
                t.HasCheckConstraint("ck_note_revision_decision", "decision IN ('pending','approved','changes_requested','legacy')");
                t.HasCheckConstraint("ck_note_revision_audit", "source_version>0 AND publication_epoch>0 AND version>0 AND jsonb_typeof(content_json)='object' AND ((decision='pending' AND reviewed_at IS NULL AND reviewed_by_user_id IS NULL AND release_at IS NULL AND feedback='') OR (decision='legacy' AND is_baseline AND reviewed_at IS NULL AND reviewed_by_user_id IS NULL AND release_at>=earliest_release_at AND feedback='') OR (decision IN ('approved','changes_requested') AND reviewed_at>=submitted_at AND reviewed_by_user_id IS NOT NULL AND ((decision='approved' AND release_at>=reviewed_at AND release_at>=earliest_release_at AND feedback='') OR (decision='changes_requested' AND release_at IS NULL AND feedback ~ '[^[:space:]]'))))");
            });
            b.HasKey(x=>x.Id); b.Property(x=>x.Id).ValueGeneratedNever();
            b.HasOne<DailyUpdate>().WithMany().HasForeignKey(x=>x.DailyUpdateId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x=>x.SubmittedByUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x=>x.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x=>new {x.DailyUpdateId,x.SourceVersion}).IsUnique();
            b.HasIndex(x=>x.SubmittedByUserId); b.HasIndex(x=>x.ReviewedByUserId);
            b.Property(x=>x.ContentJson).HasColumnType("jsonb").IsRequired();
            b.Property(x=>x.Decision).HasMaxLength(24).IsRequired(); b.Property(x=>x.Feedback).HasMaxLength(500).IsRequired();
            b.Property(x=>x.ReviewedAt).ValueGeneratedOnAddOrUpdate();
            b.Property(x=>x.ReleaseAt).ValueGeneratedOnAddOrUpdate();
            var version=b.Property(x=>x.Version).HasDefaultValue(1).IsConcurrencyToken().ValueGeneratedOnAddOrUpdate();
            version.Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore); version.Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        });
        // The in-memory provider has no note triggers. Keep client timestamps so feed tests can
        // store share and correction times. Relational saves still let PostgreSQL generate them.
        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory")
        {
            foreach (var property in new[]
            {
                builder.Entity<DailyUpdate>().Property(nameof(DailyUpdate.CreatedAt)).Metadata,
                builder.Entity<DailyUpdate>().Property(nameof(DailyUpdate.UpdatedAt)).Metadata,
                builder.Entity<DailyUpdate>().Property(nameof(DailyUpdate.SharedAt)).Metadata,
                builder.Entity<DailyUpdate>().Property(nameof(DailyUpdate.ReleaseAt)).Metadata,
                builder.Entity<DailyUpdate>().Property(nameof(DailyUpdate.Version)).Metadata,
                builder.Entity<DailyUpdateRevision>().Property(nameof(DailyUpdateRevision.SubmittedAt)).Metadata,
                builder.Entity<DailyUpdateRevision>().Property(nameof(DailyUpdateRevision.EarliestReleaseAt)).Metadata,
                builder.Entity<DailyUpdateRevision>().Property(nameof(DailyUpdateRevision.ReviewedAt)).Metadata,
                builder.Entity<DailyUpdateRevision>().Property(nameof(DailyUpdateRevision.ReleaseAt)).Metadata,
                builder.Entity<DailyUpdateRevision>().Property(nameof(DailyUpdateRevision.Version)).Metadata
            })
            {
                property.SetBeforeSaveBehavior(PropertySaveBehavior.Save);
                property.SetAfterSaveBehavior(PropertySaveBehavior.Save);
                property.ValueGenerated = ValueGenerated.Never;
            }
        }

        builder.Entity<WeeklyReminder>(b =>
        {
            b.ToTable("weekly_reminders", t =>
            {
                t.HasCheckConstraint("ck_weekly_reminders_content", "title ~ '[^[:space:]]' AND message ~ '[^[:space:]]'");
                t.HasCheckConstraint("ck_weekly_reminders_week", "extract(isodow FROM week_start)=1 AND week_start=(date_trunc('week', timezone('Africa/Johannesburg', posted_at)))::date");
                t.HasCheckConstraint("ck_weekly_reminders_audit", "version>0 AND updated_at>=posted_at AND (removed_at IS NULL OR (removed_at>=posted_at AND removed_at<=updated_at))");
            });
            b.HasKey(x => x.Id); b.Property(x => x.Id).ValueGeneratedNever();
            b.HasIndex(x => x.WeekStart).IsUnique();
            b.Property(x => x.Title).HasMaxLength(120).IsRequired();
            b.Property(x => x.Message).HasMaxLength(1000).IsRequired();
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.CreatedByUserId); b.HasIndex(x => x.UpdatedByUserId);
            b.Property(x => x.PostedAt).ValueGeneratedOnAddOrUpdate();
            b.Property(x => x.UpdatedAt).ValueGeneratedOnAddOrUpdate();
            var removed=b.Property(x => x.RemovedAt).ValueGeneratedOnAddOrUpdate();
            removed.Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Save);
            removed.Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Save);
            var version=b.Property(x => x.Version).HasDefaultValue(1).IsConcurrencyToken().ValueGeneratedOnAddOrUpdate();
            version.Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
            version.Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        });

        builder.Entity<ParentMessage>(b =>
        {
            b.ToTable("parent_notes", t => {
                t.HasCheckConstraint("ck_parent_notes_message", "char_length(message) BETWEEN 1 AND 500 AND message ~ '[^[:space:]]'");
                t.HasCheckConstraint("ck_parent_notes_state", "version>0 AND ((reviewed_at IS NULL AND reviewed_by_user_id IS NULL) OR (reviewed_at>=sent_at AND reviewed_by_user_id IS NOT NULL AND cancelled_at IS NULL)) AND (cancelled_at IS NULL OR cancelled_at>=sent_at)");
            });
            b.HasKey(x=>x.Id); b.Property(x=>x.Id).ValueGeneratedNever();
            b.Property(x=>x.Message).HasMaxLength(500).IsRequired();
            b.HasOne<Student>().WithMany().HasForeignKey(x=>x.StudentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x=>x.ParentUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x=>x.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x=>new { x.StudentId, x.TargetDate });
            b.HasIndex(x=>new { x.ParentUserId, x.SentAt });
            b.HasIndex(x=>x.ReviewedByUserId);
            b.Property(x=>x.SentAt).ValueGeneratedOnAdd();
            b.Property(x=>x.TargetDate).ValueGeneratedOnAdd();
            var version=b.Property(x=>x.Version).HasDefaultValue(1).IsConcurrencyToken().ValueGeneratedOnAddOrUpdate();
            version.Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
            version.Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        });

        builder.Entity<PortalAgreement>(b =>
        {
            b.ToTable("portal_agreements", t => t.HasCheckConstraint("ck_portal_agreement_documents",
                "terms_version ~ '[^[:space:]]' AND privacy_version ~ '[^[:space:]]' AND terms_sha256 ~ '^[0-9a-f]{64}$' AND privacy_sha256 ~ '^[0-9a-f]{64}$' AND char_length(terms_text)>0 AND char_length(privacy_text)>0"));
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            b.Property(x => x.TermsVersion).HasMaxLength(64).IsRequired();
            b.Property(x => x.PrivacyVersion).HasMaxLength(64).IsRequired();
            b.Property(x => x.TermsSha256).HasMaxLength(64).IsRequired();
            b.Property(x => x.PrivacySha256).HasMaxLength(64).IsRequired();
            b.Property(x => x.TermsText).HasColumnType("text").IsRequired();
            b.Property(x => x.PrivacyText).HasColumnType("text").IsRequired();
            b.Property(x => x.AcceptedAt).HasDefaultValueSql("clock_timestamp()").ValueGeneratedOnAdd();
            b.HasIndex(x => new { x.UserId, x.TermsVersion, x.PrivacyVersion }).IsUnique();
        });

        builder.Entity<PortalProfileChange>(b =>
        {
            b.ToTable("profile_changes", t =>
            {
                t.HasCheckConstraint("ck_profile_change_target", "(user_id IS NOT NULL) <> (student_id IS NOT NULL)");
                t.HasCheckConstraint("ck_profile_change_names", "before_first_name ~ '[^[:space:]]' AND before_last_name ~ '[^[:space:]]' AND after_first_name ~ '[^[:space:]]' AND after_last_name ~ '[^[:space:]]' AND (before_first_name <> after_first_name OR before_last_name <> after_last_name)");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.BeforeFirstName).HasMaxLength(100).IsRequired();
            b.Property(x => x.BeforeLastName).HasMaxLength(100).IsRequired();
            b.Property(x => x.AfterFirstName).HasMaxLength(100).IsRequired();
            b.Property(x => x.AfterLastName).HasMaxLength(100).IsRequired();
            b.Property(x => x.ChangedAt).HasDefaultValueSql("clock_timestamp()").ValueGeneratedOnAdd();
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        });

        PhotoModel.Configure(builder);
        StudentReportCardModel.Configure(builder);
        WorkingCopyModel.Configure(builder);
        NotificationModel.Configure(builder);

        foreach (var entity in builder.Model.GetEntityTypes())
            foreach (var property in entity.GetProperties())
                property.SetColumnName(Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
    }

    private static IdentityRole<Guid> Role(Guid id, string name) => new()
    {
        Id = id, Name = name, NormalizedName = name.ToUpperInvariant(), ConcurrencyStamp = id.ToString()
    };

    private static void ConfigureTimestamps(
        Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<DateTime> created,
        Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<DateTime> updated)
    {
        created.HasDefaultValueSql("clock_timestamp()");
        updated.HasDefaultValueSql("clock_timestamp()").ValueGeneratedOnAddOrUpdate();
        updated.Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
        updated.Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
    }
}
