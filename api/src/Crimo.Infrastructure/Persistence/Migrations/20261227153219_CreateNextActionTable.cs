using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crimo.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CreateNextActionTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "next_action",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    due_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_by = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_next_action", x => x.id);
                    table.ForeignKey(
                        name: "fk_next_action_contact_contact_id",
                        column: x => x.contact_id,
                        principalTable: "contact",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_next_action_contact_id",
                table: "next_action",
                column: "contact_id");

            migrationBuilder.CreateIndex(
                name: "ix_next_action_status_due_at",
                table: "next_action",
                columns: new[] { "status", "due_at" });

            // Clientes cadastrados antes desta tabela também precisam de próxima ação (RN-002).
            migrationBuilder.Sql(
                """
                INSERT INTO next_action (id, contact_id, type, due_at, note, status, created_by, created_at)
                SELECT uuidv7(), id, 'BrokerTask',
                       ((now() AT TIME ZONE 'America/Fortaleza')::date + 1 + time '09:00') AT TIME ZONE 'America/Fortaleza',
                       'Acompanhar', 'Pending', 'System', now()
                FROM contact
                WHERE stage NOT IN ('Won', 'Lost');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "next_action");
        }
    }
}
