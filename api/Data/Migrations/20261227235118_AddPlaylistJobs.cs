using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace BunnyYTList.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPlaylistJobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The app now asks Google for permission to manage playlists: earlier logins do not have it.
            migrationBuilder.Sql("""UPDATE "Users" SET "NeedsReconnect" = TRUE""");

            migrationBuilder.CreateTable(
                name: "PlaylistJobs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Privacy = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    YouTubePlaylistId = table.Column<string>(type: "text", nullable: true),
                    ReplacesPlaylistId = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "text", nullable: false),
                    Error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlaylistJobs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlaylistJobs_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlaylistJobItem",
                columns: table => new
                {
                    JobId = table.Column<int>(type: "integer", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    VideoId = table.Column<string>(type: "text", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    Error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlaylistJobItem", x => new { x.JobId, x.Position });
                    table.ForeignKey(
                        name: "FK_PlaylistJobItem_PlaylistJobs_JobId",
                        column: x => x.JobId,
                        principalTable: "PlaylistJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlaylistJobs_UserId",
                table: "PlaylistJobs",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlaylistJobItem");

            migrationBuilder.DropTable(
                name: "PlaylistJobs");
        }
    }
}
