using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Alhecasa.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddAdvertisements : Migration
{
    private static readonly string[] AdvertisementVisibilityKey = ["IsDeleted", "IsActive", "SortOrder"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Advertisements",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Text = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                ButtonLabel = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                TargetUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                Placements = table.Column<int>(type: "int", nullable: false),
                SortOrder = table.Column<int>(type: "int", nullable: false),
                StartsOn = table.Column<DateOnly>(type: "date", nullable: true),
                EndsOn = table.Column<DateOnly>(type: "date", nullable: true),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                ImageStorageKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                ImageContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                ViewCount = table.Column<long>(type: "bigint", nullable: false),
                ClickCount = table.Column<long>(type: "bigint", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Advertisements", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Advertisements_IsDeleted_IsActive_SortOrder",
            table: "Advertisements",
            columns: AdvertisementVisibilityKey);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Advertisements");
    }
}
