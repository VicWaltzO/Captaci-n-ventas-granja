# PRD — Captura de ventas en granja

## 1. Title & Metadata

| Campo | Valor |
|---|---|
| Producto | Ventas Granja |
| Autor | Producto / equipo del proyecto |
| Fecha | 29 dic 2026 |
| Estado | Borrador validado en enfoque; reglas operativas por cerrar |
| Stakeholders | Operador de ventas, responsable de granja, responsable de caja/finanzas, desarrollo |

## 2. Hipótesis de encaje problema-solución

> Creemos que la persona que registra las ventas en la granja pierde tiempo y corre riesgo de guardar datos incorrectos porque captura en una plantilla con muchas hojas y cálculos entre hojas de Excel. Creemos que una app de escritorio que guarde cada borrador localmente, explique sus cálculos y sincronice datos mediante una acción explícita reducirá errores y pérdidas. Sabremos que funciona si las guías confirmadas se recuperan completas después de cierres inesperados, no se duplican y sus totales coinciden con reglas aprobadas por el negocio.

**Evidencia del problema.** La plantilla aportada tiene 116 hojas, un resumen que extrae datos desde hojas por guía mediante referencias y una macro que copia la plantilla para cada guía. En los valores almacenados se encontraron 90 errores `#VALUE!`, 14 `#DIV/0!` y 1 `#NAME?`. Las macros revisan conexión y guardan el libro localmente; no suben las ventas a una nube. Son observaciones de este archivo, no una medida de la tasa de error diaria.

**Por qué ahora.** La operación ya necesita trabajar con continuidad sin internet y tiene prevista una futura captura desde teléfono cuando la PC no esté disponible. Un modelo local con identificadores estables y sincronización por API puede atender la PC inicial y permitir ese cliente móvil posterior.

## 3. Trabajo central y flujo actual

> Cuando recibo una guía de papel de una venta, quiero registrar el cliente, galpón/lotes, pesajes, precios, ajustes y pagos, para saber cuánto se vendió y cuánto queda pendiente aunque no haya internet.

**Trabajo funcional:** convertir la información de la guía y del pesaje de lotes en un registro verificable con importe y saldo.

**Trabajo emocional:** operar con confianza, sin preguntarse si un cambio de celda rompió un total o si una venta quedó guardada.

**Flujo actual:** se abre una plantilla en Excel, se escribe el número de la guía, cliente, fecha y galpón; se capturan pesos/cantidades y conceptos en una hoja larga; las fórmulas derivan netos, precio/venta, descuentos y cobros; una macro genera una hoja nueva y vacía la plantilla; un resumen consolida las guías. El flujo aporta detalle y conserva la numeración de papel, pero la copia de hojas y referencias entre ellas facilitan errores. La app conservará los conceptos, con pantallas guiadas y registros normalizados.

## 4. Segmentos objetivo y anti-segmentos

**Segmento primario:** una persona operadora que registra ventas desde una PC en la granja, recibe guías físicas y puede trabajar sin conexión.

**Segmento futuro:** la misma operación desde un teléfono cuando la PC no está disponible. No se requiere captura simultánea en varios dispositivos para el MVP.

**Anti-segmentos del MVP:** equipos con varios operadores concurrentes, ventas de otros productos/industrias, facturación electrónica o contabilidad empresarial completa. Requieren flujos, permisos e integraciones que no se han pedido.

**Early adopter:** quien hoy mantiene y usa la plantilla de ventas, conoce los conceptos de pesaje, descuentos y cobros, y puede comparar resultados reales durante un piloto.

## 5. Resultados y métricas

**Métrica norte:** porcentaje de guías confirmadas que quedan guardadas una sola vez, completas y con cálculos aprobados. Se prioriza integridad comercial sobre número de campos o cantidad de ventas por hora.

