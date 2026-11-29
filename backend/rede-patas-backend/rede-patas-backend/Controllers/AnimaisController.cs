using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using rede_patas_backend.Data;
using rede_patas_backend.Models;

namespace rede_patas_backend.Controllers;

[ApiController]
[Route("api/animais")]
[EnableRateLimiting("fixed")]
public class AnimaisController(ApiContext db, IWebHostEnvironment environment) : ControllerBase
{
    public record CreateAnimalRequest(
        string? Name,
        string? Description,
        decimal Latitude,
        decimal Longitude,
        string? Observation,
        string? PhotoBase64
    );

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var animals = await db.Animais
            .AsNoTracking()
            .Include(a => a.Avistamentos)
            .OrderByDescending(a => a.CriadoEm)
            .Take(500)
            .ToListAsync();

        var latestSightings = animals
            .Where(a => a.Avistamentos.Count > 0)
            .Select(a => a.Avistamentos
                .OrderByDescending(s => s.VistoEm)
                .First())
            .ToList();

        var sightingIds = latestSightings.Select(s => s.Id).ToList();

        var photos = await db.FotosPonto
            .AsNoTracking()
            .Where(f => f.AvistamentoId.HasValue &&
                        sightingIds.Contains(f.AvistamentoId.Value))
            .ToListAsync();

        var photoUrls = photos
            .GroupBy(f => f.AvistamentoId!.Value)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(f => f.CriadaEm)
                    .First().UrlArquivo
            );

        var result = animals
            .Where(a => a.Avistamentos.Count > 0)
            .Select(a =>
            {
                var sighting = a.Avistamentos
                    .OrderByDescending(s => s.VistoEm)
                    .First();

                return new
                {
                    id = a.Id,
                    name = a.Identificacao,
                    description = a.Descricao,
                    latitude = sighting.Latitude,
                    longitude = sighting.Longitude,
                    lastSeen = sighting.VistoEm,
                    photoUrl = photoUrls.GetValueOrDefault(sighting.Id)
                };
            });

        return Ok(result);
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Create(CreateAnimalRequest request)
    {
        var name = request.Name?.Trim() ?? "";
        var description = request.Description?.Trim() ?? "";
        var observation = request.Observation?.Trim() ?? "";

        if (name.Length is < 2 or > 150 ||
            description.Length is < 2 or > 2000 ||
            observation.Length > 2000 ||
            request.Latitude is < -90 or > 90 ||
            request.Longitude is < -180 or > 180)
        {
            return BadRequest(new
            {
                message = "Confira a identificação, descrição e coordenadas do animal."
            });
        }

        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ||
            !await db.Usuarios.AnyAsync(u => u.Id == userId && u.Status == "ativo"))
        {
            return Unauthorized();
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

        var animal = new Animal
        {
            CadastradoPorUsuarioId = userId,
            Identificacao = name,
            Descricao = description,
            Situacao = "ativo",
            CriadoEm = now
        };

        var sighting = new Avistamento
        {
            Animal = animal,
            UsuarioId = userId,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Observacao = observation,
            VistoEm = now
        };

        animal.Avistamentos.Add(sighting);

        string? filePath = null;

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

                await System.IO.File.WriteAllBytesAsync(filePath, image);

                db.FotosPonto.Add(new FotoPonto
                {
                    Avistamento = sighting,
                    EnviadoPorUsuarioId = userId,
                    UrlArquivo = $"/uploads/avistamentos/{fileName}",
                    CriadaEm = now
                });
            }

            db.Animais.Add(animal);
            await db.SaveChangesAsync();
        }
        catch
        {
            if (filePath is not null && System.IO.File.Exists(filePath))
                System.IO.File.Delete(filePath);

            throw;
        }

        var photoUrl = image is null
            ? null
            : db.FotosPonto.Local
                .First(f => f.AvistamentoId == sighting.Id ||
                            f.Avistamento == sighting)
                .UrlArquivo;

        return Created(
            $"/api/animais/{animal.Id}",
            new
            {
                id = animal.Id,
                name = animal.Identificacao,
                description = animal.Descricao,
                latitude = sighting.Latitude,
                longitude = sighting.Longitude,
                lastSeen = sighting.VistoEm,
                photoUrl
            }
        );
    }
}
