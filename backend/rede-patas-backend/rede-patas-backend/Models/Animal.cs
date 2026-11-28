namespace rede_patas_backend.Models;

public class Animal
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CadastradoPorUsuarioId { get; set; }
    public Usuario CadastradoPorUsuario { get; set; } = null!;

    public string Identificacao { get; set; } = "";
    public string Descricao { get; set; } = "";
    public string Situacao { get; set; } = "ativo";

    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public List<Avistamento> Avistamentos { get; set; } = [];
}
