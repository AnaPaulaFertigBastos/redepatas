using Microsoft.EntityFrameworkCore;
using rede_patas_backend.Models;

namespace rede_patas_backend.Data;

internal static class AvistamentoMapping
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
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
}
