using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Content.Server.Database.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class InferusEjaculationSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<float>(
                name: "ejaculation_capacity",
                table: "profile",
                type: "REAL",
                nullable: false,
                defaultValue: 0f);

            migrationBuilder.AddColumn<bool>(
                name: "ejaculation_enabled",
                table: "profile",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<float>(
                name: "ejaculation_proportion",
                table: "profile",
                type: "REAL",
                nullable: false,
                defaultValue: 0f);

            migrationBuilder.AddColumn<string>(
                name: "ejaculation_reagent",
                table: "profile",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<float>(
                name: "ejaculation_recovery",
                table: "profile",
                type: "REAL",
                nullable: false,
                defaultValue: 0f);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ejaculation_capacity",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "ejaculation_enabled",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "ejaculation_proportion",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "ejaculation_reagent",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "ejaculation_recovery",
                table: "profile");
        }
    }
}
