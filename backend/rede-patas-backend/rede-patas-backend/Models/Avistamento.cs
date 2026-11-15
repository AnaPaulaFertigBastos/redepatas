namespace rede_patas_backend.Models;

// Each record is an observation, not a deduplicated animal identity.
public class Avistamento
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CriadoPorUsuarioId { get; set; }
    public string Nome { get; set; } = "";
    public string Descricao { get; set; } = "";
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public DateTime VistoEm { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public List<FotoAvistamento> Fotos { get; set; } = [];
}

public class FotoAvistamento
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AvistamentoId { get; set; }
    public Avistamento Avistamento { get; set; } = null!;
    public Guid EnviadoPorUsuarioId { get; set; }
    public string UrlArquivo { get; set; } = "";
    public DateTime CriadaEm { get; set; } = DateTime.UtcNow;
}
