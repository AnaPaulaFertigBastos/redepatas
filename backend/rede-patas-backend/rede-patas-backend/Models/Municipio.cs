namespace rede_patas_backend.Models;

public class Municipio
{
    public string CodigoIbge { get; set; } = "";
    public string Nome { get; set; } = "";

    public string UfSigla { get; set; } = "";
    public UF UF { get; set; } = null!;
}