| Métrica | Base actual | Meta MVP | Medición | Momento |
|---|---|---|---|---|
| Guías confirmadas recuperables tras cierre/reinicio | Sin medición | 100% en escenarios de aceptación | Reabrir app y comparar contenido con lo confirmado | Antes del piloto y durante piloto |
| Guías duplicadas aceptadas | No medido | 0 | Intentar guardar la misma guía y revisar almacenamiento/sync | Antes del piloto y continuo |
| Casos de cálculo aprobados que concuerdan | Por validar | 100% de ejemplos firmados por negocio | Comparar resultados de pruebas acordadas con cálculo manual validado | Antes de liberar captura real |
| Guías sincronizadas sin pérdida ni duplicación | No aplica | 100% en pruebas de reconexión | Comparar IDs locales con registros nube | Antes del piloto y continuo |
| Tiempo de captura por guía | Por medir con Excel | Registrar base; no fijar reducción hasta observar | Mediana de tiempo desde nueva guía hasta confirmar | Línea base y piloto |
| Borradores abandonados recuperables | No medido | 100% de los simulados | Cerrar/reiniciar durante captura y reabrir | Antes del piloto |

**Guardrails:** (1) no se confirma una guía si los totales/saldos presentan incoherencias bloqueantes; (2) una falla de red no impide guardar localmente ni cambia datos; (3) corregir una venta no borra la versión anterior.

## 6. Alternativas actuales y costo de cambio

La comparación describe categorías de trabajo observables o plausibles para esta operación; no es una evaluación de marcas ni de proveedores para compra.

| Alternativa | Qué resuelve | Dónde falla para este trabajo | Costo de cambio |
|---|---|---|---|
| Libro Excel actual | Conserva detalle, guía y cálculos en un archivo conocido | Muchas hojas y fórmulas vinculadas; errores visibles; guardado local no equivale a respaldo/sync nube | Aprender nueva captura; revisar fórmulas y cargar clientes |
| Guía de papel y cálculo manual | Funciona sin PC ni internet; conserva número oficial | Exige recalcular y transcribir; más difícil consolidar y buscar | Mantener papel como fuente puede reducir el cambio, pero duplica entrada |
| Formularios o planillas en nube | Acceso desde varios equipos | No garantizan flujo offline ni reglas específicas de lotes/pesajes; edición simultánea puede crear conflictos | Configurar esquema, validaciones y sincronización; no se identificó proveedor actual |
| App de ventas/ERP genérica | Puede cubrir clientes, pagos e informes generales | No se ha confirmado que modele galpón, sexo, pesaje por tanda y reglas de la granja | Migrar proceso a un producto que aún debe evaluarse |

**Oportunidad estratégica:** desarrollar una app pequeña alrededor de la guía física, los lotes y sus cálculos, guardando primero localmente. Esto evita que el formato de hojas de cálculo sea el modelo interno y deja el proveedor de nube como decisión separada.

## 7. Requisitos con trazabilidad

