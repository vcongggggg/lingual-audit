using Lingual.Modules.MezonBot.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lingual.Modules.MezonBot.Infrastructure.Data.Migrations;

[DbContext(typeof(MezonBotDbContext))]
[Migration("20261129181000_GrammarDeepGuidesSlugFix")]
public partial class GrammarDeepGuidesSlugFix : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(GrammarDeepGuidesSql.Build());

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Keep detailed content in place so lesson history remains available.
    }
}
