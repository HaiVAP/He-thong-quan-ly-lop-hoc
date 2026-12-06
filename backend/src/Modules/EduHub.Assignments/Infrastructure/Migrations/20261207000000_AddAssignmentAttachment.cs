using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduHub.Assignments.Infrastructure.Migrations
{
    [DbContext(typeof(AssignmentsDbContext))]
    [Migration("20261207000000_AddAssignmentAttachment")]
    public partial class AddAssignmentAttachment : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AttachmentUrl",
                schema: "assignments",
                table: "Assignments",
                type: "text",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AttachmentUrl",
                schema: "assignments",
                table: "Assignments");
        }
    }
}
