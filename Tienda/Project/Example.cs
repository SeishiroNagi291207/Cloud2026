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
    public string ItemSolicitado { get; set; } = "";
    public string Moneda { get; set; } = "";
    public int SaldoRestante { get; set; }
    public int PrecioCobrado { get; set; }
    public int Faltante { get; set; }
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
    [JsonPropertyName("heroesProgreso")] public List<HeroeProgreso> HeroesProgreso { get; set; } = new();
}

public class HeroeProgreso
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("nivel")] public int Nivel { get; set; } = 1;
    [JsonPropertyName("experiencia")] public int Experiencia { get; set; }
}

public class PerfilProgresion
{
    [JsonPropertyName("nivelCuenta")] public int NivelCuenta { get; set; } = 1;
    [JsonPropertyName("experiencia")] public int Experiencia { get; set; }
    [JsonPropertyName("desbloqueos")] public List<string> Desbloqueos { get; set; } = new();
    [JsonPropertyName("bonoBienvenida")] public bool BonoBienvenida { get; set; }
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

public partial class TiendaModule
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

        try
        {
        var catalogo = await LeerCatalogoAsync(context);
        var compra = catalogo.Compras.FirstOrDefault(c => c.Id == idCompra);
        if (compra == null)
            return Rechazo($"La compra '{idCompra}' no existe en el catálogo del servidor.");

        var evento = await LeerEventoAsync(context);
        var precioCobrado = ReglasEvento.PrecioConDescuento(compra.CuestaCantidad, evento,
            DateTime.UtcNow, compra.EntregaItem);

        var estado = await LeerOInicializarEstadoProtegidoAsync(context, playerId, catalogo);

        if (estado.Operaciones.Ids.Contains(idOperacion))
        {
            return new ResultadoCompra
            {
                Exito = true,
                Repetida = true,
                Mensaje = "Esta compra ya se había hecho. No se cobró de nuevo.",
                ItemEntregado = compra.EntregaItem,
                ItemSolicitado = compra.EntregaItem,
                Moneda = compra.CuestaMoneda,
                SaldoRestante = estado.Saldos.De(compra.CuestaMoneda)
            };
        }

        int saldoActual = estado.Saldos.De(compra.CuestaMoneda);
        if (saldoActual < precioCobrado)
        {
            return new ResultadoCompra
            {
                Exito = false,
                Mensaje = $"Te faltan {precioCobrado - saldoActual} {compra.CuestaMoneda} para «{compra.Id}» (tienes {saldoActual}, cuesta {precioCobrado}).",
                Moneda = compra.CuestaMoneda,
                SaldoRestante = saldoActual,
                ItemSolicitado = compra.EntregaItem,
                PrecioCobrado = precioCobrado,
                Faltante = precioCobrado - saldoActual
            };
        }

        var moneda = estado.Saldos.Monedas.First(m => m.Id == compra.CuestaMoneda);
        moneda.Cantidad -= precioCobrado;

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
            Mensaje = $"Compraste «{compra.EntregaItem}» por {precioCobrado} {compra.CuestaMoneda}.",
            ItemEntregado = compra.EntregaItem,
            ItemSolicitado = compra.EntregaItem,
            Moneda = compra.CuestaMoneda,
            SaldoRestante = moneda.Cantidad,
            PrecioCobrado = precioCobrado
        };
        }
        catch (ApiException ex)
        {
            _logger.LogError(ex, "Error de Cloud Code/UGS en ComprarHeroe.");
            return Rechazo("Error UGS en ComprarHeroe: " + ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error no controlado en ComprarHeroe.");
            return Rechazo("No se pudo completar la compra por un error interno. Inténtalo de nuevo.");
        }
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
            var json = valor switch
            {
                string s => s,
                JsonElement element => element.GetRawText(),
                JsonDocument document => document.RootElement.GetRawText(),
                _ => valor.ToString() ?? JsonSerializer.Serialize(valor)
            };
            // Remote Config may expose nested settings as JsonElement values. Parse the
            // catalog field by field so the server accepts both string and object forms.
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.String)
            {
                using var nested = JsonDocument.Parse(root.GetString() ?? "{}");
                return LeerCatalogoJson(nested.RootElement);
            }
            return LeerCatalogoJson(root);
        }
        return new CatalogoEconomia();
    }

    private static CatalogoEconomia LeerCatalogoJson(JsonElement root)
    {
        var catalogo = new CatalogoEconomia();
        if (root.ValueKind != JsonValueKind.Object) return catalogo;

        if (root.TryGetProperty("monedas", out var monedas) && monedas.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in monedas.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                catalogo.Monedas.Add(new MonedaCatalogo
                {
                    Id = item.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "",
                    Inicial = item.TryGetProperty("inicial", out var inicial) && inicial.TryGetInt32(out var cantidad) ? cantidad : 0
                });
            }
        }

        if (root.TryGetProperty("compras", out var compras) && compras.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in compras.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                catalogo.Compras.Add(new CompraCatalogo
                {
                    Id = item.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "",
                    CuestaMoneda = item.TryGetProperty("cuestaMoneda", out var moneda) ? moneda.GetString() ?? "" : "",
                    CuestaCantidad = item.TryGetProperty("cuestaCantidad", out var costo) && costo.TryGetInt32(out var cantidad) ? cantidad : 0,
                    EntregaItem = item.TryGetProperty("entregaItem", out var entrega) ? entrega.GetString() ?? "" : ""
                });
            }
        }
        return catalogo;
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
            // Never seed Protected from client-writable Default data. The first
            // authoritative state comes from the server catalog only.
            estado.Saldos = CrearSaldosIniciales(catalogo);
            estado.Inventario = new InventarioJugador();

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
        var json = valor switch
        {
            string s => s,
            JsonElement element => element.GetRawText(),
            JsonDocument document => document.RootElement.GetRawText(),
            _ => valor.ToString() ?? JsonSerializer.Serialize(valor)
        };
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
