using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crimo.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CreateAiSettingsTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "returned_to_ai_at",
                table: "conversation",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ai_settings",
                columns: table => new
                {
                    broker_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_settings", x => x.broker_id);
                    table.ForeignKey(
                        name: "fk_ai_settings_asp_net_users_broker_id",
                        column: x => x.broker_id,
                        principalTable: "broker",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_settings");

            migrationBuilder.DropColumn(
                name: "returned_to_ai_at",
                table: "conversation");
        }
    }
}
