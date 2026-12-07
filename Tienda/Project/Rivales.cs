using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudCode.Shared;
using Unity.Services.CloudSave.Model;

namespace Tienda;

public sealed class DefensaPublica
{
    // Cloud Save genera Values con tipos dinámicos. El servidor solo necesita extraer
    // identificadores de equipo y deja como opacos los metadatos de presentación.
    [JsonPropertyName("equipo")] public List<object> Equipo { get; set; } = new();
    [JsonPropertyName("nivelCuenta")] public int NivelCuenta { get; set; } = 1;
}

public static class DefensaPublicaParser
{
    public static DefensaPublica? Parse(object value)
    {
        var json = value switch
        {
            string texto => texto,
            JsonElement elemento => elemento.GetRawText(),
            JsonDocument documento => documento.RootElement.GetRawText(),
            _ => value.ToString() ?? JsonSerializer.Serialize(value)
        };

        using var documentoDefensa = JsonDocument.Parse(json);
        var root = documentoDefensa.RootElement;
        if (root.ValueKind == JsonValueKind.String)
        {
            var inner = root.GetString();
            if (string.IsNullOrWhiteSpace(inner)) return null;
            using var anidado = JsonDocument.Parse(inner);
            root = anidado.RootElement.Clone();
        }
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("equipo", out var equipo) ||
            equipo.ValueKind != JsonValueKind.Array)
            return null;

        return new DefensaPublica
        {
            NivelCuenta = root.TryGetProperty("nivelCuenta", out var nivel) && nivel.TryGetInt32(out var parsedNivel) ? parsedNivel : 1,
            Equipo = equipo.EnumerateArray()
                .Select(item => (object)(item.ValueKind == JsonValueKind.String ? item.GetString() ?? "" : item.GetRawText()))
                .ToList()
        };
    }
}

public sealed class RivalPublico
{
    [JsonPropertyName("playerId")] public string PlayerId { get; set; } = "";
    [JsonPropertyName("nivel")] public int Nivel { get; set; }
}

public sealed class RespuestaBusquedaRival
{
    [JsonPropertyName("hubo")] public bool Hubo { get; set; }
    [JsonPropertyName("nivelSolicitante")] public int NivelSolicitante { get; set; }
    [JsonPropertyName("franjaFinal")] public int FranjaFinal { get; set; }
    [JsonPropertyName("nivelMinimo")] public int NivelMinimo { get; set; }
    [JsonPropertyName("nivelMaximo")] public int NivelMaximo { get; set; }
    [JsonPropertyName("candidatos")] public List<RivalPublico> Candidatos { get; set; } = new();
    [JsonPropertyName("consultas")] public int Consultas { get; set; }
    [JsonPropertyName("lecturasConsumidas")] public int LecturasConsumidas { get; set; }
    [JsonPropertyName("mensaje")] public string Mensaje { get; set; } = "";
}

/// <summary>Reglas deterministas de ampliación y filtrado del matchmaking.</summary>
public static class RivalesMatchmaking
{
    public static IReadOnlyList<int> Franjas { get; } = new[] { 2, 4, 6, 8, 10 };

    public static bool NecesitaAmpliar(int candidatos) => candidatos < 2;

    public static List<RivalPublico> ExcluirSolicitante(IEnumerable<RivalPublico> candidatos, string playerId) =>
        candidatos.Where(c => !string.Equals(c.PlayerId, playerId, StringComparison.Ordinal))
            .GroupBy(c => c.PlayerId, StringComparer.Ordinal)
            .Select(g => g.First())
            .ToList();
}

/// <summary>Consulta niveles y defensas de la clase Public. No acepta nivel ni playerId del cliente.</summary>
public sealed class RivalesModule
{
    private const string KeyNivel = "nivel";
    private const string KeyDefensa = "defensa";
    private const int MaxResultados = 100;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly IGameApiClient _api;
    private readonly ILogger<RivalesModule> _logger;

    public RivalesModule(IGameApiClient api, ILogger<RivalesModule> logger)
    {
        _api = api;
        _logger = logger;
    }

