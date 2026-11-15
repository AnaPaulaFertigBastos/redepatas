using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using rede_patas_backend.Data;
using rede_patas_backend.Models;

namespace rede_patas_backend.Controllers;

[ApiController]
[Route("api/pontos")]
[EnableRateLimiting("fixed")]
public class PontosController(ApiContext db, IWebHostEnvironment environment) : ControllerBase
{
    private static readonly HashSet<string> AllowedResources = ["water", "food", "shelter", "other"];

    public record CreatePointRequest(string? Name, string? Description, decimal Latitude,
        decimal Longitude, string? Address, string? Schedule, string? Maintainer,
        int AnimalCount, List<string>? Resources, string? PhotoBase64);

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var points = await db.PontosApoio.AsNoTracking().Include(p => p.Recursos)
            .Include(p => p.Fotos).OrderByDescending(p => p.CriadoEm).Take(500).ToListAsync();
        return Ok(points.Select(PointResponse));
    }

    [Authorize]
    [HttpPost]
    [RequestSizeLimit(7_100_000)]
    public async Task<IActionResult> Create(CreatePointRequest request)
    {
        var name = request.Name?.Trim() ?? "";
        var description = request.Description?.Trim() ?? "";
        var address = request.Address?.Trim() ?? "";
        var schedule = request.Schedule?.Trim() ?? "";
        var maintainer = request.Maintainer?.Trim() ?? "";
        var resources = request.Resources?.Distinct(StringComparer.Ordinal).ToList() ?? [];
        if (name.Length is < 2 or > 150 || description.Length is < 2 or > 2000 ||
            address.Length > 250 || schedule.Length > 150 || maintainer.Length > 150 ||
            request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180 ||
            request.AnimalCount < 0 || resources.Count == 0 || resources.Any(r => !AllowedResources.Contains(r)))
            return BadRequest(new { message = "Confira os campos, as coordenadas e os recursos do ponto." });

        var photoError = PhotoUpload.Decode(request.PhotoBase64, out var image, out var extension);
        if (photoError is not null) return BadRequest(new { message = photoError });

        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ||
            !await db.Usuarios.AnyAsync(u => u.Id == userId && u.Status == "ativo"))
            return Unauthorized();
        var now = DateTime.UtcNow;
        var point = new PontoApoio {
            CriadoPorUsuarioId = userId, Nome = name, Descricao = description,
            Latitude = request.Latitude, Longitude = request.Longitude,
            ReferenciaEndereco = address, FrequenciaAbastecimento = schedule,
            ResponsavelInformado = maintainer, QuantidadeAnimaisEstimada = request.AnimalCount,
            CriadoEm = now, AtualizadoEm = now,
            Recursos = resources.Select(r => new PontoRecurso { RecursoCodigo = r, Situacao = "disponivel" }).ToList()
        };
        string? filePath = null;
        try
        {
            if (image is not null)
            {
                var uploadDir = Path.Combine(environment.ContentRootPath, "wwwroot", "uploads", "pontos");
                Directory.CreateDirectory(uploadDir);
                var fileName = $"{Guid.NewGuid():N}{extension}";
                filePath = Path.Combine(uploadDir, fileName);
                await System.IO.File.WriteAllBytesAsync(filePath, image);
                point.Fotos.Add(new FotoPonto { EnviadoPorUsuarioId = userId,
                    UrlArquivo = $"/uploads/pontos/{fileName}", CriadaEm = now });
            }
            db.PontosApoio.Add(point);
            await db.SaveChangesAsync();
        }
        catch
        {
            if (filePath is not null && System.IO.File.Exists(filePath)) System.IO.File.Delete(filePath);
            throw;
        }
        return Created($"/api/pontos/{point.Id}", PointResponse(point));
    }

    private static object PointResponse(PontoApoio point) => new {
        id = point.Id, name = point.Nome, description = point.Descricao,
        latitude = point.Latitude, longitude = point.Longitude,
        address = point.ReferenciaEndereco, schedule = point.FrequenciaAbastecimento,
        maintainer = point.ResponsavelInformado, animalCount = point.QuantidadeAnimaisEstimada,
        status = point.SituacaoGeral, updatedAt = point.AtualizadoEm,
        resources = point.Recursos.Select(r => r.RecursoCodigo).ToArray(),
        photoUrl = point.Fotos.FirstOrDefault()?.UrlArquivo
    };
}
