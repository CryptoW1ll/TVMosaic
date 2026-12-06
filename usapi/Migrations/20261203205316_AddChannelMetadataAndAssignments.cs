using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace usapi.Migrations
{
    /// <inheritdoc />
    public partial class AddChannelMetadataAndAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChannelCategoryAssignments",
                columns: table => new
                {
                    ChannelCategoryAssignmentId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TvgId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IsAutomatic = table.Column<bool>(type: "bit", nullable: false),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChannelCategoryAssignments", x => x.ChannelCategoryAssignmentId);
                });

            migrationBuilder.CreateTable(
                name: "ChannelMetadata",
                columns: table => new
                {
                    TvgId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Country = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Network = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Website = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    AltNamesJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChannelMetadata", x => x.TvgId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChannelCategoryAssignments_TvgId",
                table: "ChannelCategoryAssignments",
                column: "TvgId");

            migrationBuilder.CreateIndex(
                name: "IX_ChannelCategoryAssignments_TvgId_Category",
                table: "ChannelCategoryAssignments",
                columns: new[] { "TvgId", "Category" },
                unique: true);

            migrationBuilder.Sql(@"
                INSERT INTO ChannelCategoryAssignments
                    (TvgId, Category, Source, IsAutomatic, IsPrimary, CreatedAt, UpdatedAt)
                SELECT
                    TvgId,
                    Category,
                    CASE WHEN IsAutomatic = 1 THEN 'LegacyAutomatic' ELSE 'Manual' END,
                    IsAutomatic,
                    1,
                    CreatedAt,
                    UpdatedAt
                FROM ChannelCategoryOverrides;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChannelCategoryAssignments");

            migrationBuilder.DropTable(
                name: "ChannelMetadata");
        }
    }
}
