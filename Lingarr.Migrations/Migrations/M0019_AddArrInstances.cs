using FluentMigrator;

namespace Lingarr.Migrations.Migrations;

[Migration(19)]
public class M0019_AddArrInstances : Migration
{
    public override void Up()
    {
        // One row per configured Sonarr/Radarr connection. api_key holds the same
        // AES-encrypted ciphertext the flat settings store used; the backfill below copies it
        // verbatim (no re-encryption), so the existing decrypt path keeps working.
        Create.Table("arr_instances")
            .WithColumn("id").AsInt32().PrimaryKey().Identity()
            .WithColumn("kind").AsString(16).NotNullable()
            .WithColumn("name").AsString(255).NotNullable()
            .WithColumn("url").AsCustom("TEXT").NotNullable()
            .WithColumn("api_key").AsCustom("TEXT").NotNullable()
            .WithColumn("default_include").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("settings_completed").AsBoolean().NotNullable().WithDefaultValue(false)
            // Default to UTC-now so the backfill below can omit these and the whole app's
            // UTC-everywhere assumption holds. A raw CURRENT_TIMESTAMP would store session-local
            // time on Postgres/MySQL, which the reader treats as UTC (a timezone-offset skew).
            .WithColumn("created_at").AsDateTime().NotNullable().WithDefault(SystemMethods.CurrentUTCDateTime)
            .WithColumn("updated_at").AsDateTime().NotNullable().WithDefault(SystemMethods.CurrentUTCDateTime);

        // Nullable link from media to its owning instance. Kept nullable in this phase so the
        // running sync (which does not set it yet) keeps inserting rows; a later phase makes it
        // required once sync stamps the instance. No DB-level FK is added: SQLite cannot attach
        // one to an existing table via ALTER, so the relationship lives at the EF layer only.
        Alter.Table("shows").AddColumn("arr_instance_id").AsInt32().Nullable();
        Alter.Table("movies").AddColumn("arr_instance_id").AsInt32().Nullable();

        // Unique so a show/movie can exist at most once per instance: the sync does a
        // check-then-insert with no cross-job serialization (the scheduled sync and the
        // webhook/on-demand path run on separate contexts), so without this a race could create
        // duplicate rows. (arr_instance_id is nullable, but every insert stamps it, so real rows
        // are non-null and the pair is genuinely unique.)
        Create.Index("ix_shows_arr_instance_sonarr")
            .OnTable("shows").OnColumn("arr_instance_id").Ascending().OnColumn("sonarr_id").Ascending()
            .WithOptions().Unique();
        Create.Index("ix_movies_arr_instance_radarr")
            .OnTable("movies").OnColumn("arr_instance_id").Ascending().OnColumn("radarr_id").Ascending()
            .WithOptions().Unique();

        // Seed the default Sonarr/Radarr instances from the existing flat settings. The boolean
        // columns are fed the boolean expression `... IN ('true','1')` directly, which is valid
        // across SQLite (0/1), Postgres (real boolean) and MySQL (tinyint).
        // created_at/updated_at are omitted so the UTC default above fills them.
        Execute.Sql(@"
INSERT INTO arr_instances (kind, name, url, api_key, default_include, settings_completed)
SELECT 'sonarr', 'Sonarr',
       COALESCE((SELECT value FROM settings WHERE key = 'sonarr_url'), ''),
       COALESCE((SELECT value FROM settings WHERE key = 'sonarr_api_key'), ''),
       COALESCE((SELECT value FROM settings WHERE key = 'sonarr_default_include'), 'true') IN ('true', '1'),
       COALESCE((SELECT value FROM settings WHERE key = 'sonarr_settings_completed'), 'false') IN ('true', '1');");

        Execute.Sql(@"
INSERT INTO arr_instances (kind, name, url, api_key, default_include, settings_completed)
SELECT 'radarr', 'Radarr',
       COALESCE((SELECT value FROM settings WHERE key = 'radarr_url'), ''),
       COALESCE((SELECT value FROM settings WHERE key = 'radarr_api_key'), ''),
       COALESCE((SELECT value FROM settings WHERE key = 'radarr_default_include'), 'true') IN ('true', '1'),
       COALESCE((SELECT value FROM settings WHERE key = 'radarr_settings_completed'), 'false') IN ('true', '1');");

        // Stamp every existing show/movie onto its default instance so nothing is orphaned.
        Execute.Sql("UPDATE shows SET arr_instance_id = (SELECT id FROM arr_instances WHERE kind = 'sonarr' AND name = 'Sonarr');");
        Execute.Sql("UPDATE movies SET arr_instance_id = (SELECT id FROM arr_instances WHERE kind = 'radarr' AND name = 'Radarr');");
    }

    public override void Down()
    {
        Delete.Index("ix_movies_arr_instance_radarr").OnTable("movies");
        Delete.Index("ix_shows_arr_instance_sonarr").OnTable("shows");
        Delete.Column("arr_instance_id").FromTable("movies");
        Delete.Column("arr_instance_id").FromTable("shows");
        Delete.Table("arr_instances");
    }
}
