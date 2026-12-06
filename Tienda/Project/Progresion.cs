using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudCode.Shared;
using Unity.Services.CloudSave.Model;

namespace Tienda;

public sealed class ConfiguracionProgresion
{
    [JsonPropertyName("experiencia")] public ConfigExperiencia Experiencia { get; set; } = new();
    [JsonPropertyName("niveles")] public ConfigNiveles Niveles { get; set; } = new();
    [JsonPropertyName("botin")] public ConfigBotin Botin { get; set; } = new();
    [JsonPropertyName("nodos")] public List<NodoProgresion> Nodos { get; set; } = new();
}

public sealed class ConfigExperiencia
{
    [JsonPropertyName("victoria")] public int Victoria { get; set; } = 50;
    [JsonPropertyName("derrota")] public int Derrota { get; set; } = 15;
    [JsonPropertyName("porTurno")] public decimal PorTurno { get; set; } = 1m;
    [JsonPropertyName("topeTurnos")] public int TopeTurnos { get; set; } = 20;
    [JsonPropertyName("caidosGanan")] public bool CaidosGanan { get; set; }
}

public sealed class ConfigNiveles
{
    [JsonPropertyName("maximo")] public int Maximo { get; set; } = 10;
    [JsonPropertyName("costoBase")] public int CostoBase { get; set; } = 100;
}

public sealed class PremioBotin
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("tipo")] public string Tipo { get; set; } = "objeto";
    [JsonPropertyName("cantidad")] public int Cantidad { get; set; }
    [JsonPropertyName("peso")] public int Peso { get; set; }
}

public sealed class ConfigBotin
{
    [JsonPropertyName("premios")] public List<PremioBotin> Premios { get; set; } = new();
}

public sealed class NodoProgresion
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("requiere")] public List<string> Requiere { get; set; } = new();
    [JsonPropertyName("nivelCuenta")] public int NivelCuenta { get; set; }
    [JsonPropertyName("precio")] public int Precio { get; set; }
    [JsonPropertyName("moneda")] public string Moneda { get; set; } = "ORO";
}

public sealed class ResultadoSubidaNivel
{
    public int Nivel { get; init; }
    public int Experiencia { get; init; }
    public int NivelesSubidos { get; init; }
}

public static class ReglasProgresion
{
    public static int ExperienciaDelCombate(ConfiguracionProgresion cfg, bool victoria, int turnos)
    {
        ArgumentNullException.ThrowIfNull(cfg);
        var baseXp = victoria ? cfg.Experiencia.Victoria : cfg.Experiencia.Derrota;
        var extra = Math.Max(0, Math.Min(turnos, cfg.Experiencia.TopeTurnos)) * cfg.Experiencia.PorTurno;
        return checked((int)decimal.Floor(Math.Max(0, baseXp) + extra));
    }

    public static ResultadoSubidaNivel Aplicar(ConfigNiveles cfg, int nivel, int experiencia, int ganada)
    {
        ArgumentNullException.ThrowIfNull(cfg);
        var maximo = Math.Max(1, cfg.Maximo);
        var actual = Math.Clamp(nivel, 1, maximo);
        var xp = Math.Max(0, experiencia);
        var subidas = 0;
        xp = checked(xp + Math.Max(0, ganada));

        while (actual < maximo)
        {
            var costo = checked((long)Math.Max(0, cfg.CostoBase) * actual * actual);
            if (xp < costo) break;
            xp -= (int)costo;
            actual++;
            subidas++;
        }

        if (actual >= maximo) xp = 0;
        return new ResultadoSubidaNivel { Nivel = actual, Experiencia = xp, NivelesSubidos = subidas };
    }

    public static PremioBotin? TirarBotin(ConfigBotin botin, int semilla)
    {
        ArgumentNullException.ThrowIfNull(botin);
        var premios = botin.Premios.Where(p => p.Peso > 0 && p.Cantidad >= 0).ToList();
        var total = premios.Sum(p => (long)p.Peso);
        if (total <= 0 || total > int.MaxValue) return null;
        var tirada = new Random(semilla ^ 0x5EED).Next((int)total);
        foreach (var premio in premios)
        {
            if (tirada < premio.Peso) return premio.Cantidad == 0 ? null : premio;
            tirada -= premio.Peso;
        }
        return null;
    }

    public static int CambioDeTrofeos(int actuales, bool victoria, int trofeosDelRival) =>
        victoria ? checked(Math.Max(0, actuales) + Math.Max(0, trofeosDelRival))
                 : Math.Max(0, Math.Max(0, actuales) - Math.Max(0, trofeosDelRival) / 2);

    public static string? ValidarNodo(NodoProgresion nodo, int nivelCuenta, ISet<string> desbloqueados)
    {
        foreach (var requiere in nodo.Requiere)
            if (!desbloqueados.Contains(requiere)) return $"Falta desbloquear antes: {requiere}";
        if (nivelCuenta < nodo.NivelCuenta) return $"Se requiere nivel de cuenta {nodo.NivelCuenta}.";
        return null;
    }

