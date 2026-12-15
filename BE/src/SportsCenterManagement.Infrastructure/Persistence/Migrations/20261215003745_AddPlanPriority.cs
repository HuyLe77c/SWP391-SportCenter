using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportsCenterManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanPriority : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Priority",
                schema: "dbo",
                table: "Plans",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Plans_Priority",
                schema: "dbo",
                table: "Plans",
                sql: "Priority >= 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Plans_Priority",
                schema: "dbo",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "Priority",
                schema: "dbo",
                table: "Plans");
        }
    }
}
