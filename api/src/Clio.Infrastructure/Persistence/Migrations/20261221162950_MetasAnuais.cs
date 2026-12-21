using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MetasAnuais : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "metas",
                columns: table => new
                {
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ano = table.Column<int>(type: "integer", nullable: false),
                    acervo = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    alvo = table.Column<int>(type: "integer", nullable: false),
                    atualizada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_metas", x => new { x.usuario_id, x.ano, x.acervo });
                    table.CheckConstraint("ck_metas_alvo", "alvo BETWEEN 1 AND 1000");
                    table.ForeignKey(
                        name: "fk_metas_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "metas");
        }
    }
}
