using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudCode.Shared;
using Unity.Services.CloudSave.Model;

namespace Tienda;

public class InfoServidor
{
    public string HoraUtc { get; set; } = "";
    public string Entorno { get; set; } = "";
    public string PlayerId { get; set; } = "";
}

public class ResultadoCompra
{
    public bool Exito { get; set; }
    public bool Repetida { get; set; }
    public string Mensaje { get; set; } = "";
    public string ItemEntregado { get; set; } = "";
    public string Moneda { get; set; } = "";
    public int SaldoRestante { get; set; }
}

public class MonedaCatalogo
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("inicial")] public int Inicial { get; set; }
}

public class CompraCatalogo
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("cuestaMoneda")] public string CuestaMoneda { get; set; } = "";
    [JsonPropertyName("cuestaCantidad")] public int CuestaCantidad { get; set; }
    [JsonPropertyName("entregaItem")] public string EntregaItem { get; set; } = "";
}

public class CatalogoEconomia
{
    [JsonPropertyName("monedas")] public List<MonedaCatalogo> Monedas { get; set; } = new();
    [JsonPropertyName("compras")] public List<CompraCatalogo> Compras { get; set; } = new();
}

public class MonedaSaldo
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("cantidad")] public int Cantidad { get; set; }
}

public class SaldosJugador
{
    [JsonPropertyName("version")] public int Version { get; set; } = 1;
    [JsonPropertyName("monedas")] public List<MonedaSaldo> Monedas { get; set; } = new();

    public int De(string monedaId) => Monedas.FirstOrDefault(m => m.Id == monedaId)?.Cantidad ?? 0;
}

public class InventarioJugador
{
    [JsonPropertyName("version")] public int Version { get; set; } = 1;
    [JsonPropertyName("objetos")] public List<string> Objetos { get; set; } = new();
    [JsonPropertyName("heroes")] public List<string> Heroes { get; set; } = new();
}

public class OperacionesJugador
{
    [JsonPropertyName("ids")] public List<string> Ids { get; set; } = new();
}

internal class EstadoProtegido
{
    public SaldosJugador Saldos { get; set; } = new();
    public string? LockSaldos { get; set; }
    public InventarioJugador Inventario { get; set; } = new();
    public string? LockInventario { get; set; }
    public OperacionesJugador Operaciones { get; set; } = new();
    public string? LockOperaciones { get; set; }
}

public class TiendaModule
{
    private const string LlaveCatalogo = "catalogo_economia";
    private const string LlaveSaldos = "saldos";
    private const string LlaveInventario = "inventario";
    private const string LlaveOperaciones = "operaciones";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IGameApiClient _api;
    private readonly ILogger<TiendaModule> _logger;

    public TiendaModule(IGameApiClient api, ILogger<TiendaModule> logger)
    {
        _api = api;
        _logger = logger;
    }

    [CloudCodeFunction("HoraDelServidor")]
    public InfoServidor HoraDelServidor(IExecutionContext context)
    {
        return new InfoServidor
        {
            HoraUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            Entorno = context.EnvironmentName ?? "desconocido",
            PlayerId = context.PlayerId ?? "anonimo"
        };
    }