    [CloudCodeFunction("BuscarRival")]
    public async Task<RespuestaBusquedaRival> BuscarRival(IExecutionContext context)
    {
        var playerId = context.PlayerId;
        if (string.IsNullOrWhiteSpace(playerId))
            return new RespuestaBusquedaRival { Mensaje = "Jugador no autenticado." };

        var respuesta = new RespuestaBusquedaRival();
        try
        {
            // La lectura del nivel también se cuenta como una llamada de servicio.
            respuesta.Consultas++;
            var nivelResp = await _api.CloudSaveData.GetPublicItemsAsync(
                context, context.ServiceToken, context.ProjectId, playerId, new List<string> { KeyNivel });
            var itemNivel = nivelResp.Data?.Results?.FirstOrDefault(i => i.Key == KeyNivel);
            if (itemNivel?.Value == null || !TryInt(itemNivel.Value, out var nivel))
            {
                respuesta.Mensaje = "Publica primero tu llave nivel para buscar rivales.";
                return respuesta;
            }

            respuesta.NivelSolicitante = nivel;
            foreach (var franja in RivalesMatchmaking.Franjas)
            {
                var minimo = Math.Max(0, nivel - franja);
                var maximo = checked(nivel + franja);
                var query = new QueryIndexBody(new List<FieldFilter>
                {
                    new(KeyNivel, minimo, FieldFilter.OpEnum.GE, true),
                    new(KeyNivel, maximo, FieldFilter.OpEnum.LE, true)
                }, new List<string> { KeyDefensa, KeyNivel })
                {
                    Limit = MaxResultados
                };

                respuesta.Consultas++;
                var queryResp = await _api.CloudSaveData.QueryPublicPlayerDataAsync(
                    context, context.ServiceToken, context.ProjectId, query);
                var filas = queryResp.Data?.Results ?? new List<QueryIndexResponseResultsInner>();
                respuesta.LecturasConsumidas += filas.Count;
                var rivales = filas.Select(ConvertirCandidato)
                    .Where(c => c != null)
                    .Cast<RivalPublico>();
                respuesta.Candidatos = RivalesMatchmaking.ExcluirSolicitante(rivales, playerId);
                respuesta.FranjaFinal = franja;
                respuesta.NivelMinimo = minimo;
                respuesta.NivelMaximo = maximo;

                if (!RivalesMatchmaking.NecesitaAmpliar(respuesta.Candidatos.Count))
                    break;
            }

            respuesta.Hubo = respuesta.Candidatos.Count > 0;
            respuesta.Mensaje = respuesta.Hubo
                ? $"Se encontraron {respuesta.Candidatos.Count} rivales entre los niveles {respuesta.NivelMinimo} y {respuesta.NivelMaximo}."
                : $"No hay rivales entre los niveles {respuesta.NivelMinimo} y {respuesta.NivelMaximo}.";
            _logger.LogInformation(
                "BuscarRival {PlayerId}: nivel {Nivel}, franja +/-{Franja}, candidatos {Candidatos}, consultas {Consultas}, lecturas {Lecturas}",
                playerId, respuesta.NivelSolicitante, respuesta.FranjaFinal, respuesta.Candidatos.Count,
                respuesta.Consultas, respuesta.LecturasConsumidas);
            return respuesta;
        }
        catch (ApiException ex)
        {
            _logger.LogError(ex, "Error al buscar rivales.");
            var status = (int)ex.Response.StatusCode;
            respuesta.Mensaje = $"Cloud Save rechazó la búsqueda (HTTP {status}).";
            return respuesta;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al buscar rivales.");
            respuesta.Mensaje = $"Error al buscar rivales ({ex.GetType().Name}: {ex.Message}).";
            return respuesta;
        }
    }

    private static RivalPublico? ConvertirCandidato(QueryIndexResponseResultsInner fila)
    {
        var id = fila.Id?.ActualInstance?.ToString();
        var defensaItem = fila.Data?.FirstOrDefault(i => i.Key == KeyDefensa);
        var nivelItem = fila.Data?.FirstOrDefault(i => i.Key == KeyNivel);
        if (string.IsNullOrWhiteSpace(id) || defensaItem?.Value == null ||
            nivelItem?.Value == null || !TryInt(nivelItem.Value, out var nivel))
            return null;

        return new RivalPublico { PlayerId = id, Nivel = nivel };
    }

    private static bool TryInt(object value, out int resultado)
    {
        switch (value)
        {
            case int entero:
                resultado = entero;
                return true;
            case long largo when largo >= int.MinValue && largo <= int.MaxValue:
                resultado = (int)largo;
                return true;
            case JsonElement json when json.ValueKind == JsonValueKind.Number:
                return json.TryGetInt32(out resultado);
            case string texto:
                return int.TryParse(texto, out resultado);
            default:
                resultado = 0;
                return false;
        }
    }

    private static T? LeerJson<T>(object value) where T : class
    {
        var json = value switch
        {
            string s => s,
            JsonElement e => e.GetRawText(),
            JsonDocument d => d.RootElement.GetRawText(),
            _ => JsonSerializer.Serialize(value)
        };
        if (json.StartsWith("\"", StringComparison.Ordinal))
        {
            var interno = JsonSerializer.Deserialize<string>(json);
            if (!string.IsNullOrWhiteSpace(interno)) json = interno;
        }
        return JsonSerializer.Deserialize<T>(json, JsonOptions);
    }
}
