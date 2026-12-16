using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Content.Server.Database.Migrations.Postgres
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
                type: "real",
                nullable: false,
                defaultValue: 0f);

            migrationBuilder.AddColumn<bool>(
                name: "ejaculation_enabled",
                table: "profile",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<float>(
                name: "ejaculation_proportion",
                table: "profile",
                type: "real",
                nullable: false,
                defaultValue: 0f);

            migrationBuilder.AddColumn<string>(
                name: "ejaculation_reagent",
                table: "profile",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<float>(
                name: "ejaculation_recovery",
                table: "profile",
                type: "real",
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
