using KnowledgeVineAPI.Models.Portal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace KnowledgeVineAPI.Data;

internal static class WorkingCopyModel
{
    public static void Configure(ModelBuilder builder)
    {
        builder.Entity<DailyUpdateWorkingCopy>(b =>
        {
            b.ToTable("daily_update_working_copies", t =>
            {
                t.HasCheckConstraint("ck_working_copy_content", "char_length(note_text)<=2000 AND jsonb_typeof(care_json)='object' AND state IN ('active','submitted','discarded') AND (state='active' OR (note_text='' AND care_json='{}'::jsonb))");
                t.HasCheckConstraint("ck_working_copy_version", "version>0 AND (base_note_version IS NULL OR base_note_version>0) AND (submitted_note_version IS NULL OR submitted_note_version>0) AND last_request_hash ~ '^[0-9a-f]{64}$'");
            });
            b.HasKey(x=>x.Id);b.Property(x=>x.Id).ValueGeneratedNever();
            b.HasIndex(x=>new{x.StudentId,x.UpdateDate}).IsUnique();
            b.HasOne<Student>().WithMany().HasForeignKey(x=>x.StudentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x=>x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x=>x.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);
            b.Property(x=>x.NoteText).HasColumnType("text").IsRequired();
            b.Property(x=>x.CareJson).HasColumnType("jsonb").IsRequired();
            b.Property(x=>x.State).HasMaxLength(16).IsRequired();
            b.Property(x=>x.LastRequestHash).HasMaxLength(64).IsRequired();
            b.Property(x=>x.CreatedAt).ValueGeneratedOnAddOrUpdate();
            b.Property(x=>x.UpdatedAt).ValueGeneratedOnAddOrUpdate();
            var v=b.Property(x=>x.Version).HasDefaultValue(1).IsConcurrencyToken().ValueGeneratedOnAddOrUpdate();
            v.Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
            v.Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        });
    }
}
