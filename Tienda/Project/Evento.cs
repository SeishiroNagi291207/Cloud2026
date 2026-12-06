using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudCode.Shared;
using Unity.Services.CloudSave.Model;
using Unity.Services.RemoteConfig.Model;

namespace Tienda;

public sealed class ConfiguracionEvento
{
    [JsonPropertyName("activo")] public bool Activo { get; set; }
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
    [JsonPropertyName("inicioUtc")] public string InicioUtc { get; set; } = "";
    [JsonPropertyName("finUtc")] public string FinUtc { get; set; } = "";
    [JsonPropertyName("multiplicadorDano")] public decimal MultiplicadorDano { get; set; } = 1m;
    [JsonPropertyName("descuentoTienda")] public decimal DescuentoTienda { get; set; }
    [JsonPropertyName("heroesEspeciales")] public List<string> HeroesEspeciales { get; set; } = new();
    [JsonPropertyName("botinExclusivo")] public List<PremioBotin> BotinExclusivo { get; set; } = new();

    public bool EstaActivo(DateTime utcNow)
    {
        if (!Activo || !DateTime.TryParse(InicioUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var inicio) ||
            !DateTime.TryParse(FinUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var fin)) return false;
        return utcNow >= inicio && utcNow < fin;
    }
}

public sealed class ConfiguracionBonusBienvenida
{
    [JsonPropertyName("moneda")] public string Moneda { get; set; } = "ORO";
    [JsonPropertyName("cantidad")] public int Cantidad { get; set; }
}

public sealed class VistaEventoResultado
{
    [JsonPropertyName("activo")] public bool Activo { get; set; }
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
    [JsonPropertyName("multiplicadorDano")] public decimal MultiplicadorDano { get; set; } = 1m;
    [JsonPropertyName("descuentoTienda")] public decimal DescuentoTienda { get; set; }
    [JsonPropertyName("heroesEspeciales")] public List<string> HeroesEspeciales { get; set; } = new();
    [JsonPropertyName("segundosRestantes")] public long SegundosRestantes { get; set; }
    [JsonPropertyName("horaServidorUtc")] public string HoraServidorUtc { get; set; } = "";
    [JsonPropertyName("nuevo")] public bool Nuevo { get; set; }
    [JsonPropertyName("bonusBienvenida")] public ConfiguracionBonusBienvenida BonusBienvenida { get; set; } = new();
}

public sealed class ResultadoBonusBienvenida
{
    [JsonPropertyName("exito")] public bool Exito { get; set; }
    [JsonPropertyName("repetida")] public bool Repetida { get; set; }
    [JsonPropertyName("nuevo")] public bool Nuevo { get; set; }
    [JsonPropertyName("mensaje")] public string Mensaje { get; set; } = "";
    [JsonPropertyName("moneda")] public string Moneda { get; set; } = "";
    [JsonPropertyName("cantidad")] public int Cantidad { get; set; }
    [JsonPropertyName("saldo")] public int Saldo { get; set; }
}

public static class ReglasEvento
{
    public static int AplicarFactorDano(int ataqueBase, ConfiguracionEvento evento, DateTime utcNow)
    {
        if (!evento.EstaActivo(utcNow)) return ataqueBase;
        var factor = Math.Max(0m, evento.MultiplicadorDano);
        return Math.Max(1, (int)decimal.Round(ataqueBase * factor, 0, MidpointRounding.AwayFromZero));
    }

    public static int PrecioConDescuento(int precioBase, ConfiguracionEvento evento, DateTime utcNow, string idItem) =>
        ReglasProgresion.PrecioConDescuento(precioBase, evento.EstaActivo(utcNow),
            evento.HeroesEspeciales, idItem, evento.DescuentoTienda);

    public static List<PremioBotin> BotinConEvento(ConfigBotin baseBotin, ConfiguracionEvento evento, DateTime utcNow) =>
        ReglasProgresion.BotinConEvento(baseBotin, evento.EstaActivo(utcNow) ? evento.BotinExclusivo : null);
}

public sealed partial class CombateModule
{
    [CloudCodeFunction("VistaEvento")]
    public async Task<VistaEventoResultado> VistaEvento(IExecutionContext context)
    {
        if (string.IsNullOrWhiteSpace(context.PlayerId)) throw new InvalidOperationException("Jugador no autenticado.");
        var evento = await LeerEventoAsync(context);
        var ahora = DateTime.UtcNow;
        var activo = evento.EstaActivo(ahora);
        var nuevo = await EsJugadorNuevoAsync(context);
        var resultado = new VistaEventoResultado
        {
            Activo = activo,
            Id = activo ? evento.Id : "",
            Nombre = activo ? evento.Nombre : "",
            MultiplicadorDano = activo ? evento.MultiplicadorDano : 1m,
            DescuentoTienda = activo ? evento.DescuentoTienda : 0m,
            HeroesEspeciales = activo ? evento.HeroesEspeciales : new List<string>(),
            HoraServidorUtc = ahora.ToString("O", CultureInfo.InvariantCulture),
            Nuevo = nuevo,
            BonusBienvenida = await LeerBonusBienvenidaAsync(context, nuevo)
        };
        if (activo && DateTime.TryParse(evento.FinUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var fin))
            resultado.SegundosRestantes = Math.Max(0, (long)(fin - ahora).TotalSeconds);
        return resultado;
    }

