using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardExchange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StoreShowcase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SellerShowcases_UserId",
                table: "SellerShowcases");

            migrationBuilder.AlterColumn<string>(
                name: "FeaturedCardIds",
                table: "SellerShowcases",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StoreId",
                table: "SellerShowcases",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "FromShowcase",
                table: "Reservations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ShowcaseDailyStats",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ShowcaseId = table.Column<int>(type: "int", nullable: false),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    Views = table.Column<int>(type: "int", nullable: false),
                    ReserveClicks = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShowcaseDailyStats", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SellerShowcases_StoreId",
                table: "SellerShowcases",
                column: "StoreId",
                unique: true,
                filter: "[StoreId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SellerShowcases_UserId",
                table: "SellerShowcases",
                column: "UserId",
                unique: true,
                filter: "[StoreId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ShowcaseDailyStats_ShowcaseId_Day",
                table: "ShowcaseDailyStats",
                columns: new[] { "ShowcaseId", "Day" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_SellerShowcases_Stores_StoreId",
                table: "SellerShowcases",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SellerShowcases_Stores_StoreId",
                table: "SellerShowcases");

            migrationBuilder.DropTable(
                name: "ShowcaseDailyStats");

            migrationBuilder.DropIndex(
                name: "IX_SellerShowcases_StoreId",
                table: "SellerShowcases");

            migrationBuilder.DropIndex(
                name: "IX_SellerShowcases_UserId",
                table: "SellerShowcases");

            migrationBuilder.DropColumn(
                name: "StoreId",
                table: "SellerShowcases");

            migrationBuilder.DropColumn(
                name: "FromShowcase",
                table: "Reservations");

            migrationBuilder.AlterColumn<string>(
                name: "FeaturedCardIds",
                table: "SellerShowcases",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(400)",
                oldMaxLength: 400,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SellerShowcases_UserId",
                table: "SellerShowcases",
                column: "UserId",
                unique: true);
        }
    }
}
