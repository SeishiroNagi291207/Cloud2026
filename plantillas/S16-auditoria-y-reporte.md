# S16 — Auditoría y cierre técnico

## Seguridad

Las operaciones críticas de economía, combate y progresión se resuelven en Cloud Code. El cliente no debe enviar precios, saldos ni resultados como autoridad. No se inspeccionaron logs del Dashboard ni se repitieron intentos de escritura con token de jugador en esta ejecución; esas pruebas siguen pendientes. El repositorio no debe contener secretos. La rotación de credenciales se deja al titular en un canal seguro.

## Escalabilidad

No se ejecutaron pruebas de carga contra production. La suite local es la única señal cuantitativa repetible de esta entrega; el conteo de llamadas en este documento es una inspección estática de código, no métrica de producción.

## Resiliencia y límites

Reintentar operaciones mutables con el mismo idOperacion permite recuperar recibos retenidos; la ventana y su caducidad deben declararse. La verificación Play Mode prueba la ruta cliente, pero no equivale a una prueba de pérdida de red o concurrencia.

## Pendientes operativos

Revisar Cloud Code Logs y retención, auditar roles del proyecto, configurar alertas, comprobar Game Overrides y eventos en Dashboard, medir carga en development y acordar política de retención de idempotencia. No se rotaron claves ni se modificaron permisos.

## Guion de demo

Mostrar combate normal y reintento con idOperacion igual; demostrar que el servidor decide resultado/recompensa; explicar que la verificación real de escrituras protegidas requiere un token de jugador y evidencia Dashboard, no simulada por la demo.
