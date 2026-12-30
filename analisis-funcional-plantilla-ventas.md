# Análisis funcional de VENTAS MODELO.xlsm

**Fecha:** 29 dic 2026
**Alcance:** inspección de estructura, fórmulas y código VBA sin ejecutar macros ni modificar el libro.

## 1. Estructura del libro

- 116 hojas: una tabla resumen (`R`), una plantilla de captura (`0`), una hoja auxiliar de listas/valores y 113 hojas identificadas por número de guía.
- La hoja `R` contiene una tabla de resumen de 503 filas y 31 columnas. Consolida cliente, fecha, galpón, cantidades, pesos, precios, venta, descuentos, extras, saldo y cobros por método.
- La plantilla `0` es el formato que se copia para generar una guía. Cada hoja de guía tiene espacios para hasta 100 lecturas por sexo en las tablas de peso, además de secciones para aves/jabas, precios, conceptos, descuentos y cobros.
- El resumen y cada guía están unidos por fórmulas y por el nombre de la hoja. Esto hace que los números de guía sean a la vez dato comercial e identificador técnico del Excel.
- No se observaron validaciones de datos de Excel. El libro incluye macros, dibujos/botones y fórmulas de resumen; no se observaron conexiones externas ni tablas dinámicas en el paquete inspeccionado.

## 2. Qué hace el flujo de captura

1. La persona ingresa número de guía, cliente, fecha y galpón en la plantilla.
2. El botón **Generar** comprueba esos cuatro campos y busca si ya existe una hoja con el mismo número.
3. Si no existe, duplica la hoja `0`, la renombra con el número de guía, ordena las guías numéricas de mayor a menor, abre la nueva hoja y deja la plantilla vacía para el siguiente registro.
4. Al editar los datos principales, una macro actualiza fecha/hora en la celda de fecha. La plantilla se protege para limitar la edición de sus campos principales.
5. Al abrir el libro se activa un monitor periódico. Este prueba conectividad y guarda el archivo si Excel indica cambios pendientes. No sincroniza ventas con un servidor ni con almacenamiento en nube.

## 3. Cálculos y datos comerciales

- **Referencias centrales de la hoja de guía:** `D24/F24/K24/N24:O24` contienen número, cliente, fecha y galpón(es). En las secciones de machos, `D29:D128` suma tara (`D129`), `E29:E128` suma bruto (`E129`) y `N32 = N30 − N31` calcula neto. En hembras, `I29:I128` suma tara (`I129`), `J29:J128` suma bruto (`J129`) y `N39 = N37 − N38` calcula neto. Los rangos de lectura son de hasta 100 filas por sexo.
- **Cantidad y venta:** `N49:O50` guarda jabas y aves por jaba; `P49:P51` calcula aves por categoría y total. `P31/P38` contienen precios por kilo en las secciones de machos/hembras; `Q31/Q38` calculan venta por categoría a partir del peso neto y precio. El resumen `R` muestra peso, aves, precio, venta y pago.
- **Ajustes y cobros:** `T42:U45` recoge peso/unidades de conceptos; `V42:V45` obtiene importes y `V46` los suma. `U30:U35` recoge pagos por método y `U37` presenta su total neto considerando `U36`. El resumen calcula deuda en `W` como venta total menos pago total y estado en `V`. La lógica de “saldo anterior” se incluye en el total de pagos del resumen (`X`), aunque la intención contable no queda explicada.
- **Umbrales/advertencias:** ciertas celdas de promedio (`O31`, `O38`, `O44`) se muestran vacías con promedios bajos; otras fórmulas comparan promedios derivados contra 1.3/1.4. El significado de estos umbrales no está documentado y debe validarse antes de usarlos como reglas de negocio.

- **Pesaje por sexo:** se suman lecturas de bruto y tara; el neto se calcula como bruto menos tara. Hay promedios/controles derivados de neto y número de aves.
- **Jabas y aves:** se capturan jabas y aves por machos/hembras; el total de aves usa jabas por aves por jaba. El diseño que acordamos para la app preserva el peso bruto por tanda con su número de jabas y la tara por jaba.
- **Precio y venta:** el libro muestra campos de precio asociados a las secciones de machos y hembras y calcula cada subtotal como peso neto por precio. El usuario precisó que el precio suele ser igual entre sexos, pero puede cambiar cuando la guía mezcla machos de galpones distintos. Para la app, representar precio por lote de galpón y sexo/categoría; no asumir que el único motivo del precio distinto es el sexo.
- **Descuentos y conceptos:** hay hasta cuatro líneas de conceptos con valores derivados de peso/cantidad y tarifa por sexo. Los importes se agregan como descuentos; el motivo también se concatena para mostrarlo en el resumen. Existen, además, campos de ajuste/extra que afectan el neto.
- **Cobros:** se registran montos en varios métodos de pago; el resumen totaliza cobros y compara contra venta para calcular deuda/saldo y estado (`DEBE`, `A FAVOR`, `CANCELADO`). El cálculo actual incluye la columna “Saldo anterior” dentro del rango totalizado de cobros, por lo que su significado contable necesita definición independiente en la app.
- **Resumen:** trae campos de cada hoja de guía mediante `INDIRECT`, y enlaza cada número de guía a su hoja. Presenta medidas físicas, precios, importe y cobros por método.

