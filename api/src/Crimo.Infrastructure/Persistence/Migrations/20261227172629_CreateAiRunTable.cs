using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crimo.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CreateAiRunTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ai_run_id",
                table: "message",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ai_run",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    used_sources = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    duration_ms = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_run", x => x.id);
                    table.ForeignKey(
                        name: "fk_ai_run_conversations_conversation_id",
                        column: x => x.conversation_id,
                        principalTable: "conversation",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_message_ai_run_id",
                table: "message",
                column: "ai_run_id");

            migrationBuilder.CreateIndex(
                name: "ix_ai_run_conversation_id",
                table: "ai_run",
                column: "conversation_id");

            migrationBuilder.CreateIndex(
                name: "ix_ai_run_created_at",
                table: "ai_run",
                column: "created_at");

            migrationBuilder.AddForeignKey(
                name: "fk_message_ai_run_ai_run_id",
                table: "message",
                column: "ai_run_id",
                principalTable: "ai_run",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_message_ai_run_ai_run_id",
                table: "message");

            migrationBuilder.DropTable(
                name: "ai_run");

            migrationBuilder.DropIndex(
                name: "ix_message_ai_run_id",
                table: "message");

            migrationBuilder.DropColumn(
                name: "ai_run_id",
                table: "message");
        }
    }
}
