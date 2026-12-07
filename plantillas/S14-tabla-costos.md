# S14 — Costos y consumo

Fecha de consulta de tarifas: no consultada en este ejercicio. Por tanto, no se proyecta un importe monetario vigente. Las reglas de precios cambian; revisar la página oficial antes de una estimación presupuestaria.

| Operación | Cloud Code invocaciones | Cloud Save lecturas/escrituras | Remote Config |
|---|---:|---:|---:|
| Leer estado (recurrente) | 1 | 2/0 según lectura de código | 1 |
| Buscar rival | 1 | 2/0 según lectura de código | 0 |
| Resolver combate nuevo | 1 | 2/1 estimadas por lectura de código | 2 |
| Reintento idempotente | 1 | 2/0 estimadas | 0 |
| Compra confirmada | 1 | requiere instrumentación de contadores | catálogo/evento |

Los conteos se leen del código, no de logs medidos. Pendiente: validar contadores reales, tarifas y volumen mensual. Optimizaciones propuestas: cachear solo configuración no autoritativa; agrupar lecturas iniciales. Medir antes/después y nunca usar caché para cobrar o validar inventario.
