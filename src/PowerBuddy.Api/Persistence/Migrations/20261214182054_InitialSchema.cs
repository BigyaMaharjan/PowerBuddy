using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PowerBuddy.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    event_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    details_json = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_events", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "google_drive_connections",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    google_subject_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    encrypted_refresh_token = table.Column<string>(type: "text", nullable: false),
                    granted_scopes = table.Column<string>(type: "text", nullable: false),
                    connected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_validated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_google_drive_connections", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "programs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coach_id = table.Column<Guid>(type: "uuid", nullable: false),
                    active_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_programs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "sync_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    drive_file_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trigger_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    detected_drive_version = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    error_message = table.Column<string>(type: "text", nullable: true),
                    retry_count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sync_runs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "drive_files",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    connection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    google_file_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    file_name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    mime_type = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    drive_modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    drive_version = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    is_active_source = table.Column<bool>(type: "boolean", nullable: false),
                    last_synced_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_drive_files", x => x.id);
                    table.ForeignKey(
                        name: "fk_drive_files_google_drive_connections_connection_id",
                        column: x => x.connection_id,
                        principalTable: "google_drive_connections",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "workbook_imports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sync_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    program_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    parser_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    worksheet_count = table.Column<int>(type: "integer", nullable: false),
                    recognized_sheet_count = table.Column<int>(type: "integer", nullable: false),
                    imported_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_workbook_imports", x => x.id);
                    table.ForeignKey(
                        name: "fk_workbook_imports_sync_runs_sync_run_id",
                        column: x => x.sync_run_id,
                        principalTable: "sync_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "program_versions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    program_id = table.Column<Guid>(type: "uuid", nullable: false),
                    drive_file_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    source_drive_version = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    source_modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    content_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    import_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    imported_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    activated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    import_summary_json = table.Column<string>(type: "jsonb", nullable: true),
                    sheet_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_program_versions", x => x.id);
                    table.ForeignKey(
                        name: "fk_program_versions_drive_files_drive_file_id",
                        column: x => x.drive_file_id,
                        principalTable: "drive_files",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_program_versions_programs_program_id",
                        column: x => x.program_id,
                        principalTable: "programs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "import_warnings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    workbook_import_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sheet_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    cell_reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    severity = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    message = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_import_warnings", x => x.id);
                    table.ForeignKey(
                        name: "fk_import_warnings_workbook_imports_workbook_import_id",
                        column: x => x.workbook_import_id,
                        principalTable: "workbook_imports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "training_weeks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    program_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    week_number = table.Column<int>(type: "integer", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_training_weeks", x => x.id);
                    table.ForeignKey(
                        name: "fk_training_weeks_program_versions_program_version_id",
                        column: x => x.program_version_id,
                        principalTable: "program_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "training_days",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    training_week_id = table.Column<Guid>(type: "uuid", nullable: false),
                    day_number = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    scheduled_date = table.Column<DateOnly>(type: "date", nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    source_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_training_days", x => x.id);
                    table.ForeignKey(
                        name: "fk_training_days_training_weeks_training_week_id",
                        column: x => x.training_week_id,
                        principalTable: "training_weeks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "prescribed_exercises",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    training_day_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exercise_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    variation = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    tempo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    rest = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    source_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prescribed_exercises", x => x.id);
                    table.ForeignKey(
                        name: "fk_prescribed_exercises_training_days_training_day_id",
                        column: x => x.training_day_id,
                        principalTable: "training_days",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "workout_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    training_day_id = table.Column<Guid>(type: "uuid", nullable: false),
                    program_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_date = table.Column<DateOnly>(type: "date", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    session_notes = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_workout_sessions", x => x.id);
                    table.ForeignKey(
                        name: "fk_workout_sessions_program_versions_program_version_id",
                        column: x => x.program_version_id,
                        principalTable: "program_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_workout_sessions_training_days_training_day_id",
                        column: x => x.training_day_id,
                        principalTable: "training_days",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "prescribed_sets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    prescribed_exercise_id = table.Column<Guid>(type: "uuid", nullable: false),
                    set_number = table.Column<int>(type: "integer", nullable: false),
                    target_reps_min = table.Column<int>(type: "integer", nullable: true),
                    target_reps_max = table.Column<int>(type: "integer", nullable: true),
                    target_weight_kg = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: true),
                    target_effort = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                    effort_scale = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    raw_intensity = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    source_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prescribed_sets", x => x.id);
                    table.ForeignKey(
                        name: "fk_prescribed_sets_prescribed_exercises_prescribed_exercise_id",
                        column: x => x.prescribed_exercise_id,
                        principalTable: "prescribed_exercises",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "performed_exercises",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    workout_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    prescribed_exercise_id = table.Column<Guid>(type: "uuid", nullable: true),
                    exercise_name_snapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    notes = table.Column<string>(type: "text", nullable: true),
                    video_url = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_performed_exercises", x => x.id);
                    table.ForeignKey(
                        name: "fk_performed_exercises_prescribed_exercises_prescribed_exercis",
                        column: x => x.prescribed_exercise_id,
                        principalTable: "prescribed_exercises",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_performed_exercises_workout_sessions_workout_session_id",
                        column: x => x.workout_session_id,
                        principalTable: "workout_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "performed_sets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    performed_exercise_id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_record_id = table.Column<Guid>(type: "uuid", nullable: false),
                    set_number = table.Column<int>(type: "integer", nullable: false),
                    actual_reps = table.Column<int>(type: "integer", nullable: true),
                    actual_weight_kg = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: true),
                    actual_effort = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                    effort_scale = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    completed = table.Column<bool>(type: "boolean", nullable: false),
                    notes = table.Column<string>(type: "text", nullable: true),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_performed_sets", x => x.id);
                    table.ForeignKey(
                        name: "fk_performed_sets_performed_exercises_performed_exercise_id",
                        column: x => x.performed_exercise_id,
                        principalTable: "performed_exercises",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_events_occurred_at",
                table: "audit_events",
                column: "occurred_at");

            migrationBuilder.CreateIndex(
                name: "ix_drive_files_connection_id_google_file_id",
                table: "drive_files",
                columns: new[] { "connection_id", "google_file_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_import_warnings_workbook_import_id",
                table: "import_warnings",
                column: "workbook_import_id");

            migrationBuilder.CreateIndex(
                name: "ix_performed_exercises_prescribed_exercise_id",
                table: "performed_exercises",
                column: "prescribed_exercise_id");

            migrationBuilder.CreateIndex(
                name: "ix_performed_exercises_workout_session_id",
                table: "performed_exercises",
                column: "workout_session_id");

            migrationBuilder.CreateIndex(
                name: "ix_performed_sets_athlete_id_client_record_id",
                table: "performed_sets",
                columns: new[] { "athlete_id", "client_record_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_performed_sets_athlete_id_recorded_at",
                table: "performed_sets",
                columns: new[] { "athlete_id", "recorded_at" });

            migrationBuilder.CreateIndex(
                name: "ix_performed_sets_performed_exercise_id",
                table: "performed_sets",
                column: "performed_exercise_id");

            migrationBuilder.CreateIndex(
                name: "ix_prescribed_exercises_training_day_id",
                table: "prescribed_exercises",
                column: "training_day_id");

            migrationBuilder.CreateIndex(
                name: "ix_prescribed_sets_prescribed_exercise_id_set_number",
                table: "prescribed_sets",
                columns: new[] { "prescribed_exercise_id", "set_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_program_versions_drive_file_id",
                table: "program_versions",
                column: "drive_file_id");

            migrationBuilder.CreateIndex(
                name: "ix_program_versions_program_id_content_hash",
                table: "program_versions",
                columns: new[] { "program_id", "content_hash" });

            migrationBuilder.CreateIndex(
                name: "ix_program_versions_program_id_version_number",
                table: "program_versions",
                columns: new[] { "program_id", "version_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_programs_athlete_id_name",
                table: "programs",
                columns: new[] { "athlete_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sync_runs_drive_file_id_started_at",
                table: "sync_runs",
                columns: new[] { "drive_file_id", "started_at" });

            migrationBuilder.CreateIndex(
                name: "ix_training_days_training_week_id_day_number",
                table: "training_days",
                columns: new[] { "training_week_id", "day_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_training_weeks_program_version_id_week_number",
                table: "training_weeks",
                columns: new[] { "program_version_id", "week_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_workbook_imports_sync_run_id",
                table: "workbook_imports",
                column: "sync_run_id");

            migrationBuilder.CreateIndex(
                name: "ix_workout_sessions_athlete_id_session_date",
                table: "workout_sessions",
                columns: new[] { "athlete_id", "session_date" });

            migrationBuilder.CreateIndex(
                name: "ix_workout_sessions_program_version_id",
                table: "workout_sessions",
                column: "program_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_workout_sessions_training_day_id",
                table: "workout_sessions",
                column: "training_day_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_events");

            migrationBuilder.DropTable(
                name: "import_warnings");

            migrationBuilder.DropTable(
                name: "performed_sets");

            migrationBuilder.DropTable(
                name: "prescribed_sets");

            migrationBuilder.DropTable(
                name: "workbook_imports");

            migrationBuilder.DropTable(
                name: "performed_exercises");

            migrationBuilder.DropTable(
                name: "sync_runs");

            migrationBuilder.DropTable(
                name: "prescribed_exercises");

            migrationBuilder.DropTable(
                name: "workout_sessions");

            migrationBuilder.DropTable(
                name: "training_days");

            migrationBuilder.DropTable(
                name: "training_weeks");

            migrationBuilder.DropTable(
                name: "program_versions");

            migrationBuilder.DropTable(
                name: "drive_files");

            migrationBuilder.DropTable(
                name: "programs");

            migrationBuilder.DropTable(
                name: "google_drive_connections");
        }
    }
}
