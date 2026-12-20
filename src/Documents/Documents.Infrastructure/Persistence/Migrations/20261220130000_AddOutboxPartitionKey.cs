using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Documents.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOutboxPartitionKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PartitionKey",
                table: "outbox_messages",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "outbox_messages"
                SET "PartitionKey" = COALESCE(
                    "EnvelopeJson" -> 'payload' ->> 'documentId',
                    "EventId"::text)
                WHERE "PartitionKey" IS NULL;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "PartitionKey",
                table: "outbox_messages",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.DropIndex(
                name: "ix_outbox_messages_pending",
                table: "outbox_messages");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_pending_by_partition",
                table: "outbox_messages",
                columns: new[] { "PartitionKey", "CreatedAt", "EventId" },
                filter: "\"ProcessedAt\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_outbox_messages_pending_by_partition",
                table: "outbox_messages");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_pending",
                table: "outbox_messages",
                columns: new[] { "NextAttemptAt", "CreatedAt" },
                filter: "\"ProcessedAt\" IS NULL");

            migrationBuilder.DropColumn(
                name: "PartitionKey",
                table: "outbox_messages");
        }
    }
}