    [CloudCodeFunction("ComprarHeroe")]
    public async Task<ResultadoCompra> ComprarHeroe(IExecutionContext context, string idCompra, string idOperacion)
    {
        var playerId = context.PlayerId;
        if (string.IsNullOrWhiteSpace(playerId))
            return Rechazo("Jugador no autenticado.");

        if (string.IsNullOrWhiteSpace(idCompra) || string.IsNullOrWhiteSpace(idOperacion))
            return Rechazo("Faltan idCompra o idOperacion.");

        var catalogo = await LeerCatalogoAsync(context);
        var compra = catalogo.Compras.FirstOrDefault(c => c.Id == idCompra);
        if (compra == null)
            return Rechazo($"La compra '{idCompra}' no existe en el catálogo del servidor.");

        var estado = await LeerOInicializarEstadoProtegidoAsync(context, playerId, catalogo);

        if (estado.Operaciones.Ids.Contains(idOperacion))
        {
            return new ResultadoCompra
            {
                Exito = true,
                Repetida = true,
                Mensaje = "Esta compra ya se había hecho. No se cobró de nuevo.",
                ItemEntregado = compra.EntregaItem,
                Moneda = compra.CuestaMoneda,
                SaldoRestante = estado.Saldos.De(compra.CuestaMoneda)
            };
        }

        int saldoActual = estado.Saldos.De(compra.CuestaMoneda);
        if (saldoActual < compra.CuestaCantidad)
        {
            return Rechazo($"Te faltan {compra.CuestaCantidad - saldoActual} {compra.CuestaMoneda} para «{compra.Id}» (tienes {saldoActual}, cuesta {compra.CuestaCantidad}).",
                compra.CuestaMoneda, saldoActual);
        }

        var moneda = estado.Saldos.Monedas.First(m => m.Id == compra.CuestaMoneda);
        moneda.Cantidad -= compra.CuestaCantidad;

        if (compra.EntregaItem.StartsWith("HEROE_", StringComparison.OrdinalIgnoreCase))
            estado.Inventario.Heroes.Add(compra.EntregaItem);
        else
            estado.Inventario.Objetos.Add(compra.EntregaItem);

        estado.Operaciones.Ids.Add(idOperacion);
        if (estado.Operaciones.Ids.Count > 20)
            estado.Operaciones.Ids = estado.Operaciones.Ids.Skip(estado.Operaciones.Ids.Count - 20).ToList();

        var cuerpo = new SetItemBatchBody(new List<SetItemBody>
        {
            new(LlaveSaldos, estado.Saldos, estado.LockSaldos!),
            new(LlaveInventario, estado.Inventario, estado.LockInventario!),
            new(LlaveOperaciones, estado.Operaciones, estado.LockOperaciones!)
        });

        try
        {
            await _api.CloudSaveData.SetProtectedItemBatchAsync(
                context, context.ServiceToken, context.ProjectId, playerId, cuerpo);
        }
        catch (ApiException ex) when (ex.Response.StatusCode == HttpStatusCode.Conflict)
        {
            return Rechazo("Conflicto de concurrencia (409). Vuelve a intentar con el mismo idOperacion.",
                compra.CuestaMoneda, saldoActual);
        }

        return new ResultadoCompra
        {
            Exito = true,
            Repetida = false,
            Mensaje = $"Compraste «{compra.EntregaItem}» por {compra.CuestaCantidad} {compra.CuestaMoneda}.",
            ItemEntregado = compra.EntregaItem,
            Moneda = compra.CuestaMoneda,
            SaldoRestante = moneda.Cantidad
        };
    }

    private async Task<CatalogoEconomia> LeerCatalogoAsync(IExecutionContext context)
    {
        var resp = await _api.RemoteConfigSettings.AssignSettingsGetAsync(
            context,
            context.AccessToken,
            context.ProjectId,
            context.EnvironmentId,
            null!,
            new List<string> { LlaveCatalogo });

        var settings = resp.Data?.Configs?.Settings;
        if (settings != null && settings.TryGetValue(LlaveCatalogo, out var valor) && valor != null)
        {
            var json = valor is string s ? s : JsonSerializer.Serialize(valor);
            return JsonSerializer.Deserialize<CatalogoEconomia>(json, JsonOpts) ?? new CatalogoEconomia();
        }
        return new CatalogoEconomia();
    }

