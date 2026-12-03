using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Skycamp.ApiService.Migrations
{
    /// <inheritdoc />
    public partial class OutboxRejectionsAndMemberIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProjectUsers_JoinedUtc",
                schema: "projectmgmt",
                table: "ProjectUsers");

            migrationBuilder.DropIndex(
                name: "IX_ProjectUsers_ProjectId",
                schema: "projectmgmt",
                table: "ProjectUsers");

            migrationBuilder.AddColumn<int>(
                name: "Rejections",
                schema: "messaging",
                table: "OutboxMessages",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Rejections",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectUsers_JoinedUtc",
                schema: "projectmgmt",
                table: "ProjectUsers",
                column: "JoinedUtc");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectUsers_ProjectId",
                schema: "projectmgmt",
                table: "ProjectUsers",
                column: "ProjectId");
        }
    }
}
