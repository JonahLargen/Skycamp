using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Skycamp.ApiService.Data.ProjectManagement;

[Table("WorkspaceRoles", Schema = "projectmgmt")]
public class WorkspaceRole
{
    [Key]
    public Role Name { get; set; }
}

public class WorkspaceRoleConfiguration : IEntityTypeConfiguration<WorkspaceRole>
{
    public void Configure(EntityTypeBuilder<WorkspaceRole> builder)
    {
        builder.Property(r => r.Name)
            .HasConversion<string>();

        builder.HasData(
            new WorkspaceRole { Name = Role.Owner },
            new WorkspaceRole { Name = Role.Admin },
            new WorkspaceRole { Name = Role.Member },
            new WorkspaceRole { Name = Role.Viewer }
        );
    }
}
