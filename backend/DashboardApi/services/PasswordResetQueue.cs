using System.Threading.Channels;

namespace DashboardApi.Services;

public record PasswordResetRequest(string Email, string? RequestedFromIp);

// Cola en memoria entre POST api/auth/forgot-password y PasswordResetWorker. El endpoint solo
// encola y responde enseguida, así:
//  - un correo activo tarda lo mismo que uno no registrado (enviar el correo lleva segundos y
//    delataría cuáles existen);
//  - no deja al usuario esperando al servidor SMTP.
// Si la API se reinicia, lo pendiente se pierde: el usuario vuelve a pedir el enlace.
public class PasswordResetQueue
{
    // Con el límite de 10 peticiones por minuto por IP no debería llenarse; si pasa, se descarta.
    private const int Capacity = 100;

    private readonly Channel<PasswordResetRequest> _channel = Channel.CreateBounded<PasswordResetRequest>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.Wait, SingleReader = true });

    private readonly ILogger<PasswordResetQueue> _logger;

    public PasswordResetQueue(ILogger<PasswordResetQueue> logger)
    {
        _logger = logger;
    }

    // No bloquea: con la cola llena (TryWrite = false) la solicitud se descarta.
    public void Enqueue(PasswordResetRequest request)
    {
        if (!_channel.Writer.TryWrite(request))
            _logger.LogWarning("Cola de recuperación de contraseña llena: se descartó una solicitud.");
    }

    public IAsyncEnumerable<PasswordResetRequest> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}

// Atiende la cola de una solicitud a la vez, cada una con su propio scope (DbContext nuevo).
public class PasswordResetWorker : BackgroundService
{
    private readonly PasswordResetQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PasswordResetWorker> _logger;

    public PasswordResetWorker(
        PasswordResetQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<PasswordResetWorker> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var request in _queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<IPasswordResetService>();
                await service.RequestAsync(request.Email, request.RequestedFromIp, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // Una excepción sin atrapar en un BackgroundService detiene la API entera (.NET 8).
                _logger.LogError(ex, "Falló una solicitud de recuperación de contraseña.");
            }
        }
    }
}
