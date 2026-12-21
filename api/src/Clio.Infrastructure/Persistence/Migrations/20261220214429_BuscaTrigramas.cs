using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BuscaTrigramas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_pessoas_nome_normalizado",
                table: "pessoas");

            migrationBuilder.CreateIndex(
                name: "ix_pessoas_nome_normalizado",
                table: "pessoas",
                column: "nome_normalizado")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_obras_titulo_normalizado",
                table: "obras",
                column: "titulo_normalizado")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_obras_titulo_original_normalizado",
                table: "obras",
                column: "titulo_original_normalizado")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_pessoas_nome_normalizado",
                table: "pessoas");

            migrationBuilder.DropIndex(
                name: "ix_obras_titulo_normalizado",
                table: "obras");

            migrationBuilder.DropIndex(
                name: "ix_obras_titulo_original_normalizado",
                table: "obras");

            migrationBuilder.CreateIndex(
                name: "ix_pessoas_nome_normalizado",
                table: "pessoas",
                column: "nome_normalizado");
        }
    }
}
