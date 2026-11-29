using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using rede_patas_backend.Data;
using rede_patas_backend.Services;

namespace rede_patas_backend.Controllers;

[ApiController, Authorize, EnableRateLimiting("fixed")]
[Route("api/me/push-devices")]
public class PushDevicesController(
    ApiContext db,
    PushNotificationService push
) : ControllerBase
{
    private async Task<Guid?> ActiveUser()
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return null;

        return await db.Usuarios.AnyAsync(u => u.Id == id && u.Status == "ativo")
            ? id
            : null;
    }

    public record PushDeviceRequest(string? Token, string? Platform);

    [HttpPut]
    public async Task<IActionResult> Register(PushDeviceRequest request)
    {
        var user = await ActiveUser();
        if (user is null) return Unauthorized();

        var token = request.Token?.Trim();
        var platform = request.Platform?.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(token) || token.Length > 500)
            return BadRequest(new { message = "Token Firebase inválido." });

        if (platform is not ("android" or "ios" or "web"))
            return BadRequest(new { message = "Plataforma inválida." });

        var now = DateTime.UtcNow;

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO push_device
                (id, usuario_id, token, plataforma, criado_em, atualizado_em)
            VALUES
                ({Guid.NewGuid()}, {user.Value}, {token}, {platform}, {now}, {now})
            ON CONFLICT (token)
            DO UPDATE SET
                usuario_id = EXCLUDED.usuario_id,
                plataforma = EXCLUDED.plataforma,
                atualizado_em = EXCLUDED.atualizado_em
            """);

        return NoContent();
    }

    [HttpDelete]
    public async Task<IActionResult> Unregister(PushDeviceRequest request)
    {
        var user = await ActiveUser();
        if (user is null) return Unauthorized();

        var token = request.Token?.Trim();

        if (string.IsNullOrWhiteSpace(token) || token.Length > 500)
            return BadRequest(new { message = "Token Firebase inválido." });

        await db.PushDevices
            .Where(d => d.UsuarioId == user.Value && d.Token == token)
            .ExecuteDeleteAsync();

        return NoContent();
    }

    [HttpPost("test")]
    public async Task<IActionResult> TestNotification()
    {
        var user = await ActiveUser();
        if (user is null) return Unauthorized();

        var sent = await push.SendToUserAsync(
            user.Value,
            "RedePatas",
            "Ótimo! As notificações do RedePatas estão funcionando."
        );

        if (sent == 0)
            return NotFound(new { message = "Nenhum dispositivo recebeu a notificação." });

        return Ok(new { message = "Notificação enviada.", devices = sent });
    }
}