    private async Task<EstadoProtegido> LeerOInicializarEstadoProtegidoAsync(
        IExecutionContext context, string playerId, CatalogoEconomia catalogo)
    {
        var llaves = new List<string> { LlaveSaldos, LlaveInventario, LlaveOperaciones };
        var resp = await _api.CloudSaveData.GetProtectedItemsAsync(
            context, context.ServiceToken, context.ProjectId, playerId, llaves);

        var items = resp.Data?.Results ?? new List<Item>();
        var itemSaldos = items.FirstOrDefault(i => i.Key == LlaveSaldos);
        var itemInv = items.FirstOrDefault(i => i.Key == LlaveInventario);
        var itemOps = items.FirstOrDefault(i => i.Key == LlaveOperaciones);

        var estado = new EstadoProtegido
        {
            LockSaldos = itemSaldos?.WriteLock,
            LockInventario = itemInv?.WriteLock,
            LockOperaciones = itemOps?.WriteLock
        };

        if (itemSaldos?.Value == null)
        {
            var defResp = await _api.CloudSaveData.GetItemsAsync(
                context, context.ServiceToken, context.ProjectId, playerId,
                new List<string> { LlaveSaldos, LlaveInventario });

            var defItems = defResp.Data?.Results ?? new List<Item>();
            var defSaldos = defItems.FirstOrDefault(i => i.Key == LlaveSaldos);
            var defInv = defItems.FirstOrDefault(i => i.Key == LlaveInventario);

            estado.Saldos = defSaldos?.Value != null
                ? Deserializar<SaldosJugador>(defSaldos.Value) ?? CrearSaldosIniciales(catalogo)
                : CrearSaldosIniciales(catalogo);

            if (defInv?.Value != null)
                estado.Inventario = Deserializar<InventarioJugador>(defInv.Value) ?? new InventarioJugador();

            var initBatch = new SetItemBatchBody(new List<SetItemBody>
            {
                new(LlaveSaldos, estado.Saldos, null!),
                new(LlaveInventario, estado.Inventario, null!),
                new(LlaveOperaciones, estado.Operaciones, null!)
            });

            await _api.CloudSaveData.SetProtectedItemBatchAsync(
                context, context.ServiceToken, context.ProjectId, playerId, initBatch);

            var reResp = await _api.CloudSaveData.GetProtectedItemsAsync(
                context, context.ServiceToken, context.ProjectId, playerId, llaves);
            var reItems = reResp.Data?.Results ?? new List<Item>();
            estado.LockSaldos = reItems.FirstOrDefault(i => i.Key == LlaveSaldos)?.WriteLock;
            estado.LockInventario = reItems.FirstOrDefault(i => i.Key == LlaveInventario)?.WriteLock;
            estado.LockOperaciones = reItems.FirstOrDefault(i => i.Key == LlaveOperaciones)?.WriteLock;
            return estado;
        }

        estado.Saldos = Deserializar<SaldosJugador>(itemSaldos.Value) ?? new SaldosJugador();
        if (itemInv?.Value != null)
            estado.Inventario = Deserializar<InventarioJugador>(itemInv.Value) ?? new InventarioJugador();
        if (itemOps?.Value != null)
            estado.Operaciones = Deserializar<OperacionesJugador>(itemOps.Value) ?? new OperacionesJugador();

        return estado;
    }

    private static SaldosJugador CrearSaldosIniciales(CatalogoEconomia catalogo)
    {
        var saldos = new SaldosJugador();
        foreach (var m in catalogo.Monedas)
            saldos.Monedas.Add(new MonedaSaldo { Id = m.Id, Cantidad = m.Inicial });
        return saldos;
    }

    private static T? Deserializar<T>(object valor)
    {
        var json = valor is string s ? s : JsonSerializer.Serialize(valor);
        return JsonSerializer.Deserialize<T>(json, JsonOpts);
    }

    private static ResultadoCompra Rechazo(string mensaje, string moneda = "", int saldo = 0) => new()
    {
        Exito = false,
        Repetida = false,
        Mensaje = mensaje,
        Moneda = moneda,
        SaldoRestante = saldo
    };
}