| ID | Requisito | Prioridad | Criterios de aceptación | Dolor | Métrica |
|---|---|---|---|---|---|
| FR-01 | Crear borrador de guía con número de papel, fecha, cliente y galpón/lotes | Must | El número se ingresa tal cual; se valida cliente; el borrador aparece localmente | Captura dispersa | Guías recuperables |
| FR-02 | Bloquear números de guía duplicados | Must | Una segunda guía con el mismo número no se confirma; se indica cuál existe | Rehacer/duplicar guía | Duplicados aceptados |
| FR-03 | Autoguardar borradores localmente y restaurarlos | Must | Tras cierre inesperado, el borrador reaparece con los datos previos | Pérdida de trabajo | Borradores recuperables |
| FR-04 | Registrar uno o varios lotes por guía | Must | Cada lote identifica galpón y sexo/categoría; un lote puede tener precio/kg propio | Precio ligado al origen | Cálculos aprobados |
| FR-05 | Capturar tara por jaba y bruto por tanda | Must | Cada tara se asocia a un lote; cada bruto conserva peso y cantidad de jabas, con 5 como valor inicial editable | Detalle de pesaje no trazable | Cálculos aprobados |
| FR-06 | Calcular neto y cantidades por lote | Must | Neto = suma bruto − suma tara; aves/jabas y promedios se muestran con su unidad y base | Fórmulas opacas | Cálculos aprobados |
| FR-07 | Aplicar precio/kg por lote | Must | El precio efectivo se guarda en cada lote; el total de venta suma peso neto × precio/kg de cada lote | Precio variable por galpón | Cálculos aprobados |
| FR-08 | Registrar descuentos, extras y reposiciones | Must | Conceptos calculados muestran componentes; reposición permite monto final manual; excepciones exigen motivo | Ajustes ambiguos | Cálculos aprobados |
| FR-09 | Calcular buche por lote | Must | Importe = precio/kg del lote × peso de buche kg × cantidad ingresada; suma importes por lote | Descuento por unidad | Cálculos aprobados |
| FR-10 | Registrar varios pagos por guía | Must | Cada línea guarda método editable y monto; se deriva fecha/hora de captura **[Assumption]**; el saldo de la guía se calcula | Cobros mezclados | Cálculos aprobados |
| FR-11 | Aplicar pagos posteriores a guía pendiente | Must | El abono referencia una guía concreta y actualiza su saldo e historial | Deuda pierde trazabilidad | Cálculos aprobados |
| FR-12 | Editar guía confirmada con motivo | Must | La edición conserva valores anteriores, autor, fecha y motivo; no crea otra guía | Correcciones invisibles | Guías completas |
| FR-13 | Consultar listado consolidado y detalle de guía | Must | Filtrar/buscar por número, cliente y fecha; mostrar importes, saldo y estado local/sync | Resumen frágil | Tiempo de consulta |
| FR-14 | Sincronizar manualmente cuando hay internet | Must | Botón disponible con conexión; sin conexión informa estado; reintentar no duplica | No existe respaldo nube | Sync íntegro |
| FR-15 | Mostrar cola y fallos de sincronización | Must | Cada guía se marca pendiente, sincronizada o con error recuperable; se explica el error | Estado remoto opaco | Sync íntegro |
| FR-16 | Cargar clientes y mantener métodos de pago | Must | El cliente se selecciona de la lista cargada; los métodos pueden agregarse, renombrarse o desactivarse; cambios no alteran ventas históricas | Catálogos rígidos | Activación |
| FR-17 | Exportar respaldo local y restaurarlo | Should | Exportación incluye datos y versión; restauración en instalación limpia conserva guías y estados | Dependencia de un archivo | Guías recuperables |

### Requisitos no funcionales

- **Offline/reliability:** toda escritura confirmada a SQLite termina en menos de 1 segundo en la PC objetivo; la app reporta éxito solo después de una transacción local completa.
- **Sincronización:** operaciones idempotentes por UUID; el mismo registro reintentado no crea una copia; ninguna sincronización cambia una guía confirmada sin registrar revisión.
- **Integridad:** importes se guardan con tipo decimal de precisión fija y moneda explícita, no con aproximación binaria; el redondeo queda como regla aprobada antes de release.
- **Seguridad:** HTTPS; tokens de nube guardados con almacén seguro de Windows; permisos mínimos; logs sin datos personales completos; respaldo local con protección adecuada a confirmar con el usuario.
- **Usabilidad:** flujo operable con teclado, mensajes claros, unidades junto a cada cantidad, errores señalados en el campo origen; contraste y escalado de pantalla adecuados.
- **Escala:** MVP de una PC y un operador; modelo y API soportan al menos una segunda instalación futura sin cambiar IDs ni formato de venta.

## 8. Alcance MVP y fuera de alcance

### En alcance

- La primera pantalla adopta “Mesa clara”: captura centrada, jerarquía sobria inspirada en Apple y resumen de venta/saldo siempre visible. Sigue la referencia práctica entregada por el operador: tablas paralelas para machos y hembras, con color propio y soporte de hasta 100 filas por sexo. Buche y Reposición se agregan como secciones independientes mediante botones; ambos pueden coexistir.
- Catálogo de clientes; efectivo, Yape, BCP NC, BCP Huevos y Caja Ica como métodos de pago iniciales editables.
- Guía de papel con número ingresado y único, fecha, cliente y uno o varios lotes por galpón/sexo.
- Tara por jaba, con hasta 100 filas por sexo; bruto por tanda con cantidad editable; aves/jabas por categoría según reglas que aún se validarán.
- Precios/kg por lote, conceptos calculados, monto manual de reposición, pagos múltiples y saldo por guía.
- Borrador con autosave, confirmación, corrección auditada, búsqueda y lista consolidada.
- SQLite local y sincronización manual hacia un servicio nube seleccionado más adelante.

### Fuera de alcance

