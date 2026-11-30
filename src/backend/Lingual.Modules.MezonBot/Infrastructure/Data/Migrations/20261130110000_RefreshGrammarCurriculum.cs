using Lingual.Modules.MezonBot.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lingual.Modules.MezonBot.Infrastructure.Data.Migrations;

[DbContext(typeof(MezonBotDbContext))]
[Migration("20261130110000_RefreshGrammarCurriculum")]
public partial class RefreshGrammarCurriculum : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql(CompleteGrammarCurriculumSql.Build());

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Keep authored learning content in place so lesson progress remains valid.
    }
}
