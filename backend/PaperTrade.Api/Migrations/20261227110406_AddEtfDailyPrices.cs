using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PaperTrade.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddEtfDailyPrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "papertrade_etf_daily_prices",
                columns: table => new
                {
                    etf_id = table.Column<int>(type: "integer", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    close = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_papertrade_etf_daily_prices", x => new { x.etf_id, x.date });
                    table.ForeignKey(
                        name: "fk_papertrade_etf_daily_prices_papertrade_etfs_etf_id",
                        column: x => x.etf_id,
                        principalTable: "papertrade_etfs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_papertrade_etf_daily_prices_date",
                table: "papertrade_etf_daily_prices",
                column: "date");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "papertrade_etf_daily_prices");
        }
    }
}