- Importar ventas antiguas: el usuario eligió cargar clientes y empezar desde la primera guía que se registre en la app.
- Elegir/configurar proveedor cloud hasta comparar opciones y conocer presupuesto.
- Consulta web en primera versión, aunque la nube se diseña para permitirla luego.
- Cliente móvil, captura concurrente, resolución de conflictos entre dispositivos.
- Impresión de comprobantes; la guía oficial sigue siendo en papel.
- Facturación electrónica, inventario general, contabilidad mayor, CRM, reportes fiscales y automatización de depósitos bancarios.
- Sincronización automática en segundo plano: debe ocurrir solo si hay internet y se pulsa el botón.

### Historias MVP

1. Como operador, puedo iniciar una guía, dejarla a medias y retomarla después de reiniciar la PC. **Aceptación:** el borrador recuperado mantiene todos los campos ingresados. **Complejidad:** M.
2. Como operador, puedo registrar lotes de varias procedencias y comprobar el total por guía antes de confirmar. **Aceptación:** suma de lotes y conceptos es visible; no se acepta guía duplicada. **Complejidad:** L.
3. Como operador, puedo registrar cobros parciales y corregir una guía con motivo. **Aceptación:** saldos por guía e historial se actualizan sin borrar versiones. **Complejidad:** M.
4. Como responsable, puedo pulsar sincronizar y ver qué subió o falló. **Aceptación:** repetir un intento no crea duplicados; fallo de nube no afecta la copia local. **Complejidad:** L.

## 9. Fases de despliegue y gates

| Fase | Meta | Audiencia | Entrada | Salida |
|---|---|---|---|---|
| 0. Validación de reglas | Resolver cálculos antes de codificar la lógica | Operador y responsable de ventas | PRD validado en enfoque | Casos firmados para venta por lote, buche, reposición, pago, saldo y redondeo |
| 1. Prototipo local | Comprobar flujo y restauración | Operador fijo | Pantallas y modelo local acordados | Captura completa recuperable y sin errores bloqueantes en ejemplos aprobados |
| 2. Piloto de una PC | Reemplazar captura Excel para ventas nuevas | Operador fijo | Fase 1 aprobada; backup/restore listo | Guías reales durante periodo acordado; 0 pérdida/duplicado; conciliación aceptada |
| 3. Sincronización nube | Probar respaldo central y reconexión | Operador fijo | Proveedor y costos aprobados; seguridad revisada | Todas las guías piloto llegan una vez; retry recupera fallos; restauración verificada |
| 4. Consulta web/móvil | Ampliar disponibilidad | Operador y responsable autorizado | Fase 3 estable; alcance de acceso aprobado | Lectura web y/o teléfono; si captura, resolución de conflictos validada |

No se define duración fija hasta conocer ritmo de ventas y proveedor. La activación en la operación debe iniciar con un grupo pequeño (una PC) y conservar el libro anterior como referencia durante conciliación, sin registrar en ambos sistemas más allá del periodo de prueba.

## 10. Experimentos clave

| Supuesto | Experimento | Éxito | Duración / dueño |
|---|---|---|---|
| El esquema de lotes representa las combinaciones reales | Observar y modelar 3 guías reales: un galpón, varios galpones, y combinación de sexo | Operador confirma que ninguna entrada habitual requiere campos ocultos | 1 jornada; operador + producto |
| Las reglas de conceptos se pueden convertir en cálculos consistentes | Armar ejemplos con buche, reposición, precios distintos, pagos y saldo; comparar cálculo independiente | Responsable valida fórmula y redondeo de cada ejemplo | Antes del prototipo; responsable de ventas |
| La app protege el trabajo offline | Prototipo que se cierra durante borrador, al confirmar y durante sync; reiniciar/reintentar | Datos recuperables y no duplicados en cada escenario | 1-2 jornadas; desarrollo |
| La nube correcta encaja en costo y operación | Comparar Postgres administrado, backend Firebase y Azure según backups, residencia, precio, auth y exportación | Opción elegida con costo mensual máximo y recuperación definidos | Antes de Fase 3; responsable + desarrollo |

## 11. Restricciones técnicas y shortcuts conocidos

**Arquitectura elegida para el primer ejecutable:** WPF nativo sobre .NET 10 para Windows, con un proyecto de dominio .NET separado y SQLite local. La app guarda borradores localmente. La nube y su proveedor siguen sin elegir; cuando se definan, la sincronización usará una API HTTPS con identificadores técnicos separados del número de guía. La biblioteca de dominio evita acoplarla a WPF y puede compartirse con un futuro cliente móvil compatible con .NET.