## 4. Macros identificadas

- `M001_GenerarGuia`: valida campos, evita duplicar una hoja, copia y renombra la plantilla, ordena hojas y limpia el formulario inicial.
- `M002_OrdenarHojas`: ordena las hojas cuyo nombre es numérico.
- `M003_LimpiarPlantilla`: borra los campos iniciales después de crear una guía.
- `M010_ProtegerPlantilla`: protege la plantilla y deja editables los campos iniciales.
- `M110_Inicio` / `M110_Fin`: desactiva y restaura cálculo, eventos, alertas y actualización de pantalla durante la generación.
- `Workbook_Open` / `Workbook_BeforeClose` y rutinas de monitoreo: programan y detienen una revisión periódica de internet; si el libro fue modificado, guardan el archivo local.
- Los botones **Generar** de las hojas apuntan a la macro de generación. Los botones **Volver** son elementos de navegación.

## 5. Fragilidades relevantes para el reemplazo

- El diseño multiplica hojas y fórmulas por cada guía y usa `INDIRECT` para unirlas con el resumen; renombrar hojas o tocar rangos puede romper vínculos.
- El libro usa `IFERROR` con frecuencia, lo que puede convertir un cálculo fallido en una celda vacía y ocultar la causa.
- En los valores guardados se hallaron 90 errores `#VALUE!`, 14 `#DIV/0!` y 1 `#NAME?`. Los resultados de distintas hojas también muestran variaciones en algunas fórmulas de descuentos/venta. No deben tratarse como especificación contable aprobada.
- La protección de hojas no reemplaza controles de acceso ni auditoría; parte de su configuración está implementada dentro de VBA.
- La macro de internet solo guarda cambios del archivo Excel local. No cumple el requisito de sincronización manual a nube.
- Las fórmulas dependen de condiciones y umbrales que requieren confirmación del negocio antes de replicarse.

## 6. Funciones que debe cubrir la app

### Sustituir

- Generar el formulario de una guía a partir de una plantilla copiada como hoja.
- Mantener la tabla resumen mediante referencias entre hojas.
- Proteger celdas editables y calcular mediante fórmulas de Excel.
- Guardar el libro automáticamente al detectar internet.

### Conservar como comportamiento de negocio

- Número de guía de papel, cliente, fecha, galpón, captura de pesos y cantidades por sexo.
- Precio por sexo editable por guía.
- Conceptos de descuento/cargo calculados y excepciones manuales con motivo.
- Varios pagos por método, saldo por guía y búsqueda/resumen consolidado.
- Bloqueo de guías duplicadas, recuperación local y trazabilidad de correcciones.

### Rediseñar

- Pantallas modernas para capturar la guía, revisar cálculos y consultar un listado consolidado.
- Base de datos relacional local en lugar de hojas repetidas; los datos sincronizados se envían como registros ordenados, no como 113 hojas.
- Cola local de sincronización, acción explícita **Sincronizar**, resultado visible y reintentos sin duplicar.
- Reglas financieras explícitas, con errores y advertencias visibles en vez de celdas vacías.

## 7. Reglas que siguen pendientes de validar

- Fórmula exacta para cada concepto (buche, reposición, otros) y cuándo resta o suma.
- Qué significa “saldo anterior”: dato informativo, abono aplicado a la guía o cuenta corriente.
- Umbral y moneda de redondeo para declarar saldo cero.
- Cálculo de “aves por jaba”, peso promedio y advertencias de peso por ave.
- Si los precios sugeridos dependen del cliente, de una tarifa general o solo del último valor usado.

## 8. Aplicación de lo acordado a la app

- Una sola PC al inicio y una persona operadora.
- La guía de papel aporta el número; la app lo valida para evitar duplicados.
- Se cargan clientes, sin histórico de ventas. Las ventas nuevas comienzan en la primera guía ingresada.
- Se recuperan borradores localmente; las guías confirmadas se pueden editar con motivo e historial.
- Una guía contiene uno o varios lotes por galpón, separados por sexo/categoría, cada uno con pesajes y precio/kg propios. La suma de lotes compone los importes de la guía.
- La tara se captura por jaba. Cada lectura de bruto conserva peso y cantidad de jabas de la tanda (por defecto cinco, modificable para tandas finales menores).
- El descuento de buche usa precio/kg × cantidad real capturada × peso de buche por unidad en kg, calculado por lote y sumado.
- La reposición se captura como monto final manual. Se permiten conceptos calculados o montos manuales de excepción con concepto/motivo.
- El precio por lote es el ajuste normal por galpón; se permite un ajuste monetario aparte solo cuando haga falta.
- Los pagos pueden tener varias líneas/métodos por guía. Abonos posteriores se aplican a una guía pendiente específica.
- La nube será respaldo central primero. Consulta web y teléfono quedan para una etapa posterior; el proveedor de nube sigue sin elegir.
- No se necesita comprobante imprimible para el MVP.
