using Clio.Domain.Contas;
using Clio.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Clio.Infrastructure;

/// <summary>
/// O calendário da pessoa: "hoje" e "este ano" no fuso do perfil (docs/10 §3.4). Datas de início
/// e término já são guardadas como datas do calendário dela, então só o "agora" precisa de fuso.
/// </summary>
public sealed class Calendario(ClioDbContext db, TimeProvider relogio)
{
    public async Task<DateOnly> HojeAsync(Guid usuarioId, CancellationToken ct)
    {
        var fuso = await db.Perfis.Where(p => p.UsuarioId == usuarioId).Select(p => p.FusoHorario).SingleOrDefaultAsync(ct);
        return Hoje(fuso, relogio.GetUtcNow());
    }

    /// <summary>Fuso desconhecido cai no padrão do perfil.</summary>
    public static DateOnly Hoje(string? fuso, DateTimeOffset agora)
    {
        if (fuso is null || !TimeZoneInfo.TryFindSystemTimeZoneById(fuso, out var zona))
        {
            zona = TimeZoneInfo.FindSystemTimeZoneById(Perfil.FusoPadrao);
        }

        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(agora, zona).DateTime);
    }
}
