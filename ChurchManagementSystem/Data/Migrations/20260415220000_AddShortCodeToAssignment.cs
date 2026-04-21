using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChurchManagementSystem.Data.Migrations
{
    public partial class AddShortCodeToAssignment : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Also create SmsLog table so that logging works
            migrationBuilder.CreateTable(
                name: "SmsLog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AssignmentId = table.Column<int>(type: "int", nullable: true),
                    VolunteerId = table.Column<int>(type: "int", nullable: true),
                    PhoneNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Message = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Direction = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SmsLog", x => x.Id);
                });

            migrationBuilder.AddColumn<string>(
                name: "ShortCode",
                table: "Assignment",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Assignment_ShortCode",
                table: "Assignment",
                column: "ShortCode",
                unique: true,
                filter: "[ShortCode] IS NOT NULL");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Assignment_ShortCode",
                table: "Assignment");

            migrationBuilder.DropColumn(
                name: "ShortCode",
                table: "Assignment");
        }
    }
}