    private async Task<ConfiguracionEvento> LeerEventoAsync(IExecutionContext context)
    {
        var response = await _api.RemoteConfigSettings.AssignSettingsGetAsync(context, context.AccessToken,
            context.ProjectId, context.EnvironmentId, null!, new List<string> { "campana_evento" });
        var settings = response.Data?.Configs?.Settings;
        return settings != null && settings.TryGetValue("campana_evento", out var value) && value != null
            ? LeerJson<ConfiguracionEvento>(value) : new ConfiguracionEvento();
    }

    private async Task<bool> EsJugadorNuevoAsync(IExecutionContext context)
    {
        var response = await _api.CloudSaveData.GetProtectedItemsAsync(context, context.ServiceToken,
            context.ProjectId, context.PlayerId!, new List<string> { "perfil" });
        var item = response.Data?.Results?.FirstOrDefault(x => x.Key == "perfil");
        var perfil = item?.Value == null ? new PerfilProgresion() : LeerJson<PerfilProgresion>(item.Value);
        return perfil.NivelCuenta <= 1;
    }

    private async Task<ConfiguracionBonusBienvenida> LeerBonusBienvenidaAsync(IExecutionContext context, bool nuevo)
    {
        var response = await _api.RemoteConfigSettings.AssignSettingsAsync(context, context.AccessToken,
            new SettingsDeliveryRequest
            {
                ProjectId = context.ProjectId,
                EnvironmentId = context.EnvironmentId,
                UserId = context.PlayerId,
                ConfigType = "settings",
                Key = new List<string> { "bonus_bienvenida" },
                Type = new List<SettingsDeliveryRequest.TypeEnum> { SettingsDeliveryRequest.TypeEnum.Json },
                Attributes = new RequestAttributes { User = new Dictionary<string, string> { ["nuevo"] = nuevo ? "true" : "false" } }
            });
        var settings = response.Data?.Configs?.Settings;
        return settings != null && settings.TryGetValue("bonus_bienvenida", out var value) && value != null
            ? JsonSerializer.Deserialize<ConfiguracionBonusBienvenida>(NormalizarJson(value)) ?? new ConfiguracionBonusBienvenida()
            : new ConfiguracionBonusBienvenida();
    }

    private static string NormalizarJson(object value)
    {
        var json = value switch
        {
            string s => s,
            System.Text.Json.JsonElement e => e.GetRawText(),
            System.Text.Json.JsonDocument d => d.RootElement.GetRawText(),
            _ => value.ToString() ?? "{}"
        };
        if (json.StartsWith("\"", StringComparison.Ordinal))
            json = System.Text.Json.JsonSerializer.Deserialize<string>(json) ?? "{}";
        return json;
    }
}

public sealed partial class TiendaModule
{
    private async Task<ConfiguracionEvento> LeerEventoAsync(IExecutionContext context)
    {
        var response = await _api.RemoteConfigSettings.AssignSettingsGetAsync(context, context.AccessToken,
            context.ProjectId, context.EnvironmentId, null!, new List<string> { "campana_evento" });
        var settings = response.Data?.Configs?.Settings;
        return settings != null && settings.TryGetValue("campana_evento", out var value) && value != null
            ? LeerEventoJson(value) : new ConfiguracionEvento();
    }

    private static T LeerTiendaJson<T>(object value)
    {
        var json = value switch
        {
            string s => s,
            System.Text.Json.JsonElement e => e.GetRawText(),
            System.Text.Json.JsonDocument d => d.RootElement.GetRawText(),
            _ => value.ToString() ?? "{}"
        };
        if (json.StartsWith("\"", StringComparison.Ordinal))
            json = System.Text.Json.JsonSerializer.Deserialize<string>(json) ?? "{}";
        return System.Text.Json.JsonSerializer.Deserialize<T>(json)
            ?? throw new InvalidOperationException($"No se pudo leer {typeof(T).Name} desde Remote Config.");
    }

