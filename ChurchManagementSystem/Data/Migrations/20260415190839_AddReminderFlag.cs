using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChurchManagementSystem.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReminderFlag : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Assignment_Volunteer_VolunteerId",
                table: "Assignment");

            migrationBuilder.DropColumn(
                name: "Department",
                table: "Assignment");

            migrationBuilder.AlterColumn<int>(
                name: "VolunteerId",
                table: "Assignment",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Reminder2hSent",
                table: "Assignment",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddForeignKey(
                name: "FK_Assignment_Volunteer_VolunteerId",
                table: "Assignment",
                column: "VolunteerId",
                principalTable: "Volunteer",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Assignment_Volunteer_VolunteerId",
                table: "Assignment");

            migrationBuilder.DropColumn(
                name: "Reminder2hSent",
                table: "Assignment");

            migrationBuilder.AlterColumn<int>(
                name: "VolunteerId",
                table: "Assignment",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<string>(
                name: "Department",
                table: "Assignment",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Assignment_Volunteer_VolunteerId",
                table: "Assignment",
                column: "VolunteerId",
                principalTable: "Volunteer",
                principalColumn: "Id");
        }
    }
}
