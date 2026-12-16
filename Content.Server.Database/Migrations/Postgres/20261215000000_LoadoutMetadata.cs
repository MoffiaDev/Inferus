using Content.Server.Database;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Content.Server.Database.Migrations.Postgres;

[DbContext(typeof(PostgresServerDbContext))]
[Migration("20261215000000_LoadoutMetadata")]
public partial class LoadoutMetadata : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("name_override", "profile_loadout", "character varying(96)", maxLength: 96, nullable: true);
        migrationBuilder.AddColumn<string>("description_override", "profile_loadout", "character varying(512)", maxLength: 512, nullable: true);
        migrationBuilder.AddColumn<string>("color_override", "profile_loadout", "character varying(9)", maxLength: 9, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("name_override", "profile_loadout");
        migrationBuilder.DropColumn("description_override", "profile_loadout");
        migrationBuilder.DropColumn("color_override", "profile_loadout");
    }
}
