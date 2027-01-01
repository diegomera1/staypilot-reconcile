# Guía de entrevista · investigar diferencias sin tocar cobros

## Explicación breve

El hotel registra depósitos, saldos y devoluciones. Un extracto independiente puede repetir una entrega o contener dos líneas distintas de una misma devolución. Agrupar por referencia detecta errores que el saldo neto oculta. La pantalla permite seleccionar diferencias para revisión y descargar la evidencia. No existe una operación de pago.

## Cinco minutos de código

1. En `src/Contracts.cs` identifica las dos fuentes de datos y los importes de cada una. El importe de entrada siempre es positivo. El signo se aplica por el tipo de movimiento.
2. Sigue `ReadLedger` en `src/SettlementReview.cs`. Una devolución puede llegar antes que el pago padre en el archivo. La comprobación de relaciones se realiza al tener el índice completo.
3. En `ReadStatement` repite la misma línea y después modifica solo el identificador. Explica por qué el recuento y la diferencia cambian.
4. En `Compare` localiza el caso de una línea sin pareja. Lee `ReviewApi.cs` y enumera las entradas que se rechazan antes del cálculo.
5. En `scripts/staypilot.py` relaciona el importe del depósito de la unidad 103 con el CSV fijo. Revisa por qué los alias dependen de las reservas de prueba y no son claves de producción.
6. En `src/wwwroot/review.js` localiza la lista de referencias permitidas. Comprueba que la exportación de la nota no hace una llamada de escritura.

## Ejercicios de implementación personal

- Añade un caso de prueba con dos líneas de 25 dólares que sustituyen indebidamente una única de 50. Decide si basta el total o debe persistir una alerta. Defiende tu elección.
- Añade un filtro para mostrar únicamente movimientos sin pareja. Comprueba el comportamiento con cero resultados, navegación por teclado y las dos propiedades.
- Diseña una regla opcional para devoluciones parciales y describe qué habría que cambiar en Rails. Mantén las restricciones actuales mientras no exista un modelo de pagos compatible.
- Simula una respuesta interrumpida en el adaptador. Repite el mismo lote y compara el JSON. Distingue el efecto de una consulta pura del comando de devolución de Rails.

## Debugging

Si un resultado incluye dos devoluciones, contrasta primero los identificadores de línea y después la referencia al asiento. Si el total de control cambia al repetir la prueba, revisa las fechas, los alias por unidad y la intervención de otra sesión. Si el panel muestra otra cifra, distingue la simulación reducida de la comparación de las 27 filas.

## Para practicar en inglés

- Why is a zero net difference insufficient evidence?
- How would the contract change for fees or partial refunds?
- Which identity must be stable across delivery attempts?
- What evidence would you require before an operator could initiate a real refund?

La IA preparó el código, los datos ficticios y las comprobaciones. Reproduce un fallo y conserva tu cambio, la prueba previa y la posterior en una rama local. [Resultados](evidence.md) y [límites de autoría](AI-ASSISTANCE.md).
