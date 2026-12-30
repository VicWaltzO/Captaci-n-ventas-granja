# Dirección visual: Mesa clara

**Estado:** seleccionada por el usuario para la primera versión de escritorio.

## Idea central

La pantalla se siente tranquila y precisa, inspirada en la claridad de las interfaces de Apple. La venta debe leerse como una operación continua: identificar guía y cliente, capturar el lote y sus pesos, ver los cálculos y confirmar. El operador conserva contexto mientras trabaja.

## Reglas de interfaz

- Captura como superficie principal; navegación lateral breve y estable.
- Número de guía, cliente y fecha arriba, antes del detalle.
- El número de guía se elige entre los códigos `1A`–`12C` con sufijos A, B o C; la fecha se muestra como `dd/MM/yyyy` y se elige en el calendario.
- Un lote aparece listo al entrar. “Agregar galpón o lote” queda disponible sin competir con la captura principal.
- El lote muestra galpón, sexo/categoría, precio por kg, jabas y aves.
- Los registros de peso presentan machos y hembras en tablas paralelas; cada sexo admite filas variables. El azul más vivo distingue machos y el coral cálido distingue hembras, además de sus encabezados textuales.
- Pesos de tara y bruto se distinguen por método. Cada bruto incluye su número de jabas; la tara conserva las lecturas por jaba.
- Buche y Reposición se agregan con botones separados. Pueden mostrarse uno, el otro o ambos cuando correspondan.
- Un resumen lateral persistente muestra venta, ajustes, pagos y saldo pendiente. El resultado cambia con los datos capturados.
- Guardado local y sincronización tienen estados con texto explícito. El color acompaña el mensaje, pero no lo reemplaza.
- El modo claro y oscuro se alternan con un botón de icono en la barra superior; el tema elegido se conserva en la configuración local. El tema oscuro usa un lienzo casi negro, superficies azul grafito y acentos coral. El azul brillante queda reservado al campo de pesaje activo.
- Cada tabla muestra su cantidad de filas y un resultado Prom centrado. El detalle del cálculo aparece al pasar sobre el promedio; el resumen estima también el total de aves.
- Los errores se presentan cerca del campo y describen cómo continuar.

## Lenguaje visual inicial

- Fondos neutros claros, superficies blancas y separadores discretos.
- Azul reservado para acciones principales, foco y selección; evitar adornos de color.
- Plus Jakarta Sans para la interfaz y cifras tabulares para pesos, precios y montos.
- Espaciado generoso entre bloques y compacto dentro de una tanda o lista de lecturas.
- Controles con etiquetas explícitas, unidades junto a cada valor y estados de teclado visibles.
- La interfaz se escala para escritorio Windows y debe seguir siendo legible a 1280 × 720.

Estos son principios de dirección, no una paleta final. Colores, medidas, familia tipográfica y componentes se validarán en el siguiente prototipo.

## Referencias y límites

- [Apple Human Interface Guidelines: Sidebars](https://developer.apple.com/design/human-interface-guidelines/sidebars) inspira agrupación lateral sencilla; no implica copiar componentes de macOS.
- [Agrinous: Create sale lot](https://support.agrinous.com.au/create-sale-lot-from-auction-pen-screen) aporta referencia de captura operativa de lotes.
- [Ornithon](https://valcotech.co.za/) aporta contexto del rubro avícola.
- Las propuestas HTML en [`../.impeccable/mocks/decision/`](../.impeccable/mocks/decision/) usan datos ficticios y no son la aplicación funcional.
- La referencia práctica actualizada es [`mesa-clara-practica.html`](../.impeccable/mocks/decision/mesa-clara-practica.html); conserva la estructura de dos sexos, amplía las filas y agrega conceptos bajo demanda.
