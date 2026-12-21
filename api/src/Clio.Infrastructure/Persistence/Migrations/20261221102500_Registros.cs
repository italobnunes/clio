using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Registros : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "chaves_idempotencia",
                columns: table => new
                {
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    chave = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    impressao = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status_code = table.Column<int>(type: "integer", nullable: true),
                    content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    corpo = table.Column<string>(type: "text", nullable: true),
                    location = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_chaves_idempotencia", x => new { x.usuario_id, x.chave });
                    table.ForeignKey(
                        name: "fk_chaves_idempotencia_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "registros",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    obra_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_registros", x => x.id);
                    table.ForeignKey(
                        name: "fk_registros_obras_obra_id",
                        column: x => x.obra_id,
                        principalTable: "obras",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_registros_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ciclos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    registro_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    inicio_data = table.Column<DateOnly>(type: "date", nullable: true),
                    inicio_precisao = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    fim_data = table.Column<DateOnly>(type: "date", nullable: true),
                    fim_precisao = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    motivo_abandono = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    origem = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ciclos", x => x.id);
                    table.ForeignKey(
                        name: "fk_ciclos_registro_registro_id",
                        column: x => x.registro_id,
                        principalTable: "registros",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "eventos_status",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    registro_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    de = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    para = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_eventos_status", x => x.id);
                    table.ForeignKey(
                        name: "fk_eventos_status_ciclos_ciclo_id",
                        column: x => x.ciclo_id,
                        principalTable: "ciclos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_eventos_status_registro_registro_id",
                        column: x => x.registro_id,
                        principalTable: "registros",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_chaves_idempotencia_criada_em",
                table: "chaves_idempotencia",
                column: "criada_em");

            migrationBuilder.CreateIndex(
                name: "ix_ciclos_registro_id_numero",
                table: "ciclos",
                columns: new[] { "registro_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_eventos_status_ciclo_id",
                table: "eventos_status",
                column: "ciclo_id");

            migrationBuilder.CreateIndex(
                name: "ix_eventos_status_registro_id_em",
                table: "eventos_status",
                columns: new[] { "registro_id", "em" });

            migrationBuilder.CreateIndex(
                name: "ix_registros_obra_id",
                table: "registros",
                column: "obra_id");

            migrationBuilder.CreateIndex(
                name: "ix_registros_usuario_id_obra_id",
                table: "registros",
                columns: new[] { "usuario_id", "obra_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_registros_usuario_id_status",
                table: "registros",
                columns: new[] { "usuario_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "chaves_idempotencia");

            migrationBuilder.DropTable(
                name: "eventos_status");

            migrationBuilder.DropTable(
                name: "ciclos");

            migrationBuilder.DropTable(
                name: "registros");
        }
    }
}
