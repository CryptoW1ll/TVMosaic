using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace usapi.Migrations
{
    /// <inheritdoc />
    public partial class AddChannelCategoryOverrides : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChannelCategoryOverrides",
                columns: table => new
                {
                    CategoryOverrideId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TvgId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsAutomatic = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChannelCategoryOverrides", x => x.CategoryOverrideId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChannelCategoryOverrides_TvgId",
                table: "ChannelCategoryOverrides",
                column: "TvgId",
                unique: true);

            migrationBuilder.Sql(@"
                INSERT INTO ChannelCategoryOverrides (TvgId, Category, IsAutomatic, CreatedAt, UpdatedAt)
                SELECT c.TvgId,
                       CASE
                           WHEN LOWER(c.Name) LIKE '%motorsport%'
                               OR LOWER(c.Name) LIKE '%motor sport%'
                               OR LOWER(c.Name) LIKE '%motogp%'
                               OR LOWER(c.Name) LIKE '%moto gp%'
                               OR LOWER(c.Name) LIKE '%formula 1%'
                               OR LOWER(c.Name) LIKE '%formula1%'
                               OR LOWER(c.Name) LIKE '%nascar%'
                               OR LOWER(c.Name) LIKE '%indycar%'
                               OR LOWER(c.Name) LIKE '%speedway%'
                               OR LOWER(c.Name) LIKE '%superbike%'
                               OR LOWER(c.Name) LIKE '%rally%'
                               OR LOWER(c.Name) LIKE '%racing%'
                               THEN 'Motorsport'
                           WHEN LOWER(c.Name) LIKE '%poker%'
                               OR LOWER(c.Name) LIKE '%cardplayer%'
                               THEN 'Poker'
                           WHEN LOWER(c.Name) LIKE '%animal%'
                               OR LOWER(c.Name) LIKE '%wildlife%'
                               OR LOWER(c.Name) LIKE '%wild life%'
                               OR LOWER(c.Name) LIKE '%animal planet%'
                               OR LOWER(c.Name) LIKE '%zoo%'
                               OR LOWER(c.Name) LIKE '%safari%'
                               OR LOWER(c.Name) LIKE '%nat geo wild%'
                               OR LOWER(c.Name) LIKE '%pet%'
                               THEN 'Animals'
                           WHEN LOWER(c.Name) LIKE '%true crime%'
                               OR LOWER(c.Name) LIKE '%criminal%'
                               OR LOWER(c.Name) LIKE '%forensic%'
                               OR LOWER(c.Name) LIKE '%investigation%'
                               OR LOWER(c.Name) LIKE '%murder%'
                               OR LOWER(c.Name) LIKE '%homicide%'
                               OR LOWER(c.Name) LIKE '%cold case%'
                               OR LOWER(c.Name) LIKE '% crime%'
                               THEN 'True Crime'
                           WHEN LOWER(c.Name) LIKE '%warfare%'
                               OR LOWER(c.Name) LIKE '%military%'
                               OR LOWER(c.Name) LIKE '%army%'
                               OR LOWER(c.Name) LIKE '%navy%'
                               OR LOWER(c.Name) LIKE '%air force%'
                               OR LOWER(c.Name) LIKE '%armed forces%'
                               OR LOWER(c.Name) LIKE '%defence%'
                               OR LOWER(c.Name) LIKE '%defense%'
                               OR LOWER(c.Name) LIKE '%weapons%'
                               OR LOWER(c.Name) LIKE '%combat%'
                               THEN 'Warfare'
                           WHEN LOWER(c.Name) LIKE '%gaming%'
                               OR LOWER(c.Name) LIKE '%gamer%'
                               OR LOWER(c.Name) LIKE '%esports%'
                               OR LOWER(c.Name) LIKE '%e-sports%'
                               OR LOWER(c.Name) LIKE '%video game%'
                               OR LOWER(c.Name) LIKE '%gameplay%'
                               OR LOWER(c.Name) LIKE '%twitch%'
                               THEN 'Gaming'
                           WHEN LOWER(c.Name) LIKE '%history%'
                               OR LOWER(c.Name) LIKE '%historical%'
                               OR LOWER(c.Name) LIKE '%ancient%'
                               OR LOWER(c.Name) LIKE '%heritage%'
                               OR LOWER(c.Name) LIKE '%civilisation%'
                               OR LOWER(c.Name) LIKE '%civilization%'
                               THEN 'History'
                           WHEN LOWER(c.Name) LIKE '%technology%'
                               OR LOWER(c.Name) LIKE '%tech %'
                               OR LOWER(c.Name) LIKE '%tech channel%'
                               OR LOWER(c.Name) LIKE '%gadget%'
                               OR LOWER(c.Name) LIKE '%digital%'
                               OR LOWER(c.Name) LIKE '%programming%'
                               THEN 'Technology'
                           WHEN LOWER(c.Name) LIKE '%health%'
                               OR LOWER(c.Name) LIKE '%medical%'
                               OR LOWER(c.Name) LIKE '%medicine%'
                               OR LOWER(c.Name) LIKE '%fitness%'
                               OR LOWER(c.Name) LIKE '%wellness%'
                               OR LOWER(c.Name) LIKE '%hospital%'
                               THEN 'Health & Fitness'
                           WHEN LOWER(c.Name) LIKE '% news%'
                               OR LOWER(c.Name) LIKE 'news%'
                               OR LOWER(c.Name) LIKE '%noticias%'
                               OR LOWER(c.Name) LIKE '%notizie%'
                               OR LOWER(c.Name) LIKE '%nachrichten%'
                               OR LOWER(c.Name) LIKE '%actualidad%'
                               OR LOWER(c.Name) LIKE '%actualite%'
                               OR LOWER(c.Name) LIKE '%newshour%'
                               OR LOWER(c.Name) LIKE '%newsroom%'
                               OR LOWER(c.Name) LIKE '%telejournal%'
                               THEN 'News'
                       END,
                       CAST(1 AS bit), SYSUTCDATETIME(), SYSUTCDATETIME()
                FROM Channels c
                WHERE NOT EXISTS (
                    SELECT 1 FROM ChannelCategoryOverrides o WHERE o.TvgId = c.TvgId
                )
                  AND c.Category <> 'Weather'
                  AND c.Category <> 'Music'
                  AND (
                       LOWER(c.Name) LIKE '%motorsport%'
                    OR LOWER(c.Name) LIKE '%motor sport%'
                    OR LOWER(c.Name) LIKE '%motogp%'
                    OR LOWER(c.Name) LIKE '%moto gp%'
                    OR LOWER(c.Name) LIKE '%formula 1%'
                    OR LOWER(c.Name) LIKE '%formula1%'
                    OR LOWER(c.Name) LIKE '%nascar%'
                    OR LOWER(c.Name) LIKE '%indycar%'
                    OR LOWER(c.Name) LIKE '%speedway%'
                    OR LOWER(c.Name) LIKE '%superbike%'
                    OR LOWER(c.Name) LIKE '%rally%'
                    OR LOWER(c.Name) LIKE '%racing%'
                    OR LOWER(c.Name) LIKE '%poker%'
                    OR LOWER(c.Name) LIKE '%cardplayer%'
                    OR LOWER(c.Name) LIKE '%animal%'
                    OR LOWER(c.Name) LIKE '%wildlife%'
                    OR LOWER(c.Name) LIKE '%wild life%'
                    OR LOWER(c.Name) LIKE '%animal planet%'
                    OR LOWER(c.Name) LIKE '%zoo%'
                    OR LOWER(c.Name) LIKE '%safari%'
                    OR LOWER(c.Name) LIKE '%nat geo wild%'
                    OR LOWER(c.Name) LIKE '%pet%'
                    OR LOWER(c.Name) LIKE '%true crime%'
                    OR LOWER(c.Name) LIKE '%criminal%'
                    OR LOWER(c.Name) LIKE '%forensic%'
                    OR LOWER(c.Name) LIKE '%investigation%'
                    OR LOWER(c.Name) LIKE '%murder%'
                    OR LOWER(c.Name) LIKE '%homicide%'
                    OR LOWER(c.Name) LIKE '%cold case%'
                    OR LOWER(c.Name) LIKE '% crime%'
                    OR LOWER(c.Name) LIKE '%warfare%'
                    OR LOWER(c.Name) LIKE '%military%'
                    OR LOWER(c.Name) LIKE '%army%'
                    OR LOWER(c.Name) LIKE '%navy%'
                    OR LOWER(c.Name) LIKE '%air force%'
                    OR LOWER(c.Name) LIKE '%armed forces%'
                    OR LOWER(c.Name) LIKE '%defence%'
                    OR LOWER(c.Name) LIKE '%defense%'
                    OR LOWER(c.Name) LIKE '%weapons%'
                    OR LOWER(c.Name) LIKE '%combat%'
                    OR LOWER(c.Name) LIKE '%gaming%'
                    OR LOWER(c.Name) LIKE '%gamer%'
                    OR LOWER(c.Name) LIKE '%esports%'
                    OR LOWER(c.Name) LIKE '%e-sports%'
                    OR LOWER(c.Name) LIKE '%video game%'
                    OR LOWER(c.Name) LIKE '%gameplay%'
                    OR LOWER(c.Name) LIKE '%twitch%'
                    OR LOWER(c.Name) LIKE '%history%'
                    OR LOWER(c.Name) LIKE '%historical%'
                    OR LOWER(c.Name) LIKE '%ancient%'
                    OR LOWER(c.Name) LIKE '%heritage%'
                    OR LOWER(c.Name) LIKE '%civilisation%'
                    OR LOWER(c.Name) LIKE '%civilization%'
                    OR LOWER(c.Name) LIKE '%technology%'
                    OR LOWER(c.Name) LIKE '%tech %'
                    OR LOWER(c.Name) LIKE '%tech channel%'
                    OR LOWER(c.Name) LIKE '%gadget%'
                    OR LOWER(c.Name) LIKE '%digital%'
                    OR LOWER(c.Name) LIKE '%programming%'
                    OR LOWER(c.Name) LIKE '%health%'
                    OR LOWER(c.Name) LIKE '%medical%'
                    OR LOWER(c.Name) LIKE '%medicine%'
                    OR LOWER(c.Name) LIKE '%fitness%'
                    OR LOWER(c.Name) LIKE '%wellness%'
                    OR LOWER(c.Name) LIKE '%hospital%'
                    OR LOWER(c.Name) LIKE '% news%'
                    OR LOWER(c.Name) LIKE 'news%'
                    OR LOWER(c.Name) LIKE '%noticias%'
                    OR LOWER(c.Name) LIKE '%notizie%'
                    OR LOWER(c.Name) LIKE '%nachrichten%'
                    OR LOWER(c.Name) LIKE '%actualidad%'
                    OR LOWER(c.Name) LIKE '%actualite%'
                    OR LOWER(c.Name) LIKE '%newshour%'
                    OR LOWER(c.Name) LIKE '%newsroom%'
                    OR LOWER(c.Name) LIKE '%telejournal%'
                  );
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChannelCategoryOverrides");
        }
    }
}
