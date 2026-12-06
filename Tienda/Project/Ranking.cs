using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudCode.Shared;
using Unity.Services.Leaderboards.Model;

namespace Tienda;

public static class ReglasRanking
{
    public static int PuestoVisual(int rangoDesdeCero) => Math.Max(0, rangoDesdeCero) + 1;
    public static string NivelPorTrofeos(int trofeos) => trofeos >= 200 ? "Oro" : trofeos >= 100 ? "Plata" : "Bronce";
    public static int InicioVecinos(int puestoDesdeCero, int vecinosPorLado) => Math.Max(0, puestoDesdeCero - Math.Max(0, vecinosPorLado));
    public static int LimiteVecinos(int total, int puestoDesdeCero, int vecinosPorLado) =>
        Math.Max(0, Math.Min(Math.Max(0, total) - InicioVecinos(puestoDesdeCero, vecinosPorLado),
            Math.Max(0, vecinosPorLado) * 2 + 1));
}

public sealed class PremioTemporada
{
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
    [JsonPropertyName("moneda")] public string Moneda { get; set; } = "";
    [JsonPropertyName("cantidad")] public int Cantidad { get; set; }
}

public sealed class ConfiguracionTemporada
{
    [JsonPropertyName("cierreUtc")] public string CierreUtc { get; set; } = "";
    [JsonPropertyName("premios")] public Dictionary<string, PremioTemporada> Premios { get; set; } = new();
}

public sealed class VistaTemporadaResultado
{
    [JsonPropertyName("clasificado")] public bool Clasificado { get; set; }
    [JsonPropertyName("puesto")] public int Puesto { get; set; }
    [JsonPropertyName("trofeos")] public int Trofeos { get; set; }
    [JsonPropertyName("nivel") ] public string Nivel { get; set; } = "Sin clasificar";
    [JsonPropertyName("premio")] public PremioTemporada? Premio { get; set; }
    [JsonPropertyName("cierreUtc")] public string CierreUtc { get; set; } = "";
    [JsonPropertyName("segundosRestantes")] public long SegundosRestantes { get; set; }
    [JsonPropertyName("horaServidorUtc")] public string HoraServidorUtc { get; set; } = "";
}

public sealed partial class CombateModule
{
    private const string LeaderboardTrofeos = "trofeos_dvsc";

    private async Task<int> PublicarTrofeosAsync(IExecutionContext context, int totalTrofeos)
    {
        try
        {
            var projectId = Guid.Parse(context.ProjectId);
            await _api.Leaderboards.AddLeaderboardPlayerScoreAsync(context, context.ServiceToken,
                projectId, LeaderboardTrofeos, context.PlayerId!, new AddLeaderboardScore(totalTrofeos));
            var score = await _api.Leaderboards.GetLeaderboardPlayerScoreAsync(context, context.ServiceToken,
                projectId, LeaderboardTrofeos, context.PlayerId!);
            return ReglasRanking.PuestoVisual(score.Data.Rank);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo publicar trofeos para {PlayerId}; el combate sí quedó guardado.", context.PlayerId);
            return 0;
        }
    }

    [CloudCodeFunction("VistaTemporada")]
    public async Task<VistaTemporadaResultado> VistaTemporada(IExecutionContext context)
    {
        var playerId = context.PlayerId;
        if (string.IsNullOrWhiteSpace(playerId)) throw new InvalidOperationException("Jugador no autenticado.");
        var configResponse = await _api.RemoteConfigSettings.AssignSettingsGetAsync(context, context.AccessToken,
            context.ProjectId, context.EnvironmentId, null!, new List<string> { "temporada" });
        var settings = configResponse.Data?.Configs?.Settings;
        var cfg = settings != null && settings.TryGetValue("temporada", out var value) && value != null
            ? LeerJson<ConfiguracionTemporada>(value) : new ConfiguracionTemporada();
        var now = DateTime.UtcNow;
        var result = new VistaTemporadaResultado
        {
            CierreUtc = cfg.CierreUtc,
            HoraServidorUtc = now.ToString("O", CultureInfo.InvariantCulture)
        };
        var cierre = DateTime.MinValue;
        try
        {
            var versions = await _api.Leaderboards.GetLeaderboardVersionsAsync(context, context.ServiceToken,
                Guid.Parse(context.ProjectId), LeaderboardTrofeos, 1);
            if (versions.Data.NextReset != default)
            {
                cierre = versions.Data.NextReset;
                result.CierreUtc = cierre.ToString("O", CultureInfo.InvariantCulture);
            }
        }
        catch (Exception ex)
        {
            // Some responses omit `results` until the first archived version.
            _logger.LogWarning(ex, "No se pudo leer el reset; se usa el cierre UTC de Remote Config.");
        }
        if (cierre == DateTime.MinValue && DateTime.TryParse(cfg.CierreUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out cierre)) { }
        if (cierre != DateTime.MinValue)
            result.SegundosRestantes = Math.Max(0, (long)(cierre - now).TotalSeconds);

        try
        {
            var score = await _api.Leaderboards.GetLeaderboardPlayerScoreAsync(context, context.ServiceToken,
                Guid.Parse(context.ProjectId), LeaderboardTrofeos, playerId);
            result.Clasificado = true;
            result.Puesto = ReglasRanking.PuestoVisual(score.Data.Rank);
            result.Trofeos = (int)score.Data.Score;
            result.Nivel = ReglasRanking.NivelPorTrofeos(result.Trofeos);
            if (cfg.Premios.TryGetValue(result.Nivel, out var premio)) result.Premio = premio;
        }
        catch (ApiException ex) when ((int)ex.Response.StatusCode == 404)
        {
            result.Clasificado = false;
        }
        return result;
    }
}
