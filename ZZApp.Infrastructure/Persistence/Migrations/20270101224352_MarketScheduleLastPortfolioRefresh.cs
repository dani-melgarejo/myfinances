using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZZApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MarketScheduleLastPortfolioRefresh : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastPortfolioRefreshDate",
                table: "market_schedule",
                type: "date",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "market_schedule",
                keyColumn: "Id",
                keyValue: 1,
                column: "LastPortfolioRefreshDate",
                value: null);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastPortfolioRefreshDate",
                table: "market_schedule");
        }
    }
}
