using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations;

[DbContext(typeof(HumanOS.Data.HumanOsDbContext))]
[Migration("20261130180000_AddAcademicSubjects")]
partial class AddAcademicSubjects
{
    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {
    }
}
