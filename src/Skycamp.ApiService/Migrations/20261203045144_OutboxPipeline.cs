using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Skycamp.ApiService.Migrations
{
    /// <inheritdoc />
    public partial class OutboxPipeline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProjectActivities_AspNetUsers_UserId",
                schema: "projectmgmt",
                table: "ProjectActivities");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectActivities_Projects_ProjectId",
                schema: "projectmgmt",
                table: "ProjectActivities");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OutboxMessages",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_Outbox_Unprocessed",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.AlterColumn<string>(
                name: "Type",
                schema: "messaging",
                table: "OutboxMessages",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<int>(
                name: "Attempts",
                schema: "messaging",
                table: "OutboxMessages",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeadLetteredOnUtc",
                schema: "messaging",
                table: "OutboxMessages",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastError",
                schema: "messaging",
                table: "OutboxMessages",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LockId",
                schema: "messaging",
                table: "OutboxMessages",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LockedUntilUtc",
                schema: "messaging",
                table: "OutboxMessages",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "NextAttemptOnUtc",
                schema: "messaging",
                table: "OutboxMessages",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PartitionKey",
                schema: "messaging",
                table: "OutboxMessages",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "Sequence",
                schema: "messaging",
                table: "OutboxMessages",
                type: "bigint",
                nullable: false,
                defaultValue: 0L)
                .Annotation("SqlServer:Identity", "1, 1");

            migrationBuilder.AddColumn<string>(
                name: "TraceParent",
                schema: "messaging",
                table: "OutboxMessages",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TraceState",
                schema: "messaging",
                table: "OutboxMessages",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_OutboxMessages",
                schema: "messaging",
                table: "OutboxMessages",
                column: "Id")
                .Annotation("SqlServer:Clustered", false);

            migrationBuilder.CreateTable(
                name: "InboxMessages",
                schema: "messaging",
                columns: table => new
                {
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Consumer = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ProcessedOnUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxMessages", x => new { x.MessageId, x.Consumer })
                        .Annotation("SqlServer:Clustered", false);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_DeadLettered",
                schema: "messaging",
                table: "OutboxMessages",
                column: "DeadLetteredOnUtc",
                filter: "[DeadLetteredOnUtc] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_Pending",
                schema: "messaging",
                table: "OutboxMessages",
                column: "Sequence",
                filter: "[ProcessedOnUtc] IS NULL AND [DeadLetteredOnUtc] IS NULL")
                .Annotation("SqlServer:Include", new[] { "PartitionKey", "OccurredOnUtc", "LockId" });

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_PendingByPartition",
                schema: "messaging",
                table: "OutboxMessages",
                columns: new[] { "PartitionKey", "Sequence" },
                filter: "[ProcessedOnUtc] IS NULL AND [DeadLetteredOnUtc] IS NULL")
                .Annotation("SqlServer:Include", new[] { "NextAttemptOnUtc", "LockedUntilUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_Processed",
                schema: "messaging",
                table: "OutboxMessages",
                column: "ProcessedOnUtc",
                filter: "[ProcessedOnUtc] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Sequence",
                schema: "messaging",
                table: "OutboxMessages",
                column: "Sequence",
                unique: true)
                .Annotation("SqlServer:Clustered", true);

            migrationBuilder.CreateIndex(
                name: "IX_InboxMessages_ProcessedOnUtc",
                schema: "messaging",
                table: "InboxMessages",
                column: "ProcessedOnUtc")
                .Annotation("SqlServer:Clustered", true);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectActivities_AspNetUsers_UserId",
                schema: "projectmgmt",
                table: "ProjectActivities",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectActivities_Projects_ProjectId",
                schema: "projectmgmt",
                table: "ProjectActivities",
                column: "ProjectId",
                principalSchema: "projectmgmt",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            // Pending rows were written with the CLR type name and the previous payload shape. They are reinserted in
            // order of occurrence, because the identity values assigned to existing rows follow no defined order.
            migrationBuilder.Sql(
                """
                SELECT m.[Id], m.[Type], m.[Payload], m.[OccurredOnUtc],
                    CASE WHEN m.[Type] = N'Skycamp.Contracts.Events.ProjectCreatedEventV1'
                        THEN JSON_VALUE(m.[Payload], '$.id') ELSE JSON_VALUE(m.[Payload], '$.projectId') END AS [ProjectId]
                INTO #pending
                FROM [messaging].[OutboxMessages] AS m
                WHERE m.[ProcessedOnUtc] IS NULL;

                DELETE FROM [messaging].[OutboxMessages] WHERE [ProcessedOnUtc] IS NULL;

                INSERT INTO [messaging].[OutboxMessages]
                    ([Id], [Type], [Payload], [PartitionKey], [OccurredOnUtc], [DeadLetteredOnUtc], [LastError])
                SELECT p.[Id],
                    COALESCE(t.[NewType], LEFT(p.[Type], 200)),
                    CASE WHEN t.[NewType] IS NULL OR w.[Id] IS NULL THEN p.[Payload] ELSE
                        JSON_MODIFY(JSON_MODIFY(JSON_MODIFY(JSON_MODIFY(JSON_MODIFY(JSON_MODIFY(JSON_MODIFY(JSON_MODIFY(p.[Payload],
                            '$.todoId', CASE WHEN t.[NewType] = N'project.created.v1' THEN NULL ELSE JSON_VALUE(p.[Payload], '$.id') END),
                            '$.eventId', LOWER(CONVERT(nvarchar(36), p.[Id]))),
                            '$.occurredUtc', CONVERT(nvarchar(33), p.[OccurredOnUtc], 126) + N'Z'),
                            '$.workspaceId', LOWER(CONVERT(nvarchar(36), w.[WorkspaceId]))),
                            '$.projectId', LOWER(CONVERT(nvarchar(36), w.[Id]))),
                            '$.projectName', COALESCE(JSON_VALUE(p.[Payload], '$.projectName'), JSON_VALUE(p.[Payload], '$.name'))),
                            '$.actorUserId', JSON_VALUE(p.[Payload], N'$.' + t.[Actor] + N'UserId')),
                            '$.actorDisplayName', JSON_VALUE(p.[Payload], N'$.' + t.[Actor] + N'UserDisplayName'))
                    END,
                    COALESCE(LOWER(CONVERT(nvarchar(36), w.[Id])), N''),
                    p.[OccurredOnUtc],
                    CASE WHEN t.[NewType] IS NULL OR w.[Id] IS NULL THEN SYSUTCDATETIME() END,
                    CASE WHEN t.[NewType] IS NULL OR w.[Id] IS NULL THEN N'Could not be converted to the versioned event contract.' END
                FROM #pending AS p
                LEFT JOIN (VALUES
                    (N'Skycamp.Contracts.Events.ProjectCreatedEventV1', N'project.created.v1', N'create'),
                    (N'Skycamp.Contracts.Events.TodoCreatedEventV1', N'todo.created.v1', N'create'),
                    (N'Skycamp.Contracts.Events.TodoCompletedEventV1', N'todo.completed.v1', N'completedBy'),
                    (N'Skycamp.Contracts.Events.TodoUncompletedEventV1', N'todo.uncompleted.v1', N'uncompletedBy'),
                    (N'Skycamp.Contracts.Events.TodoTextEditedEventV1', N'todo.text-edited.v1', N'update'),
                    (N'Skycamp.Contracts.Events.TodoDueDateChangedEventV1', N'todo.due-date-changed.v1', N'update'),
                    (N'Skycamp.Contracts.Events.TodoDeletedEventV1', N'todo.deleted.v1', N'delete')
                ) AS t ([OldType], [NewType], [Actor]) ON t.[OldType] = p.[Type]
                LEFT JOIN [projectmgmt].[Projects] AS w ON w.[Id] = TRY_CONVERT(uniqueidentifier, p.[ProjectId])
                ORDER BY p.[OccurredOnUtc], p.[Id];

                DROP TABLE #pending;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProjectActivities_AspNetUsers_UserId",
                schema: "projectmgmt",
                table: "ProjectActivities");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectActivities_Projects_ProjectId",
                schema: "projectmgmt",
                table: "ProjectActivities");

            migrationBuilder.DropTable(
                name: "InboxMessages",
                schema: "messaging");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OutboxMessages",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_Outbox_DeadLettered",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_Outbox_Pending",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_Outbox_PendingByPartition",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_Outbox_Processed",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_Sequence",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "Attempts",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "DeadLetteredOnUtc",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "LastError",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "LockId",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "LockedUntilUtc",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "NextAttemptOnUtc",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "PartitionKey",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "Sequence",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "TraceParent",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "TraceState",
                schema: "messaging",
                table: "OutboxMessages");

            migrationBuilder.AlterColumn<string>(
                name: "Type",
                schema: "messaging",
                table: "OutboxMessages",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AddPrimaryKey(
                name: "PK_OutboxMessages",
                schema: "messaging",
                table: "OutboxMessages",
                column: "Id");

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_Unprocessed",
                schema: "messaging",
                table: "OutboxMessages",
                column: "OccurredOnUtc",
                filter: "[ProcessedOnUtc] IS NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectActivities_AspNetUsers_UserId",
                schema: "projectmgmt",
                table: "ProjectActivities",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectActivities_Projects_ProjectId",
                schema: "projectmgmt",
                table: "ProjectActivities",
                column: "ProjectId",
                principalSchema: "projectmgmt",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
