using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crimo.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CreateReactivationBatchTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reactivation_batch",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    broker_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    interrupted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reactivation_batch", x => x.id);
                    table.ForeignKey(
                        name: "fk_reactivation_batch_broker_broker_id",
                        column: x => x.broker_id,
                        principalTable: "broker",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reactivation_item",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    message_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reactivation_item", x => x.id);
                    table.ForeignKey(
                        name: "fk_reactivation_item_contact_contact_id",
                        column: x => x.contact_id,
                        principalTable: "contact",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_reactivation_item_message_message_id",
                        column: x => x.message_id,
                        principalTable: "message",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_reactivation_item_reactivation_batch_batch_id",
                        column: x => x.batch_id,
                        principalTable: "reactivation_batch",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_reactivation_batch_broker_id_created_at",
                table: "reactivation_batch",
                columns: new[] { "broker_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_reactivation_item_batch_id_contact_id",
                table: "reactivation_item",
                columns: new[] { "batch_id", "contact_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_reactivation_item_contact_id",
                table: "reactivation_item",
                column: "contact_id");

            migrationBuilder.CreateIndex(
                name: "ix_reactivation_item_message_id",
                table: "reactivation_item",
                column: "message_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reactivation_item");

            migrationBuilder.DropTable(
                name: "reactivation_batch");
        }
    }
}
