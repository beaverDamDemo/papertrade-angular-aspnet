using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PaperTrade.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddDividends : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "papertrade_etf_dividends",
                columns: table => new
                {
                    etf_id = table.Column<int>(type: "integer", nullable: false),
                    ex_date = table.Column<DateOnly>(type: "date", nullable: false),
                    amount_per_share = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_papertrade_etf_dividends", x => new { x.etf_id, x.ex_date });
                    table.ForeignKey(
                        name: "fk_papertrade_etf_dividends_papertrade_etfs_etf_id",
                        column: x => x.etf_id,
                        principalTable: "papertrade_etfs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "papertrade_portfolio_dividends",
                columns: table => new
                {
                    portfolio_id = table.Column<int>(type: "integer", nullable: false),
                    etf_id = table.Column<int>(type: "integer", nullable: false),
                    ex_date = table.Column<DateOnly>(type: "date", nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    amount_per_share = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_papertrade_portfolio_dividends", x => new { x.portfolio_id, x.etf_id, x.ex_date });
                    table.ForeignKey(
                        name: "fk_papertrade_portfolio_dividends_papertrade_etfs_etf_id",
                        column: x => x.etf_id,
                        principalTable: "papertrade_etfs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_papertrade_portfolio_dividends_portfolios_portfolio_id",
                        column: x => x.portfolio_id,
                        principalTable: "papertrade_portfolios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_papertrade_portfolio_dividends_etf_id",
                table: "papertrade_portfolio_dividends",
                column: "etf_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "papertrade_etf_dividends");

            migrationBuilder.DropTable(
                name: "papertrade_portfolio_dividends");
        }
    }
}
