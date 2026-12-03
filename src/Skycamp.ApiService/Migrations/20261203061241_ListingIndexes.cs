using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Skycamp.ApiService.Migrations
{
    /// <inheritdoc />
    public partial class ListingIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Todos_ProjectId",
                schema: "projectmgmt",
                table: "Todos");

            migrationBuilder.AddColumn<DateOnly>(
                name: "DueDateSortKey",
                schema: "projectmgmt",
                table: "Todos",
                type: "date",
                nullable: false,
                computedColumnSql: "ISNULL([DueDate], DATEFROMPARTS(9999, 12, 31))",
                stored: true);

            migrationBuilder.CreateTable(
                name: "DataProtectionKeys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FriendlyName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Xml = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataProtectionKeys", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Todos_ProjectId_CreatedUtc",
                schema: "projectmgmt",
                table: "Todos",
                columns: new[] { "ProjectId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Todos_ProjectId_DueDateSortKey",
                schema: "projectmgmt",
                table: "Todos",
                columns: new[] { "ProjectId", "DueDateSortKey" });

            migrationBuilder.CreateIndex(
                name: "IX_Todos_ProjectId_IsCompleted_Text",
                schema: "projectmgmt",
                table: "Todos",
                columns: new[] { "ProjectId", "IsCompleted", "Text" });

            migrationBuilder.CreateIndex(
                name: "IX_Todos_ProjectId_Text",
                schema: "projectmgmt",
                table: "Todos",
                columns: new[] { "ProjectId", "Text" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DataProtectionKeys");

            migrationBuilder.DropIndex(
                name: "IX_Todos_ProjectId_CreatedUtc",
                schema: "projectmgmt",
                table: "Todos");

            migrationBuilder.DropIndex(
                name: "IX_Todos_ProjectId_DueDateSortKey",
                schema: "projectmgmt",
                table: "Todos");

            migrationBuilder.DropIndex(
                name: "IX_Todos_ProjectId_IsCompleted_Text",
                schema: "projectmgmt",
                table: "Todos");

            migrationBuilder.DropIndex(
                name: "IX_Todos_ProjectId_Text",
                schema: "projectmgmt",
                table: "Todos");

            migrationBuilder.DropColumn(
                name: "DueDateSortKey",
                schema: "projectmgmt",
                table: "Todos");

            migrationBuilder.CreateIndex(
                name: "IX_Todos_ProjectId",
                schema: "projectmgmt",
                table: "Todos",
                column: "ProjectId");
        }
    }
}
