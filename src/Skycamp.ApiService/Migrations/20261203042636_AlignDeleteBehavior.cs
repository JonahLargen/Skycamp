using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Skycamp.ApiService.Migrations
{
    /// <inheritdoc />
    public partial class AlignDeleteBehavior : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Projects_Workspaces_WorkspaceId",
                schema: "projectmgmt",
                table: "Projects");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectUsers_AspNetUsers_UserId",
                schema: "projectmgmt",
                table: "ProjectUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectUsers_ProjectRoles_RoleName",
                schema: "projectmgmt",
                table: "ProjectUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectUsers_Projects_ProjectId",
                schema: "projectmgmt",
                table: "ProjectUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkspaceUsers_AspNetUsers_UserId",
                schema: "projectmgmt",
                table: "WorkspaceUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkspaceUsers_WorkspaceRoles_RoleName",
                schema: "projectmgmt",
                table: "WorkspaceUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkspaceUsers_Workspaces_WorkspaceId",
                schema: "projectmgmt",
                table: "WorkspaceUsers");

            migrationBuilder.AddForeignKey(
                name: "FK_Projects_Workspaces_WorkspaceId",
                schema: "projectmgmt",
                table: "Projects",
                column: "WorkspaceId",
                principalSchema: "projectmgmt",
                principalTable: "Workspaces",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectUsers_AspNetUsers_UserId",
                schema: "projectmgmt",
                table: "ProjectUsers",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectUsers_ProjectRoles_RoleName",
                schema: "projectmgmt",
                table: "ProjectUsers",
                column: "RoleName",
                principalSchema: "projectmgmt",
                principalTable: "ProjectRoles",
                principalColumn: "Name",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectUsers_Projects_ProjectId",
                schema: "projectmgmt",
                table: "ProjectUsers",
                column: "ProjectId",
                principalSchema: "projectmgmt",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkspaceUsers_AspNetUsers_UserId",
                schema: "projectmgmt",
                table: "WorkspaceUsers",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkspaceUsers_WorkspaceRoles_RoleName",
                schema: "projectmgmt",
                table: "WorkspaceUsers",
                column: "RoleName",
                principalSchema: "projectmgmt",
                principalTable: "WorkspaceRoles",
                principalColumn: "Name",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkspaceUsers_Workspaces_WorkspaceId",
                schema: "projectmgmt",
                table: "WorkspaceUsers",
                column: "WorkspaceId",
                principalSchema: "projectmgmt",
                principalTable: "Workspaces",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Projects_Workspaces_WorkspaceId",
                schema: "projectmgmt",
                table: "Projects");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectUsers_AspNetUsers_UserId",
                schema: "projectmgmt",
                table: "ProjectUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectUsers_ProjectRoles_RoleName",
                schema: "projectmgmt",
                table: "ProjectUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectUsers_Projects_ProjectId",
                schema: "projectmgmt",
                table: "ProjectUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkspaceUsers_AspNetUsers_UserId",
                schema: "projectmgmt",
                table: "WorkspaceUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkspaceUsers_WorkspaceRoles_RoleName",
                schema: "projectmgmt",
                table: "WorkspaceUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkspaceUsers_Workspaces_WorkspaceId",
                schema: "projectmgmt",
                table: "WorkspaceUsers");

            migrationBuilder.AddForeignKey(
                name: "FK_Projects_Workspaces_WorkspaceId",
                schema: "projectmgmt",
                table: "Projects",
                column: "WorkspaceId",
                principalSchema: "projectmgmt",
                principalTable: "Workspaces",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectUsers_AspNetUsers_UserId",
                schema: "projectmgmt",
                table: "ProjectUsers",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectUsers_ProjectRoles_RoleName",
                schema: "projectmgmt",
                table: "ProjectUsers",
                column: "RoleName",
                principalSchema: "projectmgmt",
                principalTable: "ProjectRoles",
                principalColumn: "Name",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectUsers_Projects_ProjectId",
                schema: "projectmgmt",
                table: "ProjectUsers",
                column: "ProjectId",
                principalSchema: "projectmgmt",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkspaceUsers_AspNetUsers_UserId",
                schema: "projectmgmt",
                table: "WorkspaceUsers",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkspaceUsers_WorkspaceRoles_RoleName",
                schema: "projectmgmt",
                table: "WorkspaceUsers",
                column: "RoleName",
                principalSchema: "projectmgmt",
                principalTable: "WorkspaceRoles",
                principalColumn: "Name",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkspaceUsers_Workspaces_WorkspaceId",
                schema: "projectmgmt",
                table: "WorkspaceUsers",
                column: "WorkspaceId",
                principalSchema: "projectmgmt",
                principalTable: "Workspaces",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
