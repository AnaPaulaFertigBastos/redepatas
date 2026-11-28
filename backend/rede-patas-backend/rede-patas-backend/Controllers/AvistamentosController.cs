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
[HttpGet]
public async Task<IActionResult> List()
{
    var sightings = await db.Avistamentos
        .AsNoTracking()
        .OrderByDescending(s => s.VistoEm)
        .Take(500)
        .Select(s => new
        {
            id = s.Id,
            animalId = s.AnimalId,
            animalName = s.Animal != null
                ? s.Animal.Identificacao
                : null,
            observation = s.Observacao,
            latitude = s.Latitude,
            longitude = s.Longitude,
            lastSeen = s.VistoEm,
            photoUrl = db.FotosPonto
                .Where(f => f.AvistamentoId == s.Id)
                .OrderByDescending(f => f.CriadaEm)
                .Select(f => f.UrlArquivo)
                .FirstOrDefault()
        })
        .ToListAsync();

    return Ok(sightings);
}
    public record CreateSightingRequest(
        Guid? AnimalId,
        decimal Latitude,
        decimal Longitude,
        string? Observation,
        string? MunicipioCodigoIbge,
        string? PhotoBase64
    );

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Create(CreateSightingRequest request)
    {
        var observation = request.Observation?.Trim() ?? "";
        var municipalityCode = request.MunicipioCodigoIbge?.Trim();

        if (request.Latitude is < -90 or > 90 ||
            request.Longitude is < -180 or > 180 ||
            observation.Length is < 2 or > 2000)
        {
            return BadRequest(new
            {
                message = "Confira as coordenadas e a observação do avistamento."
            });
        }

        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ||
            !await db.Usuarios.AnyAsync(u => u.Id == userId && u.Status == "ativo"))
        {
            return Unauthorized();
        }

        if (request.AnimalId.HasValue &&
            !await db.Animais.AnyAsync(a => a.Id == request.AnimalId.Value))
        {
            return BadRequest(new { message = "Animal não encontrado." });
        }

        if (!string.IsNullOrWhiteSpace(municipalityCode) &&
            !await db.Municipios.AnyAsync(m => m.CodigoIbge == municipalityCode))
        {
            return BadRequest(new { message = "Município não encontrado." });
        }

        byte[]? image = null;
        string? extension = null;

        if (request.PhotoBase64 is not null)
        {
            if (request.PhotoBase64.Length > 7_000_000)
                return BadRequest(new { message = "Foto muito grande." });

            try
            {
                image = Convert.FromBase64String(request.PhotoBase64);
            }
            catch (FormatException)
            {
                return BadRequest(new { message = "Foto inválida." });
            }

            if (image.Length > 5_000_000)
                return BadRequest(new { message = "Foto muito grande." });

            extension =
                image.AsSpan().StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }) ? ".jpg" :
                image.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47 }) ? ".png" :
                image.Length >= 12 &&
                image.AsSpan().StartsWith(new byte[] { 0x52, 0x49, 0x46, 0x46 }) &&
                image.AsSpan(8).StartsWith(new byte[] { 0x57, 0x45, 0x42, 0x50 }) ? ".webp" : null;

            if (extension is null)
                return BadRequest(new { message = "Use uma foto JPEG, PNG ou WebP." });
        }

        var now = DateTime.UtcNow;

        var sighting = new Avistamento
        {
            AnimalId = request.AnimalId,
            MunicipioCodigoIbge = string.IsNullOrWhiteSpace(municipalityCode)
                ? null
                : municipalityCode,
            UsuarioId = userId,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Observacao = observation,
            VistoEm = now
        };

        string? filePath = null;
        string? photoUrl = null;

        try
        {
            if (image is not null)
            {
                var uploadDir = Path.Combine(
                    environment.ContentRootPath,
                    "wwwroot",
                    "uploads",
                    "avistamentos"
                );

                Directory.CreateDirectory(uploadDir);

                var fileName = $"{Guid.NewGuid():N}{extension}";
                filePath = Path.Combine(uploadDir, fileName);
                photoUrl = $"/uploads/avistamentos/{fileName}";

                await System.IO.File.WriteAllBytesAsync(filePath, image);

                db.FotosPonto.Add(new FotoPonto
                {
                    Avistamento = sighting,
                    EnviadoPorUsuarioId = userId,
                    UrlArquivo = photoUrl,
                    CriadaEm = now
                });
            }

            db.Avistamentos.Add(sighting);
            await db.SaveChangesAsync();
        }
        catch
        {
            if (filePath is not null && System.IO.File.Exists(filePath))
                System.IO.File.Delete(filePath);

            throw;
        }

        return Created(
            $"/api/avistamentos/{sighting.Id}",
            new
            {
                id = sighting.Id,
                animalId = sighting.AnimalId,
                municipalityCode = sighting.MunicipioCodigoIbge,
                latitude = sighting.Latitude,
                longitude = sighting.Longitude,
                observation = sighting.Observacao,
                lastSeen = sighting.VistoEm,
                photoUrl
            }
        );
    }
}
