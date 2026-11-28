using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ServiceHub.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class PageBuilder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "page_blocks",
                table: "businesses",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "page_hero",
                table: "businesses",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "page_blocks",
                table: "businesses");

            migrationBuilder.DropColumn(
                name: "page_hero",
                table: "businesses");
        }
    }
}
