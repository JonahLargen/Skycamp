using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Skycamp.ApiService.Data.ProjectManagement;

[Table("ProjectRoles", Schema = "projectmgmt")]
public class ProjectRole
{
    [Key]
    public Role Name { get; set; }
}

public class ProjectRoleConfiguration : IEntityTypeConfiguration<ProjectRole>
{
    public void Configure(EntityTypeBuilder<ProjectRole> builder)
    {
        builder.Property(r => r.Name)
            .HasConversion<string>();

        builder.HasData(
            new ProjectRole { Name = Role.Owner },
            new ProjectRole { Name = Role.Admin },
            new ProjectRole { Name = Role.Member },
            new ProjectRole { Name = Role.Viewer }
        );
    }
}
