# StayPilot · revisión de movimientos

**En desarrollo · Laboratorio de integración local · C# y ASP.NET Core 10**

[English](README.md) · [Vídeo](docs/demo.mp4) · [OpenAPI](contract/openapi.json) · [Evidencia](docs/evidence.md) · [Guía de entrevista](docs/study.md)

[English captions](docs/demo.en.vtt) · [Subtítulos en español](docs/demo.es.vtt) · [StayPilot · Fuente compatible](https://github.com/diegomera1/staypilot/tree/cd208925b0bf6e66adebd4403dc953a744f375f5)

El registro del alojamiento y el extracto suman USD 482,70, pero una línea desapareció y otra quedó asociada a una referencia incorrecta. La comparación por movimiento descubre el problema aun cuando el saldo neto sea cero.

![Dos líneas que apuntan al mismo reembolso](docs/images/refund.png)

## Recorrido técnico

![Dos errores que se compensan](docs/decision.es.svg)

Inspecciona las diferencias que se compensan. Compara referencia, tipo de movimiento e importe en centavos enteros. El conector usa operaciones ficticias. Las marcas de revisión no modifican el registro de reservas.

[Pruebas y resultados](docs/evidence.md) · [Guía de estudio](docs/study.md) · [Asistencia de IA](docs/AI-ASSISTANCE.md)

## Abrir la demo independiente

Usa Bash, Docker Compose con contenedores Linux y Python 3.9 o posterior. Ejecuta `bash scripts/demo.sh` y abre [la mesa de revisión](http://127.0.0.1:6220/). La primera compilación descarga dependencias públicas. La demo no requiere una cuenta de pagos ni credenciales externas.

1. En **Wrong reference**, abre **Exceptions**. Marca las dos líneas y descarga la nota con **Save review note**. El informe completo se descarga con **Export report**.
2. Abre **Duplicate refund**. Compara los identificadores del extracto. Una repetición idéntica se ignora, pero una línea nueva se contabiliza y se envía a revisión.
3. Compara **One cent drift** y **Exact match**. Cambia de alojamiento para verificar que las marcas son independientes.

Pulsa Control+C para detener el servicio. Con `docker compose down` se retiran los contenedores de esta demo.

## Comprobar con Rails

Usa una instancia desechable de la demo de StayPilot con las semillas originales y simulación local en el puerto 6211. Sin modificar reservas, ejecuta `python3 scripts/staypilot.py` desde esta extensión. Se comparan [27 controles fijos](fixtures/settlements.csv) con los pagos que devuelve Rails.

En el simulador de Casa Bruma, el perfil de responsable puede simular una devolución completa del depósito de USD 58,80 de la reserva cancelada de la unidad 103. El control anterior detectará el reembolso omitido. Ejecuta `python3 scripts/staypilot.py --refunded` para incluir la devolución de control. El programa se limita a consultar el registro y a abrir y cerrar sus sesiones de prueba. Nunca efectúa una operación de pago.

## Verificación independiente

Con Node 24.22.3 ejecuta `npm ci --ignore-scripts`, `npx playwright install chromium` y `bash scripts/check.sh`. Si tienes Chrome puedes indicar el ejecutable en `PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH`. Se comprueban .NET, el adaptador de Python, el contrato y el navegador sin necesidad de iniciar Rails. Revisa la [arquitectura](README.md#architecture), las [decisiones](docs/adr/001-settlements.md) y la [participación de la IA](docs/AI-ASSISTANCE.md).

Solo se aceptan lotes del simulador, en USD y con devoluciones completas. Las reglas no cubren comisiones, disputas, divisas, obligaciones fiscales ni sistemas bancarios. Las marcas sirven para practicar y permanecen en la pestaña. No autorizan acciones. El costo de nube observado fue USD 0.
