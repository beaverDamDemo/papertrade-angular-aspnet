using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PaperTrade.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddEtfPrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "papertrade_etfs",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    symbol = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    asset_class = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    region = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    first_price_date = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_papertrade_etfs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "papertrade_etf_prices",
                columns: table => new
                {
                    etf_id = table.Column<int>(type: "integer", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    close = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_papertrade_etf_prices", x => new { x.etf_id, x.date });
                    table.ForeignKey(
                        name: "fk_papertrade_etf_prices_papertrade_etfs_etf_id",
                        column: x => x.etf_id,
                        principalTable: "papertrade_etfs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_papertrade_etf_prices_date",
                table: "papertrade_etf_prices",
                column: "date");

            migrationBuilder.CreateIndex(
                name: "ix_papertrade_etfs_symbol",
                table: "papertrade_etfs",
                column: "symbol",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "papertrade_etf_prices");

            migrationBuilder.DropTable(
                name: "papertrade_etfs");
        }
    }
}
