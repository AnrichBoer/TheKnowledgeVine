using KnowledgeVineAPI.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace KnowledgeVineAPI.Models.Portal;
public sealed class PhotoPermission {
 public Guid StudentId {get;set;} public bool FamilyAllowed {get;set;} public bool GroupAllowed {get;set;}
 public string Evidence {get;set;}=""; public Guid RecordedByUserId {get;set;} public DateTime RecordedAt {get;set;} public int Version {get;set;}=1;
}
public sealed class PhotoPost {
 public Guid Id {get;set;} public Guid TeacherUserId {get;set;} public Guid UpdatedByUserId {get;set;}
 public string Audience {get;set;}="individual";public Guid? StudentId {get;set;} public Guid[] SubjectIds {get;set;}=[];public Guid[] AudienceIds {get;set;}=[];
 public string Caption {get;set;}="";public string Status {get;set;}="draft";public int Version {get;set;}=1;
 public DateOnly WeekStart {get;set;}public DateTime CreatedAt {get;set;} public DateTime ExpiresAt {get;set;}
 public DateTime? SubmittedAt {get;set;}public DateTime? EarliestReleaseAt {get;set;} public DateTime? ReleaseAt {get;set;}
 public Guid? ReviewedByUserId {get;set;}public DateTime? ReviewedAt {get;set;}public string Feedback {get;set;}="";
}
public sealed class PhotoAsset {
 public Guid Id {get;set;}public Guid PostId {get;set;}public DateTime CreatedAt {get;set;}public DateTime ExpiresAt {get;set;}
 public string UploadSha256 {get;set;}=""; public int Width {get;set;}public int Height {get;set;}public long Bytes {get;set;}
 public DateTime? RemovedAt {get;set;}public DateTime? DeletedAt {get;set;}public string CleanupError {get;set;}="";
}
public sealed class PhotoEvent {
 public Guid Id {get;set;}=Guid.NewGuid();public Guid? PostId {get;set;} public Guid? StudentId {get;set;}
 public Guid ActorId {get;set;}public DateTime At {get;set;}public string Kind {get;set;}="";public string ContentJson {get;set;}="{}";
}
public static class PhotoModel {
 public static void Configure(ModelBuilder b){
  b.Entity<PhotoPermission>(e=>{e.ToTable("photo_permissions",t=>t.HasCheckConstraint("ck_photo_permission","version>0 AND char_length(evidence) BETWEEN 1 AND 500 AND evidence ~ '[^[:space:]]'"));e.HasKey(x=>x.StudentId);e.HasOne<Student>().WithMany().HasForeignKey(x=>x.StudentId).OnDelete(DeleteBehavior.Restrict);e.HasOne<PortalUser>().WithMany().HasForeignKey(x=>x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);e.Property(x=>x.Evidence).HasMaxLength(500);e.Property(x=>x.RecordedAt).ValueGeneratedOnAddOrUpdate();Version(e.Property(x=>x.Version));});
  b.Entity<PhotoPost>(e=>{e.ToTable("photo_posts",t=>{t.HasCheckConstraint("ck_photo_post_audience","(audience='individual' AND student_id IS NOT NULL) OR (audience='group' AND student_id IS NULL)");t.HasCheckConstraint("ck_photo_post_status","status IN ('draft','pending','changes_requested','approved','withdrawn') AND version>0 AND char_length(caption)<=300 AND char_length(feedback)<=500 AND cardinality(subject_ids)<=20 AND cardinality(audience_ids)<=200 AND array_position(subject_ids,NULL) IS NULL AND array_position(audience_ids,NULL) IS NULL");});e.HasKey(x=>x.Id);e.Property(x=>x.Id).ValueGeneratedNever();e.Property(x=>x.Caption).HasMaxLength(300);e.Property(x=>x.Feedback).HasMaxLength(500);e.Property(x=>x.Status).HasMaxLength(24);e.Property(x=>x.Audience).HasMaxLength(16);e.HasOne<Student>().WithMany().HasForeignKey(x=>x.StudentId).OnDelete(DeleteBehavior.Restrict);e.HasOne<PortalUser>().WithMany().HasForeignKey(x=>x.TeacherUserId).OnDelete(DeleteBehavior.Restrict);e.HasOne<PortalUser>().WithMany().HasForeignKey(x=>x.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);e.HasOne<PortalUser>().WithMany().HasForeignKey(x=>x.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);e.HasIndex(x=>x.ExpiresAt);e.HasIndex(x=>new{x.TeacherUserId,x.WeekStart});e.Property(x=>x.CreatedAt).ValueGeneratedOnAdd();e.Property(x=>x.WeekStart).ValueGeneratedOnAdd();e.Property(x=>x.ExpiresAt).ValueGeneratedOnAdd();e.Property(x=>x.SubmittedAt).ValueGeneratedOnAddOrUpdate();e.Property(x=>x.EarliestReleaseAt).ValueGeneratedOnAddOrUpdate();e.Property(x=>x.ReleaseAt).ValueGeneratedOnAddOrUpdate();e.Property(x=>x.ReviewedAt).ValueGeneratedOnAddOrUpdate();Version(e.Property(x=>x.Version));});
  b.Entity<PhotoAsset>(e=>{e.ToTable("photo_assets",t=>t.HasCheckConstraint("ck_photo_asset","width>0 AND height>0 AND width<=2560 AND height<=2560 AND bytes>0 AND upload_sha256 ~ '^[0-9a-f]{64}$'"));e.HasKey(x=>x.Id);e.Property(x=>x.Id).ValueGeneratedNever();e.HasOne<PhotoPost>().WithMany().HasForeignKey(x=>x.PostId).OnDelete(DeleteBehavior.Restrict);e.HasIndex(x=>x.ExpiresAt);e.Property(x=>x.CreatedAt).ValueGeneratedOnAdd();e.Property(x=>x.ExpiresAt).ValueGeneratedOnAdd();e.Property(x=>x.UploadSha256).HasMaxLength(64);e.Property(x=>x.CleanupError).HasMaxLength(100);});
  b.Entity<PhotoEvent>(e=>{e.ToTable("photo_events");e.HasKey(x=>x.Id);e.Property(x=>x.Id).ValueGeneratedNever();e.HasOne<PhotoPost>().WithMany().HasForeignKey(x=>x.PostId).OnDelete(DeleteBehavior.Restrict);e.HasOne<Student>().WithMany().HasForeignKey(x=>x.StudentId).OnDelete(DeleteBehavior.Restrict);e.HasOne<PortalUser>().WithMany().HasForeignKey(x=>x.ActorId).OnDelete(DeleteBehavior.Restrict);e.HasIndex(x=>x.PostId);e.HasIndex(x=>x.StudentId);e.Property(x=>x.At).HasDefaultValueSql("clock_timestamp()");e.Property(x=>x.ContentJson).HasColumnType("jsonb");e.Property(x=>x.Kind).HasMaxLength(32);});
 }
 private static void Version(Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<int> p){p.HasDefaultValue(1).IsConcurrencyToken().ValueGeneratedOnAddOrUpdate();p.Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);p.Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);}
}
