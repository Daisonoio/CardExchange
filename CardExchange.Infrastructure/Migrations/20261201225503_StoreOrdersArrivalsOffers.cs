using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardExchange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StoreOrdersArrivalsOffers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ReceiverArrivedAt",
                table: "TradeMeetups",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SenderArrivedAt",
                table: "TradeMeetups",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TraderOffer",
                table: "Stores",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TraderOfferActive",
                table: "Stores",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "TraderOfferCodes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StoreId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    TradeMeetupId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    OfferText = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RedeemedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AmountEur = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TraderOfferCodes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TraderOfferCodes_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TraderOfferCodes_TradeMeetups_TradeMeetupId",
                        column: x => x.TradeMeetupId,
                        principalTable: "TradeMeetups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TraderOfferCodes_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TraderOfferCodes_StoreId_Code",
                table: "TraderOfferCodes",
                columns: new[] { "StoreId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TraderOfferCodes_StoreId_RedeemedAt",
                table: "TraderOfferCodes",
                columns: new[] { "StoreId", "RedeemedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TraderOfferCodes_TradeMeetupId_UserId",
                table: "TraderOfferCodes",
                columns: new[] { "TradeMeetupId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TraderOfferCodes_UserId",
                table: "TraderOfferCodes",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TraderOfferCodes");

            migrationBuilder.DropColumn(
                name: "ReceiverArrivedAt",
                table: "TradeMeetups");

            migrationBuilder.DropColumn(
                name: "SenderArrivedAt",
                table: "TradeMeetups");

            migrationBuilder.DropColumn(
                name: "TraderOffer",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "TraderOfferActive",
                table: "Stores");
        }
    }
}
