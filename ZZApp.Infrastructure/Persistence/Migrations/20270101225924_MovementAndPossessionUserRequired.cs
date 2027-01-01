using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZZApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MovementAndPossessionUserRequired : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Rows without an owner are legacy and should no longer exist. If any is left, stop here with a clear
            // message instead of assigning them to somebody or deleting them.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [movements] WHERE [UserId] IS NULL) OR EXISTS (SELECT 1 FROM [possessions] WHERE [UserId] IS NULL)
                    THROW 50000, 'There are movements or possessions without a user. Assign or delete them before applying this migration.', 1;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_movements_AspNetUsers_UserId",
                table: "movements");

            migrationBuilder.DropForeignKey(
                name: "FK_possessions_AspNetUsers_UserId",
                table: "possessions");

            migrationBuilder.AlterColumn<Guid>(
                name: "UserId",
                table: "possessions",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "UserId",
                table: "movements",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_movements_AspNetUsers_UserId",
                table: "movements",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_possessions_AspNetUsers_UserId",
                table: "possessions",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_movements_AspNetUsers_UserId",
                table: "movements");

            migrationBuilder.DropForeignKey(
                name: "FK_possessions_AspNetUsers_UserId",
                table: "possessions");

            migrationBuilder.AlterColumn<Guid>(
                name: "UserId",
                table: "possessions",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<Guid>(
                name: "UserId",
                table: "movements",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AddForeignKey(
                name: "FK_movements_AspNetUsers_UserId",
                table: "movements",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_possessions_AspNetUsers_UserId",
                table: "possessions",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");
        }
    }
}
