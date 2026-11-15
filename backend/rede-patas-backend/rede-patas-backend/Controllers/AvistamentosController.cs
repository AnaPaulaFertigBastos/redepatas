using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using rede_patas_backend.Data;
using rede_patas_backend.Models;

namespace rede_patas_backend.Controllers;

[ApiController]
[Route("api/avistamentos")]
[EnableRateLimiting("fixed")]
public class AvistamentosController(ApiContext db, IWebHostEnvironment environment) : ControllerBase
{
    public record CreateSightingRequest(string? Name, string? Description, decimal? Latitude,
        decimal? Longitude, DateTimeOffset? LastSeen, string? PhotoBase64);

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var sightings = await db.Avistamentos.AsNoTracking().Include(a => a.Fotos)
            .OrderByDescending(a => a.VistoEm).ThenByDescending(a => a.Id).Take(500).ToListAsync();
        return Ok(sightings.Select(SightingResponse));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id)
    {
        var sighting = await db.Avistamentos.AsNoTracking().Include(a => a.Fotos)
            .SingleOrDefaultAsync(a => a.Id == id);
        return sighting is null ? NotFound() : Ok(SightingResponse(sighting));
    }

    [Authorize]
    [HttpPost]
    [RequestSizeLimit(7_100_000)]
    public async Task<IActionResult> Create(CreateSightingRequest request)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ||
            !await db.Usuarios.AnyAsync(u => u.Id == userId && u.Status == "ativo"))
            return Unauthorized();

        var name = request.Name?.Trim() ?? "";
        var description = request.Description?.Trim() ?? "";
        var now = DateTime.UtcNow;
        if (name.Length is < 2 or > 150 || description.Length is < 2 or > 2000 ||
            request.Latitude is null or < -90 or > 90 || request.Longitude is null or < -180 or > 180 ||
            request.LastSeen is null || request.LastSeen.Value.UtcDateTime > now ||
            request.LastSeen.Value.UtcDateTime < DateTime.UnixEpoch)
            return BadRequest(new { message = "Confira nome, descrição, coordenadas e data do avistamento (não pode ser futura)." });

        var photoError = PhotoUpload.Decode(request.PhotoBase64, out var image, out var extension);
        if (photoError is not null) return BadRequest(new { message = photoError });

        var sighting = new Avistamento {
            CriadoPorUsuarioId = userId, Nome = name, Descricao = description,
            Latitude = request.Latitude.Value, Longitude = request.Longitude.Value,
            VistoEm = request.LastSeen.Value.UtcDateTime, CriadoEm = now
        };
        string? filePath = null;
        try
        {
            if (image is not null)
            {
                var uploadDir = Path.Combine(environment.ContentRootPath, "wwwroot", "uploads", "avistamentos");
                Directory.CreateDirectory(uploadDir);
                var fileName = $"{Guid.NewGuid():N}{extension}";
                filePath = Path.Combine(uploadDir, fileName);
                await System.IO.File.WriteAllBytesAsync(filePath, image);
                sighting.Fotos.Add(new FotoAvistamento {
                    EnviadoPorUsuarioId = userId, UrlArquivo = $"/uploads/avistamentos/{fileName}", CriadaEm = now
                });
            }
            db.Avistamentos.Add(sighting);
            await db.SaveChangesAsync();
        }
        catch
        {
            if (filePath is not null && System.IO.File.Exists(filePath)) System.IO.File.Delete(filePath);
            throw;
        }
        return CreatedAtAction(nameof(Get), new { id = sighting.Id }, SightingResponse(sighting));
    }

    private static object SightingResponse(Avistamento sighting) => new {
        id = sighting.Id, name = sighting.Nome, description = sighting.Descricao,
        latitude = sighting.Latitude, longitude = sighting.Longitude,
        lastSeen = sighting.VistoEm, createdAt = sighting.CriadoEm,
        photoUrl = sighting.Fotos.FirstOrDefault()?.UrlArquivo
    };
}
