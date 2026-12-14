using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportsCenterManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClassRegistrationType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RegistrationType",
                schema: "dbo",
                table: "Classes",
                type: "varchar(16)",
                nullable: false,
                defaultValue: "Both");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Classes_RegistrationType",
                schema: "dbo",
                table: "Classes",
                sql: "RegistrationType IN ('SingleSession','FullCourse','Both')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Classes_RegistrationType",
                schema: "dbo",
                table: "Classes");

            migrationBuilder.DropColumn(
                name: "RegistrationType",
                schema: "dbo",
                table: "Classes");
        }
    }
}
