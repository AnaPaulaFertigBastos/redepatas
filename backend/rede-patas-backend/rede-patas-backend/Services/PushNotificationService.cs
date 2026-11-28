using FirebaseAdmin.Messaging;
using Microsoft.EntityFrameworkCore;
using rede_patas_backend.Data;

namespace rede_patas_backend.Services;

public class PushNotificationService(ApiContext db)
{
    private readonly FirebaseMessaging _messaging =
        FirebaseMessaging.GetMessaging(FirebaseAdmin.FirebaseApp.DefaultInstance);

    public async Task<string> SendToTokenAsync(
        string token,
        string title,
        string body,
        IReadOnlyDictionary<string, string>? data = null)
    {
        var message = new Message
        {
            Token = token,
            Notification = new Notification
            {
                Title = title,
                Body = body
            },
            Data = data
        };

        return await _messaging.SendAsync(message);
    }

    public async Task<int> SendToUserAsync(
        Guid userId,
        string title,
        string body,
        IReadOnlyDictionary<string, string>? data = null)
    {
        var tokens = await db.PushDevices
            .AsNoTracking()
            .Where(d => d.UsuarioId == userId)
            .Select(d => d.Token)
            .ToListAsync();

        var sent = 0;

        foreach (var token in tokens)
        {
            try
            {
                await SendToTokenAsync(token, title, body, data);
                sent++;
            }
            catch (FirebaseMessagingException ex)
            {
                Console.WriteLine(
                    $"Falha ao enviar push para dispositivo: {ex.Message}"
                );
            }
        }

        return sent;
    }
}
