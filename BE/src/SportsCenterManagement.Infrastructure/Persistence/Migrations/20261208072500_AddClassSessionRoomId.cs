using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportsCenterManagement.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddClassSessionRoomId : Migration
    {
        private static readonly string[] RoomSessionIndexColumns = ["RoomId", "StartAt", "EndAt"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RoomId",
                schema: "dbo",
                table: "ClassSessions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sessions_Room",
                schema: "dbo",
                table: "ClassSessions",
                columns: RoomSessionIndexColumns);

            migrationBuilder.AddForeignKey(
                name: "FK_Sessions_Room",
                schema: "dbo",
                table: "ClassSessions",
                column: "RoomId",
                principalSchema: "dbo",
                principalTable: "Rooms",
                principalColumn: "RoomId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Sessions_Room",
                schema: "dbo",
                table: "ClassSessions");

            migrationBuilder.DropIndex(
                name: "IX_Sessions_Room",
                schema: "dbo",
                table: "ClassSessions");

            migrationBuilder.DropColumn(
                name: "RoomId",
                schema: "dbo",
                table: "ClassSessions");
        }
}

