namespace rede_patas_backend.Models;

public class Avistamento
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid? AnimalId { get; set; }
    public Animal? Animal { get; set; }

    public string? MunicipioCodigoIbge { get; set; }
    public Municipio? Municipio { get; set; }

    public Guid UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;

    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }

    public string Observacao { get; set; } = "";

    public DateTime VistoEm { get; set; } = DateTime.UtcNow;
}
