using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Anotacoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "modo_spoiler",
                table: "preferencias",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "auto_concluidas");

            migrationBuilder.CreateTable(
                name: "anotacoes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    registro_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    texto = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: false),
                    spoiler = table.Column<bool>(type: "boolean", nullable: false),
                    ancora_modo = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    ancora_valor = table.Column<int>(type: "integer", nullable: true),
                    visibilidade = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    editada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_anotacoes", x => x.id);
                    table.ForeignKey(
                        name: "fk_anotacoes_ciclo_ciclo_id",
                        column: x => x.ciclo_id,
                        principalTable: "ciclos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_anotacoes_registro_registro_id",
                        column: x => x.registro_id,
                        principalTable: "registros",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_anotacoes_final_por_ciclo",
                table: "anotacoes",
                column: "ciclo_id",
                unique: true,
                filter: "tipo = 'final'");

            migrationBuilder.CreateIndex(
                name: "ix_anotacoes_registro_id_criada_em",
                table: "anotacoes",
                columns: new[] { "registro_id", "criada_em" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "anotacoes");

            migrationBuilder.DropColumn(
                name: "modo_spoiler",
                table: "preferencias");
        }
    }
}
