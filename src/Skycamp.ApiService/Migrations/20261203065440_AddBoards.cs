using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Skycamp.ApiService.Migrations
{
    /// <inheritdoc />
    public partial class AddBoards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ColumnId",
                schema: "projectmgmt",
                table: "Todos",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Rank",
                schema: "projectmgmt",
                table: "Todos",
                type: "varchar(40)",
                unicode: false,
                maxLength: 40,
                nullable: true,
                collation: "Latin1_General_100_BIN2");

            migrationBuilder.CreateTable(
                name: "BoardColumns",
                schema: "projectmgmt",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    IsDone = table.Column<bool>(type: "bit", nullable: false),
                    WipLimit = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoardColumns", x => x.Id);
                    table.UniqueConstraint("AK_BoardColumns_ProjectId_Id", x => new { x.ProjectId, x.Id });
                    table.ForeignKey(
                        name: "FK_BoardColumns_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalSchema: "projectmgmt",
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                INSERT INTO [projectmgmt].[BoardColumns] ([Id], [ProjectId], [Name], [Position], [IsDone])
                SELECT NEWID(), p.[Id], c.[Name], c.[Position], c.[IsDone]
                FROM [projectmgmt].[Projects] p
                CROSS JOIN (VALUES (N'To do', 0, CAST(0 AS bit)), (N'In progress', 1, CAST(0 AS bit)), (N'Done', 2, CAST(1 AS bit))) c ([Name], [Position], [IsDone]);
                """);

            // Ranks are 8 hexadecimal digits here, starting in the middle and 1024 apart.
            migrationBuilder.Sql("""
                WITH Numbered AS (
                    SELECT t.[ColumnId], t.[Rank], c.[Id] AS [NewColumnId],
                        ROW_NUMBER() OVER (PARTITION BY t.[ProjectId], t.[IsCompleted] ORDER BY t.[CreatedUtc], t.[Id]) - 1 AS [Number]
                    FROM [projectmgmt].[Todos] t
                    JOIN [projectmgmt].[BoardColumns] c ON c.[ProjectId] = t.[ProjectId] AND c.[Position] = CASE t.[IsCompleted] WHEN 1 THEN 2 ELSE 0 END
                )
                UPDATE Numbered
                SET [ColumnId] = [NewColumnId],
                    [Rank] = RIGHT(CONVERT(varchar(16), CONVERT(binary(8), CAST(2147483648 AS bigint) + [Number] * 1024), 2), 8);
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "ColumnId",
                schema: "projectmgmt",
                table: "Todos",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Rank",
                schema: "projectmgmt",
                table: "Todos",
                type: "varchar(40)",
                unicode: false,
                maxLength: 40,
                nullable: false,
                collation: "Latin1_General_100_BIN2",
                oldClrType: typeof(string),
                oldType: "varchar(40)",
                oldUnicode: false,
                oldMaxLength: 40,
                oldNullable: true,
                oldCollation: "Latin1_General_100_BIN2");

            migrationBuilder.CreateIndex(
                name: "IX_Todos_ColumnId_Rank",
                schema: "projectmgmt",
                table: "Todos",
                columns: new[] { "ColumnId", "Rank" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Todos_ProjectId_ColumnId",
                schema: "projectmgmt",
                table: "Todos",
                columns: new[] { "ProjectId", "ColumnId" });

            migrationBuilder.CreateIndex(
                name: "IX_BoardColumns_Done",
                schema: "projectmgmt",
                table: "BoardColumns",
                column: "ProjectId",
                unique: true,
                filter: "[IsDone] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_BoardColumns_ProjectId_Position",
                schema: "projectmgmt",
                table: "BoardColumns",
                columns: new[] { "ProjectId", "Position" });

            migrationBuilder.AddForeignKey(
                name: "FK_Todos_BoardColumns_ProjectId_ColumnId",
                schema: "projectmgmt",
                table: "Todos",
                columns: new[] { "ProjectId", "ColumnId" },
                principalSchema: "projectmgmt",
                principalTable: "BoardColumns",
                principalColumns: new[] { "ProjectId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Todos_BoardColumns_ProjectId_ColumnId",
                schema: "projectmgmt",
                table: "Todos");

            migrationBuilder.DropTable(
                name: "BoardColumns",
                schema: "projectmgmt");

            migrationBuilder.DropIndex(
                name: "IX_Todos_ColumnId_Rank",
                schema: "projectmgmt",
                table: "Todos");

            migrationBuilder.DropIndex(
                name: "IX_Todos_ProjectId_ColumnId",
                schema: "projectmgmt",
                table: "Todos");

            migrationBuilder.DropColumn(
                name: "ColumnId",
                schema: "projectmgmt",
                table: "Todos");

            migrationBuilder.DropColumn(
                name: "Rank",
                schema: "projectmgmt",
                table: "Todos");
        }
    }
}
