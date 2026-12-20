using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PaperTrade.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddPortfolios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "papertrade_portfolios",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    cash = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    starting_cash = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: true),
                    current_date = table.Column<DateOnly>(type: "date", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_papertrade_portfolios", x => x.id);
                    table.ForeignKey(
                        name: "fk_papertrade_portfolios_papertrade_users_user_id",
                        column: x => x.user_id,
                        principalTable: "papertrade_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "papertrade_holdings",
                columns: table => new
                {
                    portfolio_id = table.Column<int>(type: "integer", nullable: false),
                    etf_id = table.Column<int>(type: "integer", nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    average_cost = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_papertrade_holdings", x => new { x.portfolio_id, x.etf_id });
                    table.ForeignKey(
                        name: "fk_papertrade_holdings_papertrade_etfs_etf_id",
                        column: x => x.etf_id,
                        principalTable: "papertrade_etfs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_papertrade_holdings_papertrade_portfolios_portfolio_id",
                        column: x => x.portfolio_id,
                        principalTable: "papertrade_portfolios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "papertrade_trades",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    portfolio_id = table.Column<int>(type: "integer", nullable: false),
                    etf_id = table.Column<int>(type: "integer", nullable: false),
                    side = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    price = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    fee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    realized_pnl = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    price_date = table.Column<DateOnly>(type: "date", nullable: false),
                    executed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_papertrade_trades", x => x.id);
                    table.ForeignKey(
                        name: "fk_papertrade_trades_papertrade_etfs_etf_id",
                        column: x => x.etf_id,
                        principalTable: "papertrade_etfs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_papertrade_trades_papertrade_portfolios_portfolio_id",
                        column: x => x.portfolio_id,
                        principalTable: "papertrade_portfolios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_papertrade_holdings_etf_id",
                table: "papertrade_holdings",
                column: "etf_id");

            migrationBuilder.CreateIndex(
                name: "ix_papertrade_portfolios_user_id_kind",
                table: "papertrade_portfolios",
                columns: new[] { "user_id", "kind" });

            migrationBuilder.CreateIndex(
                name: "ix_papertrade_trades_etf_id",
                table: "papertrade_trades",
                column: "etf_id");

            migrationBuilder.CreateIndex(
                name: "ix_papertrade_trades_portfolio_id_executed_at",
                table: "papertrade_trades",
                columns: new[] { "portfolio_id", "executed_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "papertrade_holdings");

            migrationBuilder.DropTable(
                name: "papertrade_trades");

            migrationBuilder.DropTable(
                name: "papertrade_portfolios");
        }
    }
}
