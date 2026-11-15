using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using rede_patas_backend.Data;
using rede_patas_backend.Models;

namespace rede_patas_backend.Migrations;

[DbContext(typeof(ApiContext))]
[Migration("202611120001_Avistamentos")]
public class Avistamentos : Migration
{
    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "10.0.14").HasAnnotation("Relational:MaxIdentifierLength", 63);
        NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);
        BuildSightingsModel(modelBuilder);
    }

    internal static void BuildSightingsModel(ModelBuilder modelBuilder)
    {
        ParticipacaoPontos.BuildParticipationModel(modelBuilder);
        var sighting = modelBuilder.Entity<Avistamento>();
        sighting.ToTable("avistamento", t => {
            t.HasCheckConstraint("CK_avistamento_latitude", "latitude BETWEEN -90 AND 90");
            t.HasCheckConstraint("CK_avistamento_longitude", "longitude BETWEEN -180 AND 180");
        });
        sighting.HasKey(a => a.Id);
        sighting.Property(a => a.Id).HasColumnName("id");
        sighting.Property(a => a.CriadoPorUsuarioId).HasColumnName("criado_por_usuario_id");
        sighting.HasOne<Usuario>().WithMany().HasForeignKey(a => a.CriadoPorUsuarioId).OnDelete(DeleteBehavior.Restrict);
        sighting.HasIndex(a => a.CriadoPorUsuarioId);
        sighting.Property(a => a.Nome).HasColumnName("nome").HasMaxLength(150).IsRequired();
        sighting.Property(a => a.Descricao).HasColumnName("descricao").HasMaxLength(2000).IsRequired();
        sighting.Property(a => a.Latitude).HasColumnName("latitude").HasColumnType("numeric(9,6)");
        sighting.Property(a => a.Longitude).HasColumnName("longitude").HasColumnType("numeric(9,6)");
        sighting.Property(a => a.VistoEm).HasColumnName("visto_em");
        sighting.Property(a => a.CriadoEm).HasColumnName("criado_em");
        sighting.HasIndex(a => new { a.VistoEm, a.Id });

        var photo = modelBuilder.Entity<FotoAvistamento>();
        photo.ToTable("foto_avistamento");
        photo.HasKey(f => f.Id);
        photo.Property(f => f.Id).HasColumnName("id");
        photo.Property(f => f.AvistamentoId).HasColumnName("avistamento_id");
        photo.Property(f => f.EnviadoPorUsuarioId).HasColumnName("enviado_por_usuario_id");
        photo.Property(f => f.UrlArquivo).HasColumnName("url_arquivo").HasMaxLength(500).IsRequired();
        photo.Property(f => f.CriadaEm).HasColumnName("criada_em");
        photo.HasIndex(f => f.AvistamentoId);
        photo.HasIndex(f => f.EnviadoPorUsuarioId);
        photo.HasOne(f => f.Avistamento).WithMany(a => a.Fotos).HasForeignKey(f => f.AvistamentoId).OnDelete(DeleteBehavior.Cascade);
        photo.HasOne<Usuario>().WithMany().HasForeignKey(f => f.EnviadoPorUsuarioId).OnDelete(DeleteBehavior.Restrict);
    }

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE avistamento (
            id uuid PRIMARY KEY,
            criado_por_usuario_id uuid NOT NULL REFERENCES usuario(id) ON DELETE RESTRICT,
            nome varchar(150) NOT NULL,
            descricao varchar(2000) NOT NULL,
            latitude numeric(9,6) NOT NULL,
            longitude numeric(9,6) NOT NULL,
            visto_em timestamptz NOT NULL,
            criado_em timestamptz NOT NULL,
            CONSTRAINT "CK_avistamento_latitude" CHECK (latitude BETWEEN -90 AND 90),
            CONSTRAINT "CK_avistamento_longitude" CHECK (longitude BETWEEN -180 AND 180)
        );
        CREATE INDEX "IX_avistamento_criado_por_usuario_id" ON avistamento(criado_por_usuario_id);
        CREATE INDEX "IX_avistamento_visto_em_id" ON avistamento(visto_em, id);
        CREATE TABLE foto_avistamento (
            id uuid PRIMARY KEY,
            avistamento_id uuid NOT NULL REFERENCES avistamento(id) ON DELETE CASCADE,
            enviado_por_usuario_id uuid NOT NULL REFERENCES usuario(id) ON DELETE RESTRICT,
            url_arquivo varchar(500) NOT NULL,
            criada_em timestamptz NOT NULL
        );
        CREATE INDEX "IX_foto_avistamento_avistamento_id" ON foto_avistamento(avistamento_id);
        CREATE INDEX "IX_foto_avistamento_enviado_por_usuario_id" ON foto_avistamento(enviado_por_usuario_id);
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TABLE foto_avistamento; DROP TABLE avistamento;");
}
