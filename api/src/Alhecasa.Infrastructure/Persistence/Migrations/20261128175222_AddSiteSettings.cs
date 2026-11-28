using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Alhecasa.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddSiteSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SiteSettings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CompanyName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                ContactEmail = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                PrivacyEmail = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                WhatsAppNumber = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: true),
                SupportHours = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                Address = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                FacebookUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                InstagramUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                XUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                YouTubeUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SiteSettings", x => x.Id);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SiteSettings");
    }
}
