# Sistema visual de Ventas Granja

## Dirección

La interfaz toma de ARKE una presentación oscura, compacta y orientada al trabajo. Conserva la navegación y el flujo de registro de guías de Ventas Granja. La densidad ayuda a capturar pesajes con rapidez; las divisiones finas separan áreas sin convertir cada dato en una tarjeta decorativa.

## Tipografía

- Familia: Plus Jakarta Sans, incluida en `src/VentasGranja.Desktop/Assets/Fonts`.
- Títulos de página: 24 px, semibold.
- Texto de interfaz: 12–13 px.
- Etiquetas y ayudas: 10–11 px.
- Importes y cantidades: numerales tabulares para alinear cifras.

## Color

La paleta oscura es la presentación principal. El tema claro sigue disponible y usa la misma jerarquía de superficies.

| Uso | Oscuro | Claro |
| --- | --- | --- |
| Fondo de aplicación | `#151515` | `#F3F3F3` |
| Navegación | `#1B1B1B` | `#FAFAFA` |
| Superficie | `#202020` | `#FFFFFF` |
| Campo editable | `#292929` | `#FAFAFA` |
| Borde | `#383838` | `#DADADA` |
| Texto principal | `#E5E5E5` | `#242424` |
| Texto secundario | `#B4B4B4` | `#626262` |
| Machos | `#62BFEA` | `#176D91` |
| Hembras | `#E88A7D` | `#B54D4B` |
| Mixto | `#C59AEF` | `#7045A0` |
| Pago Efectivo | `#A3B572` | `#556B2F` |
| Pago Yape | `#BC89E7` | `#7641A8` |
| Pago BCP NC | `#C0A3DE` | `#8B6BB1` |
| Pago BCP Huevos | `#F0B44D` | `#A96809` |
| Pago Caja Ica | `#E67C7C` | `#B33A3A` |
| Pago Otro | `#E6E6E6` | `#4B5158` |

El color identifica estado, sección activa o acción. Las superficies permanecen neutras. No usar gradientes decorativos en la interfaz de trabajo.

## Estructura

- Navegación lateral compacta de 64 px con solo iconos; al pasar el cursor se expande a 184 px y revela los nombres con una transición breve. Los botones conservan ayuda emergente en estado compacto.
- La guía conserva los datos de cabecera arriba, los grupos de galpón y sexo en el área principal, y el resumen de la guía fijo a la derecha.
- Ventas y Clientes usan encabezados compactos, una franja de cifras y listados con columnas alineadas.
- Ajustes conserva el flujo de importación de respaldos existente.

## Componentes y ritmo

- Campos y controles compactos, con esquinas de 4 px y borde fino.
- Separadores horizontales para estructurar listados y secciones.
- Las tablas priorizan alineación de encabezados y valores; los valores numéricos usan numerales tabulares.
- El formulario recorre los galpones en una columna. Cuando un galpón contiene varias secciones, sus tarjetas se muestran en dos columnas; en cada tarjeta Jabas, Aves/jaba y Total aves se alinean en una línea, con Total aves a la derecha; la tabla va antes del precio por kg, que se mantiene abajo de las pesadas. La tabla conserva `Tara`, `Bruto` y `Prom` sin unidades y el promedio general muestra solo el valor.
- La tarjeta de pesaje separa los detalles con divisores finos; el resumen ordena primero Total bruto, luego Total tara y Total neto. Los ajustes aparecen con una transición breve al activar sus casillas. El grupo de pagos se rotula `Pagos`, el saldo final se rotula `Pendiente`, y los descuentos individuales no repiten el galpón y sexo que ya aparecen en el encabezado.
- El título de cada tarjeta de sexo muestra solo el sexo y su ordinal, centrado en la tarjeta; el control de eliminar conserva su lugar a la derecha.
- En modo de descuentos independientes, las casillas de Buche, Reposición, Cargo y Descuento forman una matriz 2×2, sin caja exterior, y reflejan si el concepto está activo. Cargo y Descuento usan solo el campo de monto fijo. Los detalles quedan sin marco externo; Unidades, Peso y Total se reacomodan al ancho disponible. Una línea tenue separa Buche y Reposición cuando coexisten. Estas entradas se quitan desde su casilla, sin tacho.
- El modo General usa las mismas casillas. Buche y Reposición conservan unidades y peso; Cargo y Descuento aceptan solo un monto fijo. Los cargos y descuentos se reflejan por separado en el resumen.
- Pagos usa el selector General/Independiente. Cada alcance muestra una matriz de métodos 2×3 con Efectivo, Yape, BCP NC, BCP Huevos, Caja Ica y Otro. Marcar un método añade su campo de monto; desmarcarlo lo quita. Cada monto acepta expresiones aritméticas como `=500+500+500`; al salir del campo muestra el resultado con dos decimales. Los pagos independientes se alojan debajo del resumen de pesos y venta de cada tarjeta, seguidos por un saldo destacado (venta de tarjeta menos pagos). Los pagos generales se distribuyen entre tarjetas de forma proporcional a la venta de cada una para calcular ese saldo. Los montos se reacomodan en filas completas según el ancho, con el nombre del método sobre cada campo.
- Una guía nueva empieza con los selectores de galpón y sin tarjetas de sexo. Las secciones aparecen cuando el operador pulsa `+ Macho`, `+ Hembra` o `+ Mixto`; los datos existentes de guías antiguas se conservan al cargarlas.
- Machos usa un acento azul cian, Hembras conserva el coral y Mixto usa morado.
- Las filas activas y enfocadas se distinguen con el estado de selección o foco, sin aumentar el peso de todos los bordes.
- El botón primario de confirmar pesaje mantiene un acento verde; el resto de acciones utiliza controles discretos.
- La navegación usa acentos por sección solo en el destino activo.

## Interacción

- Hover y foco muestran el estado de interacción sin alterar la geometría del control.
- Las sugerencias de cliente aceptan cualquier palabra del nombre y comparan sin distinguir tildes; al elegir una sugerencia se conserva el nombre completo original.
- La navegación aplica una escala sutil de 1.02 con una transición breve de 120 ms.
- La rueda del mouse conserva el desplazamiento general de la página; los paneles con desplazamiento propio mantienen su comportamiento actual.
- Los cambios de tema actualizan los recursos de color sin cambiar la estructura ni los datos.

## Criterios de consistencia

- Mantener compacta la captura de información de campo sin reducir legibilidad.
- Mantener unidades donde aclaran el dato, como Precio/kg y Promedio general; los encabezados de la tabla permanecen compactos.
- No reintroducir tarjetas métricas repetidas, sombras pesadas o decoración que compita con el contenido.
- Preservar el comportamiento funcional de guías, descuentos, pagos, ventas, clientes y ajustes al modificar presentación.