    public static List<PremioBotin> BotinConEvento(ConfigBotin baseBotin, IEnumerable<PremioBotin>? exclusivos)
    {
        var resultado = baseBotin.Premios.Select(Copiar).ToList();
        if (exclusivos != null) resultado.AddRange(exclusivos.Select(Copiar));
        return resultado;
    }

    public static int PrecioConDescuento(int precioBase, bool eventoActivo, IEnumerable<string>? heroesEspeciales,
        string idHeroe, decimal descuento) =>
        eventoActivo && heroesEspeciales?.Contains(idHeroe, StringComparer.OrdinalIgnoreCase) == true
            ? (int)decimal.Floor(Math.Max(0, precioBase) * (1m - Math.Clamp(descuento, 0m, 1m)))
            : Math.Max(0, precioBase);

    public static PremioBotin Copiar(PremioBotin p) => new() { Id = p.Id, Tipo = p.Tipo, Cantidad = p.Cantidad, Peso = p.Peso };
}

public sealed class ResultadoDesbloqueoNodo
{
    [JsonPropertyName("exito")] public bool Exito { get; set; }
    [JsonPropertyName("repetida")] public bool Repetida { get; set; }
    [JsonPropertyName("mensaje")] public string Mensaje { get; set; } = "";
    [JsonPropertyName("saldo")] public int Saldo { get; set; }
}

public sealed partial class CombateModule
{
    [CloudCodeFunction("DesbloquearNodo")]
    public async Task<ResultadoDesbloqueoNodo> DesbloquearNodo(IExecutionContext context, string idNodo)
    {
        var playerId = context.PlayerId;
        if (string.IsNullOrWhiteSpace(playerId)) return new() { Mensaje = "Jugador no autenticado." };
        if (string.IsNullOrWhiteSpace(idNodo)) return new() { Mensaje = "idNodo es obligatorio." };

        try
        {
            var rc = await _api.RemoteConfigSettings.AssignSettingsGetAsync(context, context.AccessToken,
                context.ProjectId, context.EnvironmentId, null!, new List<string> { "progresion" });
            var settings = rc.Data?.Configs?.Settings;
            if (settings == null || !settings.TryGetValue("progresion", out var valor) || valor == null)
                return new() { Mensaje = "No hay reglas de progresión disponibles." };
            var cfg = LeerJson<ConfiguracionProgresion>(valor);
            var nodo = cfg.Nodos.FirstOrDefault(n => n.Id.Equals(idNodo, StringComparison.OrdinalIgnoreCase));
            if (nodo == null) return new() { Mensaje = "El nodo no existe." };

            var response = await _api.CloudSaveData.GetProtectedItemsAsync(context, context.ServiceToken,
                context.ProjectId, playerId, new List<string> { "saldos", "perfil" });
            var items = response.Data?.Results ?? new List<Item>();
            var saldosItem = items.FirstOrDefault(i => i.Key == "saldos");
            var perfilItem = items.FirstOrDefault(i => i.Key == "perfil");
            var saldos = saldosItem?.Value == null ? new SaldosJugador() : LeerJson<SaldosJugador>(saldosItem.Value);
            var perfil = perfilItem?.Value == null ? new PerfilProgresion() : LeerJson<PerfilProgresion>(perfilItem.Value);
            var saldo = saldos.De(nodo.Moneda);
            if (perfil.Desbloqueos.Contains(nodo.Id, StringComparer.OrdinalIgnoreCase))
                return new() { Exito = true, Repetida = true, Saldo = saldo, Mensaje = "El nodo ya está desbloqueado." };
            var error = ReglasProgresion.ValidarNodo(nodo, perfil.NivelCuenta,
                new HashSet<string>(perfil.Desbloqueos, StringComparer.OrdinalIgnoreCase));
            if (error != null) return new() { Saldo = saldo, Mensaje = error };
            if (saldo < nodo.Precio) return new() { Saldo = saldo, Mensaje = $"Saldo insuficiente: cuesta {nodo.Precio} {nodo.Moneda}." };

            var moneda = saldos.Monedas.FirstOrDefault(m => m.Id.Equals(nodo.Moneda, StringComparison.OrdinalIgnoreCase));
            if (moneda == null) return new() { Saldo = saldo, Mensaje = "La moneda del nodo no existe en el saldo." };
            moneda.Cantidad -= nodo.Precio;
            perfil.Desbloqueos.Add(nodo.Id);
            var batch = new SetItemBatchBody(new List<SetItemBody>
            {
                new("saldos", saldos, saldosItem?.WriteLock),
                new("perfil", perfil, perfilItem?.WriteLock)
            });
            await _api.CloudSaveData.SetProtectedItemBatchAsync(context, context.ServiceToken,
                context.ProjectId, playerId, batch);
            return new() { Exito = true, Saldo = moneda.Cantidad, Mensaje = $"Nodo {nodo.Id} desbloqueado." };
        }
        catch (ApiException ex) when (ex.Response.StatusCode == HttpStatusCode.Conflict)
        {
            return new() { Mensaje = "Conflicto de concurrencia (409); reintenta el mismo nodo." };
        }
        catch (ApiException)
        {
            return new() { Mensaje = "Error de Cloud Save o Remote Config al desbloquear el nodo." };
        }
    }
}
