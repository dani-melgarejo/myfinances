using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZZApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompactColumnTypes : Migration
    {
        // Pasa a tinyint la clave de currencies (y las columnas que la referencian) y movements.Operation/Type,
        // y a date las fechas de possessions, stocks_data y movements.
        // Escrita a mano: la versión generada borraba y reinsertaba las monedas (anulando las referencias)
        // y no quitaba la clave primaria ni las foráneas, que impiden cambiar el tipo de la columna.
        // Las filas de currencies y sus Id se conservan.

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_assets_currencies_currency_id", table: "assets");
            migrationBuilder.DropForeignKey(name: "FK_movements_currencies_currency_id", table: "movements");
            migrationBuilder.DropForeignKey(name: "FK_possessions_currencies_currency_id", table: "possessions");
            migrationBuilder.DropForeignKey(name: "FK_stocks_data_currencies_currency_id", table: "stocks_data");
            migrationBuilder.DropForeignKey(name: "FK_currency_exchange_rates_currencies_from_currency_id", table: "currency_exchange_rates");
            migrationBuilder.DropForeignKey(name: "FK_currency_exchange_rates_currencies_to_currency_id", table: "currency_exchange_rates");
            migrationBuilder.DropPrimaryKey(name: "PK_currencies", table: "currencies");

            migrationBuilder.AlterColumn<byte>(
                name: "Id",
                table: "currencies",
                type: "tinyint",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int")
                .Annotation("SqlServer:Identity", "1, 1")
                .OldAnnotation("SqlServer:Identity", "1, 1");

            migrationBuilder.AlterColumn<byte>(
                name: "currency_id",
                table: "assets",
                type: "tinyint",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<byte>(
                name: "currency_id",
                table: "movements",
                type: "tinyint",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<byte>(
                name: "currency_id",
                table: "possessions",
                type: "tinyint",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<byte>(
                name: "currency_id",
                table: "stocks_data",
                type: "tinyint",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<byte>(
                name: "from_currency_id",
                table: "currency_exchange_rates",
                type: "tinyint",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<byte>(
                name: "to_currency_id",
                table: "currency_exchange_rates",
                type: "tinyint",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddPrimaryKey(name: "PK_currencies", table: "currencies", column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_assets_currencies_currency_id",
                table: "assets",
                column: "currency_id",
                principalTable: "currencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_movements_currencies_currency_id",
                table: "movements",
                column: "currency_id",
                principalTable: "currencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_possessions_currencies_currency_id",
                table: "possessions",
                column: "currency_id",
                principalTable: "currencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_stocks_data_currencies_currency_id",
                table: "stocks_data",
                column: "currency_id",
                principalTable: "currencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_currency_exchange_rates_currencies_from_currency_id",
                table: "currency_exchange_rates",
                column: "from_currency_id",
                principalTable: "currencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_currency_exchange_rates_currencies_to_currency_id",
                table: "currency_exchange_rates",
                column: "to_currency_id",
                principalTable: "currencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AlterColumn<DateTime>(
                name: "Date",
                table: "possessions",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.AlterColumn<DateTime>(
                name: "Date",
                table: "stocks_data",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.AlterColumn<DateTime>(
                name: "Date",
                table: "movements",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.AlterColumn<byte>(
                name: "Operation",
                table: "movements",
                type: "tinyint",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<byte>(
                name: "Type",
                table: "movements",
                type: "tinyint",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_assets_currencies_currency_id", table: "assets");
            migrationBuilder.DropForeignKey(name: "FK_movements_currencies_currency_id", table: "movements");
            migrationBuilder.DropForeignKey(name: "FK_possessions_currencies_currency_id", table: "possessions");
            migrationBuilder.DropForeignKey(name: "FK_stocks_data_currencies_currency_id", table: "stocks_data");
            migrationBuilder.DropForeignKey(name: "FK_currency_exchange_rates_currencies_from_currency_id", table: "currency_exchange_rates");
            migrationBuilder.DropForeignKey(name: "FK_currency_exchange_rates_currencies_to_currency_id", table: "currency_exchange_rates");
            migrationBuilder.DropPrimaryKey(name: "PK_currencies", table: "currencies");

            migrationBuilder.AlterColumn<int>(
                name: "Id",
                table: "currencies",
                type: "int",
                nullable: false,
                oldClrType: typeof(byte),
                oldType: "tinyint")
                .Annotation("SqlServer:Identity", "1, 1")
                .OldAnnotation("SqlServer:Identity", "1, 1");

            migrationBuilder.AlterColumn<int>(
                name: "currency_id",
                table: "assets",
                type: "int",
                nullable: true,
                oldClrType: typeof(byte),
                oldType: "tinyint",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "currency_id",
                table: "movements",
                type: "int",
                nullable: true,
                oldClrType: typeof(byte),
                oldType: "tinyint",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "currency_id",
                table: "possessions",
                type: "int",
                nullable: true,
                oldClrType: typeof(byte),
                oldType: "tinyint",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "currency_id",
                table: "stocks_data",
                type: "int",
                nullable: true,
                oldClrType: typeof(byte),
                oldType: "tinyint",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "from_currency_id",
                table: "currency_exchange_rates",
                type: "int",
                nullable: false,
                oldClrType: typeof(byte),
                oldType: "tinyint");

            migrationBuilder.AlterColumn<int>(
                name: "to_currency_id",
                table: "currency_exchange_rates",
                type: "int",
                nullable: false,
                oldClrType: typeof(byte),
                oldType: "tinyint");

            migrationBuilder.AddPrimaryKey(name: "PK_currencies", table: "currencies", column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_assets_currencies_currency_id",
                table: "assets",
                column: "currency_id",
                principalTable: "currencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_movements_currencies_currency_id",
                table: "movements",
                column: "currency_id",
                principalTable: "currencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_possessions_currencies_currency_id",
                table: "possessions",
                column: "currency_id",
                principalTable: "currencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_stocks_data_currencies_currency_id",
                table: "stocks_data",
                column: "currency_id",
                principalTable: "currencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_currency_exchange_rates_currencies_from_currency_id",
                table: "currency_exchange_rates",
                column: "from_currency_id",
                principalTable: "currencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_currency_exchange_rates_currencies_to_currency_id",
                table: "currency_exchange_rates",
                column: "to_currency_id",
                principalTable: "currencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AlterColumn<DateTime>(
                name: "Date",
                table: "possessions",
                type: "datetime2",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "date");

            migrationBuilder.AlterColumn<DateTime>(
                name: "Date",
                table: "stocks_data",
                type: "datetime2",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "date");

            migrationBuilder.AlterColumn<DateTime>(
                name: "Date",
                table: "movements",
                type: "datetime2",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "date");

            migrationBuilder.AlterColumn<int>(
                name: "Operation",
                table: "movements",
                type: "int",
                nullable: false,
                oldClrType: typeof(byte),
                oldType: "tinyint");

            migrationBuilder.AlterColumn<int>(
                name: "Type",
                table: "movements",
                type: "int",
                nullable: false,
                oldClrType: typeof(byte),
                oldType: "tinyint");
        }
    }
}
