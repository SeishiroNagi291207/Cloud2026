# Contexto del Proyecto - Lab 07 (Cloud Code C# + Unity)

## Estado actual completado
- UGS CLI instalado y autenticado mediante Service Account (NO escribir credenciales ni secret keys en ningún archivo del repositorio).
- project-id: 5228a96f-a7a9-459d-a8ba-f853f00587d1 | environment-name: production.
- Módulo base creado en ./Tienda mediante ugs cloud-code modules new-file Tienda .

## Reglas técnicas obligatorias (Guía Lab 07)
1. Kit base: Revisar si existe recursos/cloudcode/Tienda/ en el repo; la plantilla nueva requiere actualizar Com.Unity.Services.CloudCode.Core a 0.0.7, .Apis a 0.0.27 y asegurar que exista Project/Properties/PublishProfiles/FolderProfile.pubxml antes de compilar con dotnet build y desplegar con ugs deploy Tienda.sln.
2. Frontera de confianza en ComprarHeroe:
   - Parámetros de entrada: SOLO (IExecutionContext context, string idCompra, string idOperacion). Nunca recibir precio, saldo ni playerId desde el cliente.
   - Identidad: obtener siempre de context.PlayerId.
   - Catálogo: leer catalogo_economia desde Remote Config usando context.AccessToken (token de jugador; con ServiceToken da 401).
   - Estado: leer y escribir en Cloud Save clase Protected (GetProtectedItemsAsync / SetProtectedItemBatchAsync) usando context.ServiceToken.
3. Transacción atómica e idempotencia:
   - Guardar saldos, inventario y operaciones (últimos 20 idOperacion) en una sola llamada SetProtectedItemBatchAsync con sus respectivos WriteLock.
   - Si idOperacion ya existe en operaciones, devolver éxito con Repetida = true sin volver a cobrar.
