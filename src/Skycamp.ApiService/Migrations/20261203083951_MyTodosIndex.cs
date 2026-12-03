using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Skycamp.ApiService.Migrations
{
    /// <inheritdoc />
    public partial class MyTodosIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Todos_PrimaryAssigneeId",
                schema: "projectmgmt",
                table: "Todos");

            migrationBuilder.CreateIndex(
                name: "IX_Todos_PrimaryAssigneeId_IsCompleted_DueDateSortKey",
                schema: "projectmgmt",
                table: "Todos",
                columns: new[] { "PrimaryAssigneeId", "IsCompleted", "DueDateSortKey" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Todos_PrimaryAssigneeId_IsCompleted_DueDateSortKey",
                schema: "projectmgmt",
                table: "Todos");

            migrationBuilder.CreateIndex(
                name: "IX_Todos_PrimaryAssigneeId",
                schema: "projectmgmt",
                table: "Todos",
                column: "PrimaryAssigneeId");
        }
    }
}
