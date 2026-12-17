using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardExchange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FeatureUsageAndStoreTips : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FeatureUsages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    Feature = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Count = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FeatureUsages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StoreTipsSent",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StoreId = table.Column<int>(type: "int", nullable: false),
                    TipKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoreTipsSent", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FeatureUsages_Day_Feature_UserId",
                table: "FeatureUsages",
                columns: new[] { "Day", "Feature", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FeatureUsages_Feature_Day",
                table: "FeatureUsages",
                columns: new[] { "Feature", "Day" });

            migrationBuilder.CreateIndex(
                name: "IX_StoreTipsSent_StoreId_SentAt",
                table: "StoreTipsSent",
                columns: new[] { "StoreId", "SentAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FeatureUsages");

            migrationBuilder.DropTable(
                name: "StoreTipsSent");
        }
    }
}
