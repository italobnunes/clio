using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OnboardingDoPerfil : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "onboarding_concluido_em",
                table: "perfis",
                type: "timestamp with time zone",
                nullable: true);

            // Quem já tinha conta não passa pelas boas-vindas.
            migrationBuilder.Sql("update perfis set onboarding_concluido_em = criado_em");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "onboarding_concluido_em",
                table: "perfis");
        }
    }
}
