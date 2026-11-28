using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace rede_patas_backend.Migrations
{
    /// <inheritdoc />
    public partial class PersistenciaAnimaisGeografiaFotos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "ponto_id",
                table: "foto",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");
            migrationBuilder.AddColumn<string>(
                name: "municipio_codigo_ibge",
                table: "ponto_apoio",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "avistamento_id",
                table: "foto",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "manutencao_id",
                table: "foto",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "animal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cadastrado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    identificacao = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    descricao = table.Column<string>(type: "text", nullable: false),
                    situacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_animal", x => x.id);
                    table.ForeignKey(
                        name: "FK_animal_usuario_cadastrado_por_usuario_id",
                        column: x => x.cadastrado_por_usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "uf",
                columns: table => new
                {
                    sigla = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    nome = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_uf", x => x.sigla);
                });

            migrationBuilder.CreateTable(
                name: "municipio",
                columns: table => new
                {
                    codigo_ibge = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    nome = table.Column<string>(type: "text", nullable: false),
                    uf_sigla = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_municipio", x => x.codigo_ibge);
                    table.ForeignKey(
                        name: "FK_municipio_uf_uf_sigla",
                        column: x => x.uf_sigla,
                        principalTable: "uf",
                        principalColumn: "sigla",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "avistamento",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    animal_id = table.Column<Guid>(type: "uuid", nullable: true),
                    municipio_codigo_ibge = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    latitude = table.Column<decimal>(type: "numeric(9,6)", nullable: false),
                    longitude = table.Column<decimal>(type: "numeric(9,6)", nullable: false),
                    observacao = table.Column<string>(type: "text", nullable: false),
                    visto_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_avistamento", x => x.id);
                    table.CheckConstraint("CK_avistamento_latitude", "latitude BETWEEN -90 AND 90");
                    table.CheckConstraint("CK_avistamento_longitude", "longitude BETWEEN -180 AND 180");
                    table.ForeignKey(
                        name: "FK_avistamento_animal_animal_id",
                        column: x => x.animal_id,
                        principalTable: "animal",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_avistamento_municipio_municipio_codigo_ibge",
                        column: x => x.municipio_codigo_ibge,
                        principalTable: "municipio",
                        principalColumn: "codigo_ibge",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_avistamento_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ponto_apoio_municipio_codigo_ibge",
                table: "ponto_apoio",
                column: "municipio_codigo_ibge");

            migrationBuilder.CreateIndex(
                name: "IX_foto_avistamento_id",
                table: "foto",
                column: "avistamento_id");

            migrationBuilder.CreateIndex(
                name: "IX_foto_manutencao_id",
                table: "foto",
                column: "manutencao_id");

            migrationBuilder.AddCheckConstraint(
                name: "CK_foto_apenas_um_vinculo",
                table: "foto",
                sql: "(CASE WHEN ponto_id IS NOT NULL THEN 1 ELSE 0 END +CASE WHEN avistamento_id IS NOT NULL THEN 1 ELSE 0 END +CASE WHEN manutencao_id IS NOT NULL THEN 1 ELSE 0 END) = 1");

            migrationBuilder.CreateIndex(
                name: "IX_animal_cadastrado_por_usuario_id",
                table: "animal",
                column: "cadastrado_por_usuario_id");

            migrationBuilder.CreateIndex(
                name: "IX_avistamento_animal_id",
                table: "avistamento",
                column: "animal_id");

            migrationBuilder.CreateIndex(
                name: "IX_avistamento_municipio_codigo_ibge_visto_em",
                table: "avistamento",
                columns: new[] { "municipio_codigo_ibge", "visto_em" });

            migrationBuilder.CreateIndex(
                name: "IX_avistamento_usuario_id",
                table: "avistamento",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "IX_avistamento_visto_em",
                table: "avistamento",
                column: "visto_em");

            migrationBuilder.CreateIndex(
                name: "IX_municipio_uf_sigla",
                table: "municipio",
                column: "uf_sigla");

            migrationBuilder.AddForeignKey(
                name: "FK_foto_avistamento_avistamento_id",
                table: "foto",
                column: "avistamento_id",
                principalTable: "avistamento",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_foto_manutencao_ponto_manutencao_id",
                table: "foto",
                column: "manutencao_id",
                principalTable: "manutencao_ponto",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ponto_apoio_municipio_municipio_codigo_ibge",
                table: "ponto_apoio",
                column: "municipio_codigo_ibge",
                principalTable: "municipio",
                principalColumn: "codigo_ibge",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_foto_avistamento_avistamento_id",
                table: "foto");

            migrationBuilder.DropForeignKey(
                name: "FK_foto_manutencao_ponto_manutencao_id",
                table: "foto");

            migrationBuilder.DropForeignKey(
                name: "FK_ponto_apoio_municipio_municipio_codigo_ibge",
                table: "ponto_apoio");

            migrationBuilder.DropTable(
                name: "avistamento");

            migrationBuilder.DropTable(
                name: "animal");

            migrationBuilder.DropTable(
                name: "municipio");

            migrationBuilder.DropTable(
                name: "uf");

            migrationBuilder.DropIndex(
                name: "IX_ponto_apoio_municipio_codigo_ibge",
                table: "ponto_apoio");

            migrationBuilder.DropIndex(
                name: "IX_foto_avistamento_id",
                table: "foto");

            migrationBuilder.DropIndex(
                name: "IX_foto_manutencao_id",
                table: "foto");

            migrationBuilder.DropCheckConstraint(
                name: "CK_foto_apenas_um_vinculo",
                table: "foto");

            migrationBuilder.DropColumn(
                name: "municipio_codigo_ibge",
                table: "ponto_apoio");

            migrationBuilder.DropColumn(
                name: "avistamento_id",
                table: "foto");

            migrationBuilder.DropColumn(
                name: "manutencao_id",
                table: "foto");

            migrationBuilder.Sql(
                "DELETE FROM foto WHERE ponto_id IS NULL;");

            migrationBuilder.AlterColumn<Guid>(
                name: "ponto_id",
                table: "foto",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
