using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Progresso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "em_dia_desde",
                table: "ciclos",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "modo_progresso",
                table: "ciclos",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "progresso_atual",
                table: "ciclos",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "total_personalizado",
                table: "ciclos",
                type: "integer",
                nullable: true);

            // Ciclos já existentes ganham o modo padrão do acervo da obra.
            migrationBuilder.Sql("""
                UPDATE ciclos c
                SET modo_progresso = CASE o.tipo WHEN 'serie' THEN 'episodios' WHEN 'filme' THEN 'minutos' ELSE 'paginas' END
                FROM registros r JOIN obras o ON o.id = r.obra_id
                WHERE r.id = c.registro_id AND c.modo_progresso = '';
                """);

            migrationBuilder.CreateTable(
                name: "historico_progresso",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    registro_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    modo = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    valor = table.Column<int>(type: "integer", nullable: false),
                    delta = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_historico_progresso", x => x.id);
                    table.ForeignKey(
                        name: "fk_historico_progresso_ciclos_ciclo_id",
                        column: x => x.ciclo_id,
                        principalTable: "ciclos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_historico_progresso_registro_registro_id",
                        column: x => x.registro_id,
                        principalTable: "registros",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_historico_progresso_ciclo_id_em",
                table: "historico_progresso",
                columns: new[] { "ciclo_id", "em" });

            migrationBuilder.CreateIndex(
                name: "ix_historico_progresso_registro_id_em",
                table: "historico_progresso",
                columns: new[] { "registro_id", "em" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "historico_progresso");

            migrationBuilder.DropColumn(
                name: "em_dia_desde",
                table: "ciclos");

            migrationBuilder.DropColumn(
                name: "modo_progresso",
                table: "ciclos");

            migrationBuilder.DropColumn(
                name: "progresso_atual",
                table: "ciclos");

            migrationBuilder.DropColumn(
                name: "total_personalizado",
                table: "ciclos");
        }
    }
}