**Nube por evaluar, sin selección:** Supabase combina Postgres y API; su plan gratuito declara 500 MB y pausa proyectos tras una semana de poca actividad, mientras Pro parte de USD 25/mes e incluye backups diarios de siete días según su tabla actual ([planes y precios](https://supabase.com/pricing), [docs de facturación](https://supabase.com/docs/guides/platform/billing-on-supabase)). Firebase ofrece plan Spark sin costo bajo cuotas y plan Blaze de pago por uso ([planes Firebase](https://firebase.google.com/pricing)); hay que valorar si su modelo y costos encajan con resúmenes relacionales. Azure Database for PostgreSQL ofrece tiers de cómputo/almacenamiento configurables, con estimación dependiente de región/tamaño ([opciones de cómputo](https://learn.microsoft.com/azure/postgresql/flexible-server/concepts-compute-storage)). Las cuotas y precios cambian y deben revalidarse antes de contratar.

**Datos:** el primer prototipo conserva una guía estructurada en SQLite con número, cliente, fecha, galpones, pesadas de tara por jaba y pesadas brutas independientes por tanda para machos/hembras, conceptos y pagos. El borrador se serializa dentro de una tabla local `guides`; antes de producción se debe migrar a tablas normalizadas con auditoría e outbox de sincronización. Las lecturas brutas y taras permanecen como origen; los totales se derivan.

**Dependencias:** .NET 10, WPF y Microsoft.Data.Sqlite para el prototipo; proveedor de nube aún abierto. El MVP no necesita servicio disponible para capturar.

**Atajos intencionales:** MVP de un usuario/dispositivo; sin dashboard web ni app móvil; sincronización solo manual; catálogos básicos. Se pospone la operación concurrente, no la integridad de IDs, backups ni el historial de correcciones.

**Operación:** mostrar última sincronización, último error y cantidad pendiente; respaldos verificables; métricas técnicas de sync sin registrar datos comerciales innecesarios. No se requiere guardia 24/7; el operador necesita instrucciones de exportar/restaurar y un contacto de soporte antes de depender del sistema.

## 12. Riesgos y mitigaciones

| Riesgo | Prob. | Impacto | Mitigación |
|---|---|---|---|
| Reglas actuales se interpretan mal por diferencias entre hojas | Alta | Alto | Casos aprobados de buche, reposición, precio, redondeo y pago antes de programar cálculos |
| PC se pierde/daña y el único dato local no se recupera | Media | Alto | Backup local exportable desde MVP; sync nube y restore probado antes de convertirlo en única fuente |
| Sync reintentado crea guía/pago duplicado | Media | Alto | UUID, clave única de número de guía, idempotencia en API y pruebas de retry |
| Usuario no confía en cálculos al cambiar Excel | Media | Alto | Piloto paralelo limitado, conciliación con guías reales y explicación del cálculo |
| Proveedor nube tiene costo o requisitos inesperados | Media | Medio | Comparar costos regionales, backup/retención, inactividad y salida de datos antes de elegir |
| Falta de internet prolongada deja respaldo central atrasado | Media | Alto | Estado de pendientes visible, respaldo local, no bloquear captura y procedimiento de recuperación |
| Se amplía a móvil antes de definir concurrencia | Media | Alto | No habilitar escritura multidispositivo hasta acordar conflictos, auditoría y reglas de sync |

## 13. Lista de lanzamiento

**Ingeniería**
- [ ] Todos los requisitos Must con evidencia de aceptación.
- [ ] Recuperación de borrador y restore de backup probados.
- [ ] Cálculos versionados y conciliados con ejemplos aprobados.
- [ ] Unique constraint para guía y sync idempotente verificados.
- [ ] Estados de sincronización y errores recuperables visibles.

**Diseño**
- [ ] Flujo de captura revisado con la persona operadora.
- [ ] Errores, campos vacíos, conexión perdida, duplicado, borrador y corrección diseñados.
- [ ] Lectura clara de unidades, precios por lote, descuentos, pagos y saldo.

**Datos y analítica**
- [ ] Métricas de pérdida/duplicación, diferencia de cálculo y tiempo de captura instrumentadas sin guardar PII innecesaria.
- [ ] Catálogos iniciales revisados; clientes importados y conciliados.
- [ ] No se importan ventas históricas accidentalmente.

**Operación/soporte**
- [ ] Guía para capturar, corregir, sincronizar, exportar y restaurar disponible.
- [ ] Responsable de nube y procedimiento de acceso/recuperación definidos.
- [ ] Periodo de conciliación y criterio de dejar Excel acordados.

**Seguridad y datos**
- [ ] Jurisdicción, retención y acceso a datos comerciales confirmados.
- [ ] Secretos fuera del cliente y del repositorio; TLS comprobado.
- [ ] Copia/restauración nube revisadas según el plan contratado.

## 14. Supuestos y preguntas abiertas

### Supuestos con nivel de riesgo

- **[Alto]** El número escrito en la guía física es único en el historial activo de esta operación y se puede usar para bloquear duplicados.
- **[Alto]** Una guía puede contener uno o varios lotes por galpón, separados por sexo/categoría, y cada lote conserva un precio/kg.
- **[Alto]** El precio normal se guarda por lote; un ajuste monetario aparte será excepcional y tendrá concepto/motivo.
- **[Alto]** La reposición se registra como monto final manual; otros conceptos podrán tener regla calculada. La clasificación completa de conceptos se cerrará con el negocio.
- **[Medio]** La app puede usar SQLite local y una API con DB Postgres para la nube sin requisitos corporativos aún no mencionados.
- **[Medio]** La guía de papel continúa siendo documento de operación y no hace falta imprimir comprobante desde el MVP.
- **[Medio]** El primer arranque importa solo clientes; las guías empiezan nuevas y no se cargan saldos iniciales heredados.

### Preguntas abiertas

| Pregunta | Responsable | Fecha objetivo |
|---|---|---|
| ¿Qué datos y validaciones del catálogo de clientes se requieren? | Operador + producto | Antes del diseño final de alta de cliente |
| ¿Quién puede agregar o corregir clientes después de la carga inicial? | Responsable del negocio | Antes del flujo de mantenimiento de clientes |
| ¿Cómo se registra aves/jaba, cantidades parciales, tara y promedio por categoría? | Operador + responsable de ventas | Antes de cerrar reglas de peso |
| ¿Cuáles conceptos aparte de buche/reposición existen y cuáles se calculan? | Responsable de ventas | Antes de cerrar motor de cálculos |
| ¿El buche siempre se captura con peso por unidad en kg; cómo se asigna a lote/sexo? | Responsable de ventas | Antes de cerrar ajuste por lote |
| ¿Reposición manual requiere motivo, y puede tener más de una línea? | Responsable de ventas | Antes de cerrar conceptos |
| ¿Qué regla exacta redondea importes y decide saldo cero? | Finanzas | Antes de conciliar piloto |
| ¿Cómo se aplican pagos futuros entre saldo de guía, efectivo, Yape y otras cuentas? | Finanzas | Antes de implementar abonos |
| ¿La fecha de un pago se captura o se toma automáticamente al registrarlo? | Finanzas | Antes de implementar pagos |
| ¿Qué límites de costo, ubicación regional, acceso y retención debe cumplir nube? | Responsable del negocio | Antes de elegir proveedor |
| ¿Qué guardrail de tiempo de captura se considera aceptable? | Operador | Durante línea base del piloto |
| ¿Qué usuarios y permisos tendrá la futura consulta web/móvil? | Responsable del negocio | Antes de Fase 4 |

## 15. Fuentes y artefactos

- Libro legado `VENTAS MODELO.xlsm`, analizado sin ejecutar macros ni modificarlo. El detalle está en [análisis funcional de la plantilla](../analisis-funcional-plantilla-ventas.md).
- Las respuestas de negocio del operador en esta conversación son autoridad para alcance y preferencias; las fórmulas del Excel son evidencia de comportamiento anterior y necesitan aprobación antes de replicarse.
- Fuentes de nube con precios/planes sujetos a cambio: [Supabase pricing](https://supabase.com/pricing), [Supabase billing docs](https://supabase.com/docs/guides/platform/billing-on-supabase), [Firebase pricing](https://firebase.google.com/pricing), [Azure PostgreSQL compute](https://learn.microsoft.com/azure/postgresql/flexible-server/concepts-compute-storage).
