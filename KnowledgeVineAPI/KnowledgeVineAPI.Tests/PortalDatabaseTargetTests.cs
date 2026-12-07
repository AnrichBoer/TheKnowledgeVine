using KnowledgeVineAPI.Data;
using Microsoft.EntityFrameworkCore;

namespace KnowledgeVineAPI.Tests;

public class PortalDatabaseTargetTests
{
    [Theory]
    [InlineData("GOTR_Live")]
    [InlineData("gotr_live")]
    [InlineData("postgres")]
    [InlineData("unrelated_database")]
    public void RejectsNonKnowledgeVineTargetsWithoutConnecting(string database) =>
        Assert.Throws<InvalidOperationException>(() =>
            PortalDatabaseTarget.Validate($"Host=127.0.0.1;Database={database}"));

    [Theory]
    [InlineData("Host=example.com;Database=knowledgevine_local")]
    [InlineData("Host=127.0.0.1;Database=knowledgevine_live")]
    public void LocalChecksCannotTargetRemoteOrProductionDatabases(string connection) =>
        Assert.Throws<InvalidOperationException>(() => PortalDatabaseTarget.Validate(connection, localOnly: true));

    [Fact]
    public void AcceptsTheExplicitLocalTarget() =>
        Assert.Equal("knowledgevine_local", PortalDatabaseTarget.Validate(
            "Host=127.0.0.1;Database=knowledgevine_local", localOnly: true).Database);

    [Fact]
    public void ModelContainsThePlannedSchoolAndIdentityTablesWithoutPasskeys()
    {
        using var db = new PortalDbContext(new DbContextOptionsBuilder<PortalDbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=knowledgevine_local").Options);
        Assert.Equal(new[] { "daily_update_revisions", "daily_update_working_copies", "daily_updates", "notification_deliveries", "notification_outbox", "parent_feed_seen", "parent_note_share_enabled", "parent_note_share_mail", "parent_notes", "parent_notification_preferences", "parent_students", "photo_assets", "photo_events", "photo_permissions", "photo_posts", "portal_agreements", "profile_changes", "push_subscriptions", "role_claims", "roles", "student_teachers", "students",
            "student_report_card_events", "student_report_cards", "user_claims", "user_logins", "user_roles", "user_tokens", "users", "weekly_reminders" }.Order().ToArray(),
            db.Model.GetEntityTypes().Select(x => x.GetTableName()).Order().ToArray());
    }
}
