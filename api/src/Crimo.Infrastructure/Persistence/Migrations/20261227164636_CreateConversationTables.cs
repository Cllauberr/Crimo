using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crimo.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CreateConversationTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_message_at",
                table: "contact",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "whatsapp_user_id",
                table: "contact",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "whatsapp_phone_number_id",
                table: "broker",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "conversation",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    control = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    last_inbound_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_conversation", x => x.id);
                    table.ForeignKey(
                        name: "fk_conversation_contact_contact_id",
                        column: x => x.contact_id,
                        principalTable: "contact",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "message",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    body = table.Column<string>(type: "text", nullable: true),
                    external_id = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_message", x => x.id);
                    table.ForeignKey(
                        name: "fk_message_conversation_conversation_id",
                        column: x => x.conversation_id,
                        principalTable: "conversation",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_contact_broker_id_whatsapp_user_id",
                table: "contact",
                columns: new[] { "broker_id", "whatsapp_user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_broker_whatsapp_phone_number_id",
                table: "broker",
                column: "whatsapp_phone_number_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_conversation_contact_id",
                table: "conversation",
                column: "contact_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_message_conversation_id_sent_at",
                table: "message",
                columns: new[] { "conversation_id", "sent_at" });

            migrationBuilder.CreateIndex(
                name: "ix_message_external_id",
                table: "message",
                column: "external_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "message");

            migrationBuilder.DropTable(
                name: "conversation");

            migrationBuilder.DropIndex(
                name: "ix_contact_broker_id_whatsapp_user_id",
                table: "contact");

            migrationBuilder.DropIndex(
                name: "ix_broker_whatsapp_phone_number_id",
                table: "broker");

            migrationBuilder.DropColumn(
                name: "last_message_at",
                table: "contact");

            migrationBuilder.DropColumn(
                name: "whatsapp_user_id",
                table: "contact");

            migrationBuilder.DropColumn(
                name: "whatsapp_phone_number_id",
                table: "broker");
        }
    }
}
