using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChurchManagementSystem.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCreatedByToEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CreatedByUserId",
                table: "ChurchEvent",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "ChurchEvent");
        }
    }
}
