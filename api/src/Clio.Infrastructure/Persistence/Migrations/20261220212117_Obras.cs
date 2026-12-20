using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Clio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Obras : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "generos",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    slug = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_generos", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "obras",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    titulo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    titulo_original = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ano = table.Column<int>(type: "integer", nullable: true),
                    sinopse = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    total_paginas = table.Column<int>(type: "integer", nullable: true),
                    duracao_min = table.Column<int>(type: "integer", nullable: true),
                    situacao_publicacao = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    status_validacao = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    criada_por = table.Column<Guid>(type: "uuid", nullable: true),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    titulo_normalizado = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    titulo_original_normalizado = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_obras", x => x.id);
                    table.ForeignKey(
                        name: "fk_obras_usuarios_criada_por",
                        column: x => x.criada_por,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "pessoas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    nome_normalizado = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pessoas", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "obra_generos",
                columns: table => new
                {
                    generos_id = table.Column<int>(type: "integer", nullable: false),
                    obra_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_obra_generos", x => new { x.generos_id, x.obra_id });
                    table.ForeignKey(
                        name: "fk_obra_generos_generos_generos_id",
                        column: x => x.generos_id,
                        principalTable: "generos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_obra_generos_obras_obra_id",
                        column: x => x.obra_id,
                        principalTable: "obras",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "obra_ids_externos",
                columns: table => new
                {
                    fonte = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    valor = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    obra_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_obra_ids_externos", x => new { x.obra_id, x.fonte, x.valor });
                    table.ForeignKey(
                        name: "fk_obra_ids_externos_obras_obra_id",
                        column: x => x.obra_id,
                        principalTable: "obras",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "temporadas",
                columns: table => new
                {
                    numero = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    obra_id = table.Column<Guid>(type: "uuid", nullable: false),
                    titulo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    total_episodios = table.Column<int>(type: "integer", nullable: false),
                    duracao_media_episodio_min = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_temporadas", x => new { x.obra_id, x.numero });
                    table.ForeignKey(
                        name: "fk_temporadas_obras_obra_id",
                        column: x => x.obra_id,
                        principalTable: "obras",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "obra_creditos",
                columns: table => new
                {
                    pessoa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    papel = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    obra_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ordem = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_obra_creditos", x => new { x.obra_id, x.pessoa_id, x.papel });
                    table.ForeignKey(
                        name: "fk_obra_creditos_obras_obra_id",
                        column: x => x.obra_id,
                        principalTable: "obras",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_obra_creditos_pessoas_pessoa_id",
                        column: x => x.pessoa_id,
                        principalTable: "pessoas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "generos",
                columns: new[] { "id", "nome", "slug" },
                values: new object[,]
                {
                    { 1, "Ação", "acao" },
                    { 2, "Animação", "animacao" },
                    { 3, "Aventura", "aventura" },
                    { 4, "Biografia", "biografia" },
                    { 5, "Comédia", "comedia" },
                    { 6, "Crime", "crime" },
                    { 7, "Documentário", "documentario" },
                    { 8, "Drama", "drama" },
                    { 9, "Fantasia", "fantasia" },
                    { 10, "Ficção científica", "ficcao-cientifica" },
                    { 11, "Filosofia", "filosofia" },
                    { 12, "Guerra", "guerra" },
                    { 13, "História", "historia" },
                    { 14, "Infantil", "infantil" },
                    { 15, "Mistério", "misterio" },
                    { 16, "Musical", "musical" },
                    { 17, "Não-ficção", "nao-ficcao" },
                    { 18, "Poesia", "poesia" },
                    { 19, "Romance", "romance" },
                    { 20, "Suspense", "suspense" },
                    { 21, "Terror", "terror" },
                    { 22, "Faroeste", "western" },
                    { 23, "Mitologia", "mitologia" },
                    { 24, "Jovem adulto", "jovem-adulto" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_generos_slug",
                table: "generos",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_obra_creditos_pessoa_id",
                table: "obra_creditos",
                column: "pessoa_id");

            migrationBuilder.CreateIndex(
                name: "ix_obra_generos_obra_id",
                table: "obra_generos",
                column: "obra_id");

            migrationBuilder.CreateIndex(
                name: "ix_obra_ids_externos_fonte_valor",
                table: "obra_ids_externos",
                columns: new[] { "fonte", "valor" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_obras_criada_por",
                table: "obras",
                column: "criada_por");

            migrationBuilder.CreateIndex(
                name: "ix_obras_tipo_titulo_normalizado",
                table: "obras",
                columns: new[] { "tipo", "titulo_normalizado" });

            migrationBuilder.CreateIndex(
                name: "ix_obras_tipo_titulo_original_normalizado",
                table: "obras",
                columns: new[] { "tipo", "titulo_original_normalizado" });

            migrationBuilder.CreateIndex(
                name: "ix_pessoas_nome_normalizado",
                table: "pessoas",
                column: "nome_normalizado");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "obra_creditos");

            migrationBuilder.DropTable(
                name: "obra_generos");

            migrationBuilder.DropTable(
                name: "obra_ids_externos");

            migrationBuilder.DropTable(
                name: "temporadas");

            migrationBuilder.DropTable(
                name: "pessoas");

            migrationBuilder.DropTable(
                name: "generos");

            migrationBuilder.DropTable(
                name: "obras");
        }
    }
}
