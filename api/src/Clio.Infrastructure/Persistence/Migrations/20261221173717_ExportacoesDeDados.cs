using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExportacoesDeDados : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "exportacoes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pedida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    pronta_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expira_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    arquivo = table.Column<byte[]>(type: "bytea", nullable: true),
                    tamanho = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exportacoes", x => x.id);
                    table.ForeignKey(
                        name: "fk_exportacoes_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_exportacoes_expira_em",
                table: "exportacoes",
                column: "expira_em");

            migrationBuilder.CreateIndex(
                name: "ix_exportacoes_usuario_id_pedida_em",
                table: "exportacoes",
                columns: new[] { "usuario_id", "pedida_em" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exportacoes");
        }
    }
}
