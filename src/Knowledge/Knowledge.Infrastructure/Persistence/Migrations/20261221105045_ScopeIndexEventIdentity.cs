using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Knowledge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ScopeIndexEventIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_processed_events_DocumentId_Partition_Offset",
                table: "processed_events");

            migrationBuilder.AddColumn<bool>(
                name: "IsDeletion",
                table: "processed_events",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SourceEpoch",
                table: "processed_events",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "Topic",
                table: "processed_events",
                type: "text",
                nullable: false,
                defaultValue: "homedocs.documents.lifecycle.v1");

            migrationBuilder.AddColumn<int>(
                name: "EndParagraphNumber",
                table: "document_chunks",
                type: "integer",
                nullable: true);

            // A legacy successful upload had at least one chunk; an empty index was a deletion.
            migrationBuilder.Sql("""
                UPDATE "processed_events" AS event
                SET "IsDeletion" = TRUE
                WHERE NOT EXISTS (
                    SELECT 1 FROM "document_chunks" AS chunk WHERE chunk."DocumentId" = event."DocumentId"
                );
                """);

            migrationBuilder.CreateIndex(
                name: "IX_processed_events_DocumentId_Topic_SourceEpoch_Partition_Off~",
                table: "processed_events",
                columns: new[] { "DocumentId", "Topic", "SourceEpoch", "Partition", "Offset" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_processed_events_DocumentId_Topic_SourceEpoch_Partition_Off~",
                table: "processed_events");

            migrationBuilder.DropColumn(
                name: "IsDeletion",
                table: "processed_events");

            migrationBuilder.DropColumn(
                name: "SourceEpoch",
                table: "processed_events");

            migrationBuilder.DropColumn(
                name: "Topic",
                table: "processed_events");

            migrationBuilder.DropColumn(
                name: "EndParagraphNumber",
                table: "document_chunks");

            migrationBuilder.CreateIndex(
                name: "IX_processed_events_DocumentId_Partition_Offset",
                table: "processed_events",
                columns: new[] { "DocumentId", "Partition", "Offset" });
        }
    }
}