    private static ConfiguracionEvento LeerEventoJson(object value)
    {
        var json = value switch
        {
            string s => s,
            System.Text.Json.JsonElement e => e.GetRawText(),
            System.Text.Json.JsonDocument d => d.RootElement.GetRawText(),
            _ => value.ToString() ?? "{}"
        };
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.String)
            return System.Text.Json.JsonSerializer.Deserialize<ConfiguracionEvento>(doc.RootElement.GetString() ?? "{}")
                ?? new ConfiguracionEvento();
        return System.Text.Json.JsonSerializer.Deserialize<ConfiguracionEvento>(json)
            ?? new ConfiguracionEvento();
    }

    [CloudCodeFunction("ReclamarBonusBienvenida")]
    public async Task<ResultadoBonusBienvenida> ReclamarBonusBienvenida(IExecutionContext context)
    {
        if (string.IsNullOrWhiteSpace(context.PlayerId)) return new() { Mensaje = "Jugador no autenticado." };
        try
        {
            var response = await _api.CloudSaveData.GetProtectedItemsAsync(context, context.ServiceToken,
                context.ProjectId, context.PlayerId, new List<string> { "saldos", "perfil" });
            var items = response.Data?.Results ?? new List<Item>();
            var saldoItem = items.FirstOrDefault(i => i.Key == "saldos");
            var perfilItem = items.FirstOrDefault(i => i.Key == "perfil");
            var saldos = saldoItem?.Value == null ? new SaldosJugador() : LeerTiendaJson<SaldosJugador>(saldoItem.Value);
            var perfil = perfilItem?.Value == null ? new PerfilProgresion() : LeerTiendaJson<PerfilProgresion>(perfilItem.Value);
            var nuevo = perfil.NivelCuenta <= 1;
            if (perfil.BonoBienvenida) return new() { Repetida = true, Nuevo = nuevo, Mensaje = "El bonus ya se reclamó." };
            if (!nuevo) return new() { Nuevo = false, Mensaje = "El bonus es para jugadores nuevos." };

            var delivery = await _api.RemoteConfigSettings.AssignSettingsAsync(context, context.AccessToken,
                new SettingsDeliveryRequest
                {
                    ProjectId = context.ProjectId,
                    EnvironmentId = context.EnvironmentId,
                    UserId = context.PlayerId,
                    ConfigType = "settings",
                    Key = new List<string> { "bonus_bienvenida" },
                    Type = new List<SettingsDeliveryRequest.TypeEnum> { SettingsDeliveryRequest.TypeEnum.Json },
                    Attributes = new RequestAttributes { User = new Dictionary<string, string> { ["nuevo"] = "true" } }
                });
            var values = delivery.Data?.Configs?.Settings;
            if (values == null || !values.TryGetValue("bonus_bienvenida", out var raw) || raw == null)
                return new() { Nuevo = true, Mensaje = "No hay bonus de bienvenida configurado para este segmento." };
            // Remote Config returns nested settings as a JSON string or JsonElement.
            var json = raw switch
            {
                string s => s,
                System.Text.Json.JsonElement e => e.GetRawText(),
                System.Text.Json.JsonDocument d => d.RootElement.GetRawText(),
                _ => raw.ToString() ?? "{}"
            };
            if (json.StartsWith("\"", StringComparison.Ordinal)) json = System.Text.Json.JsonSerializer.Deserialize<string>(json) ?? "{}";
            var bonus = System.Text.Json.JsonSerializer.Deserialize<ConfiguracionBonusBienvenida>(json)
                ?? new ConfiguracionBonusBienvenida();
            if (bonus.Cantidad <= 0) return new() { Nuevo = true, Mensaje = "El bonus de bienvenida está apagado." };

            var moneda = saldos.Monedas.FirstOrDefault(m => m.Id.Equals(bonus.Moneda, StringComparison.OrdinalIgnoreCase));
            if (moneda == null) { moneda = new MonedaSaldo { Id = bonus.Moneda }; saldos.Monedas.Add(moneda); }
            moneda.Cantidad = checked(moneda.Cantidad + bonus.Cantidad);
            perfil.BonoBienvenida = true;
            await _api.CloudSaveData.SetProtectedItemBatchAsync(context, context.ServiceToken, context.ProjectId,
                context.PlayerId, new SetItemBatchBody(new List<SetItemBody>
                {
                    new("saldos", saldos, saldoItem?.WriteLock!),
                    new("perfil", perfil, perfilItem?.WriteLock!)
                }));
            return new() { Exito = true, Nuevo = true, Mensaje = "Bonus de bienvenida reclamado.",
                Moneda = bonus.Moneda, Cantidad = bonus.Cantidad, Saldo = moneda.Cantidad };
        }
        catch (ApiException ex) when (ex.Response.StatusCode == HttpStatusCode.Conflict)
        {
            return new() { Mensaje = "Conflicto al reclamar el bonus (409); intenta de nuevo." };
        }
        catch (ApiException)
        {
            return new() { Mensaje = "Error UGS al reclamar el bonus de bienvenida." };
        }
    }
}
