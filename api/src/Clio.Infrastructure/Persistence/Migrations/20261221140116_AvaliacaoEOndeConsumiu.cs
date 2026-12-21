using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AvaliacaoEOndeConsumiu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "favorito",
                table: "registros",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "nota",
                table: "registros",
                type: "numeric(2,1)",
                precision: 2,
                scale: 1,
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "onde_consumiu",
                table: "ciclos",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.CreateIndex(
                name: "ix_registros_usuario_id_nota",
                table: "registros",
                columns: new[] { "usuario_id", "nota" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_registros_usuario_id_nota",
                table: "registros");

            migrationBuilder.DropColumn(
                name: "favorito",
                table: "registros");

            migrationBuilder.DropColumn(
                name: "nota",
                table: "registros");

            migrationBuilder.DropColumn(
                name: "onde_consumiu",
                table: "ciclos");
        }
    }
}
