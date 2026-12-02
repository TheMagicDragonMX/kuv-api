using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace kuv_api.Migrations
{
    /// <inheritdoc />
    public partial class AddCreationLikes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CreationLikes",
                columns: table => new
                {
                    CreationId = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CreationLikes", x => new { x.CreationId, x.UserId });
                    table.ForeignKey(
                        name: "FK_CreationLikes_Creations_CreationId",
                        column: x => x.CreationId,
                        principalTable: "Creations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CreationLikes_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CreationLikes_CreationId_CreatedAt",
                table: "CreationLikes",
                columns: new[] { "CreationId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CreationLikes_UserId",
                table: "CreationLikes",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CreationLikes");
        }
    }
}
