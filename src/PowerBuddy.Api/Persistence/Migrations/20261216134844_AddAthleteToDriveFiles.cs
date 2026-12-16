using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PowerBuddy.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAthleteToDriveFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_drive_files_connection_id_google_file_id",
                table: "drive_files");

            migrationBuilder.AddColumn<Guid>(
                name: "athlete_id",
                table: "drive_files",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "ix_drive_files_athlete_id_is_active_source",
                table: "drive_files",
                columns: new[] { "athlete_id", "is_active_source" });

            migrationBuilder.CreateIndex(
                name: "ix_drive_files_connection_id_google_file_id_athlete_id",
                table: "drive_files",
                columns: new[] { "connection_id", "google_file_id", "athlete_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_drive_files_athlete_id_is_active_source",
                table: "drive_files");

            migrationBuilder.DropIndex(
                name: "ix_drive_files_connection_id_google_file_id_athlete_id",
                table: "drive_files");

            migrationBuilder.DropColumn(
                name: "athlete_id",
                table: "drive_files");

            migrationBuilder.CreateIndex(
                name: "ix_drive_files_connection_id_google_file_id",
                table: "drive_files",
                columns: new[] { "connection_id", "google_file_id" },
                unique: true);
        }
    }
}
