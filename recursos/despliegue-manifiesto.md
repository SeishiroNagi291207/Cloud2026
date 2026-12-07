# Inventario de despliegue UGS

Proyecto configurado para esta entrega: `36b961a8-cdb2-4d4c-b8dc-53a7d76695c5`; entorno destino autorizado: `production`.

## Publicable por UGS CLI

- Cloud Code: `Tienda/Tienda.sln`.
- Remote Config disponibles en el repositorio: `S06Economy.rc`, `S08-rivales-npc.rc`, `S10-progresion.rc`, `S11-temporada.rc`, `S12-campana-evento.rc`.
- Leaderboard: `trofeos_dvsc.lb`.
- Access Control: `S11-politica-ranking.ac`.
- La llave S05 de la guía S14 no se encuentra en el repositorio actual; no se inventó ni se desplegó.

## Configuración manual de Dashboard

Los Game Overrides de S12, los esquemas/Event Manager/Funnel/Data Explorer de Analytics S13, el índice público de rivales (S09) y la creación de entornos quedan fuera del script. Requieren Dashboard. Los Overrides JSON de `Assets/RemoteConfig/` son configuración fuente y no activan reglas por sí solos.

## Controles de publicación

El script `recursos/scripts/desplegar.ps1` ejecuta pruebas primero y detiene la publicación en cualquier error; acepta `development` o `production`, y exige `-Confirmar` para producción. `-Simular` presenta el plan tras ejecutar pruebas. No conserva respaldos `.ccmzip`, porque esta entrega prohíbe archivos ZIP. Los tokens y claves permanecen fuera del repositorio.
