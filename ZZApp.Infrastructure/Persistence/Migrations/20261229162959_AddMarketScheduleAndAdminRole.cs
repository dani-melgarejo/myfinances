using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZZApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMarketScheduleAndAdminRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "market_schedule",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OpenTimeUtc = table.Column<TimeSpan>(type: "time(0)", nullable: false),
                    CloseTimeUtc = table.Column<TimeSpan>(type: "time(0)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_market_schedule", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "AspNetRoles",
                columns: new[] { "Id", "ConcurrencyStamp", "Name", "NormalizedName" },
                values: new object[] { "7d3c1f0a-5b0e-4c57-9a52-2f6f0b8f4a11", "c1a9e6d2-3f47-4b8e-8d15-6e0a9b7c2d34", "ADMIN", "ADMIN" });

            migrationBuilder.InsertData(
                table: "market_schedule",
                columns: new[] { "Id", "CloseTimeUtc", "OpenTimeUtc", "UpdatedAt" },
                values: new object[] { 1, new TimeSpan(0, 20, 0, 0, 0), new TimeSpan(0, 13, 30, 0, 0), null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "market_schedule");

            migrationBuilder.DeleteData(
                table: "AspNetRoles",
                keyColumn: "Id",
                keyValue: "7d3c1f0a-5b0e-4c57-9a52-2f6f0b8f4a11");
        }
    }
}
