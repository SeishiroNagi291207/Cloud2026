# Plan de telemetría DVSC

Convención: `snake_case`, español, nombres estables. Solo eventos sin PII. El SDK permanece detenido hasta que el usuario acepte consentimiento en el cliente; playerId y credenciales no se envían como parámetros.

| Evento | Parámetros tipados |
|---|---|
| juego_iniciado | — |
| tutorial_completado | segundos: int |
| primer_combate_iniciado | — |
| combate_iniciado | nivel_rival: int |
| combate_ganado | heroe: string, nivel_rival: int, turnos: int |
| combate_perdido | heroe: string, nivel_rival: int, turnos: int |
| tienda_abierta | origen: string |
| personaje_comprado | heroe: string, moneda: string, precio: int |
| compra_fallida_sin_fondos | heroe: string, faltante: int |
| nodo_desbloqueado | nodo: string |
| bonus_bienvenida_reclamado | moneda: string, cantidad: int |

## Configuración manual pendiente

Crear y habilitar los nueve eventos requeridos por la guía en Analytics Event Manager, con parámetros tipados; luego construir el funnel `juego_iniciado → tutorial_completado → primer_combate_iniciado → personaje_comprado` y Data Explorer por héroe y nivel rival. Estas acciones requieren Dashboard web y no se han realizado desde CLI/Unity MCP.
