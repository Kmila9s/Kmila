---
name: Kmila
description: Estudio para aprender y depurar HDL sin FPGA físico (sistema «B · Estudio», UI1)
colors:
  kmila-blue: "#3c82f6"
  kmila-blue-hover: "#2563eb"
  accent-text: "#2563eb"
  accent-ink: "oklch(0.183 0.031 263)"
  rail: "oklch(0.955 0.008 255)"
  canvas: "oklch(0.993 0.003 255)"
  panel: "oklch(0.975 0.006 255)"
  raised: "oklch(0.935 0.012 255)"
  pop: "oklch(0.995 0.002 255)"
  line: "oklch(0.905 0.012 255)"
  line-strong: "oklch(0.855 0.016 255)"
  edge: "oklch(0.585 0.030 257)"
  text: "oklch(0.210 0.035 265)"
  text-2: "oklch(0.370 0.035 260)"
  text-3: "oklch(0.470 0.030 257)"
  ok: "#047857"
  warn: "#92400e"
  err: "#b91c1c"
  focus: "#2563eb"
  wave-in: "#3c82f6"
  wave-out: "#c2620a"
  wave-internal: "#7c4fe0"
  wave-clock: "#059669"
typography:
  display:
    fontFamily: "IBM Plex Sans, system-ui, -apple-system, Segoe UI, Noto Sans, sans-serif"
    fontSize: "clamp(1.35rem, 1.1rem + 1vw, 1.9rem)"
    fontWeight: 600
    lineHeight: 1.2
  headline:
    fontFamily: "IBM Plex Sans, system-ui, sans-serif"
    fontSize: "clamp(1.125rem, 1rem + 0.4vw, 1.3rem)"
    fontWeight: 600
    lineHeight: 1.35
  title:
    fontFamily: "IBM Plex Sans, system-ui, sans-serif"
    fontSize: "0.875rem"
    fontWeight: 600
    lineHeight: 1.35
  body:
    fontFamily: "IBM Plex Sans, system-ui, sans-serif"
    fontSize: "0.8125rem"
    fontWeight: 400
    lineHeight: 1.5
  reading:
    fontFamily: "IBM Plex Sans, system-ui, sans-serif"
    fontSize: "clamp(0.94rem, 0.90rem + 0.15vw, 1.00rem)"
    fontWeight: 400
    lineHeight: 1.65
  label:
    fontFamily: "IBM Plex Sans, system-ui, sans-serif"
    fontSize: "0.75rem"
    fontWeight: 500
    lineHeight: 1.35
  code:
    fontFamily: "IBM Plex Mono, JetBrains Mono, ui-monospace, SF Mono, Menlo, Consolas, monospace"
    fontSize: "0.84375rem"
    fontWeight: 400
    lineHeight: 1.5
rounded:
  s: "0.1875rem"
  base: "0.3125rem"
  pop: "0.4375rem"
  card: "0.5rem"
  pill: "62.5rem"
spacing:
  sp-1: "0.25rem"
  sp-2: "0.5rem"
  sp-3: "0.75rem"
  sp-4: "1rem"
  sp-5: "1.5rem"
  sp-6: "2rem"
  gap: "clamp(0.5rem, 0.4rem + 0.3vw, 0.75rem)"
  tap: "2.75rem"
  ctl-h: "1.875rem"
  bar-h: "2.875rem"
components:
  button-run:
    backgroundColor: "{colors.kmila-blue}"
    textColor: "{colors.accent-ink}"
    rounded: "{rounded.base}"
    height: "{spacing.ctl-h}"
    padding: "0 0.6875rem"
  button-run-hover:
    backgroundColor: "{colors.kmila-blue-hover}"
  button-run-running:
    backgroundColor: "{colors.raised}"
    textColor: "{colors.text}"
  button-icon:
    backgroundColor: "transparent"
    textColor: "{colors.text-2}"
    rounded: "{rounded.base}"
    size: "{spacing.ctl-h}"
  button-icon-hover:
    backgroundColor: "{colors.raised}"
    textColor: "{colors.text}"
  segmented:
    backgroundColor: "{colors.canvas}"
    rounded: "{rounded.pop}"
    padding: "0.1875rem"
  segmented-option-selected:
    backgroundColor: "{colors.raised}"
    textColor: "{colors.text}"
  chip:
    backgroundColor: "transparent"
    textColor: "{colors.text-2}"
    typography: "{typography.code}"
    rounded: "{rounded.base}"
    height: "{spacing.ctl-h}"
  page-bar:
    backgroundColor: "{colors.panel}"
    textColor: "{colors.text}"
    height: "{spacing.bar-h}"
  rail:
    backgroundColor: "{colors.rail}"
    textColor: "{colors.text-3}"
  drawer:
    backgroundColor: "{colors.panel}"
    textColor: "{colors.text}"
  menu:
    backgroundColor: "{colors.pop}"
    textColor: "{colors.text}"
    rounded: "{rounded.pop}"
---

# Design System: Kmila

## 1. Overview

**Creative North Star: "El banco de laboratorio"**

Kmila es una mesa de trabajo de electrónica digital: el código, las ondas y el lienzo con LEDs y botones están juntos, iluminados con una luz pareja y sin adornos. Quien la usa es un estudiante de ESCOM que escribe VHDL, simula y mira las señales en la laptop, en una tableta o en el teléfono. La interfaz se comporta como un IDE denso pero calmado. El contenido (el diseño, sus señales y lo que dicen los errores) lleva el color; el marco se queda en neutros azulados.

La densidad cambia con el modo. **Simple** muestra lo que hace falta para escribir, simular y ver las ondas. **Avanzado** abre el estudio completo: árbol del diseño, inspector, vista Circuito, problemas, salida y ejecuciones. Los dos modos usan el mismo sistema; Avanzado no cambia de estilo, solo deja ver más superficie.

El sistema rechaza explícitamente lo que tenía la app antes de UI1: unos 40 controles visibles a la vez en el Editor, una barra lateral con 20 entradas, un dock de 9 pestañas, modales como primera respuesta y recorridos guiados que tapaban la pantalla. También rechaza el emoji a color, las píldoras de color por todos lados y cualquier medida fija en píxeles.

**Key Characteristics:**
- Restringido: neutros con un tinte azul de hue 255–265 y un solo acento, el azul de Kmila.
- Plano: la profundidad sale de la escala tonal rail → canvas → panel → raised; la sombra solo aparece en lo que flota.
- Denso como un IDE (texto de interfaz de 13 px), pero con lectura cómoda en las lecciones (70ch).
- Fluido: todo en rem, %, fr, clamp() o cqi; nada en px salvo bordes de 1px (regla 29).
- Responsivo completo de 390 a 1440 y en horizontal, con objetivos táctiles de 44 px (regla 27).
- Claro y oscuro con los mismos nombres de token; el tema sigue al sistema por defecto.

## 2. Colors

Un azul de laboratorio sobre neutros fríos casi blancos (o casi tinta, en el tema oscuro). El color que no sea el azul o los neutros tiene que significar algo: un estado o una dirección de señal.

### Primary
- **Azul Kmila** (`kmila-blue`): Simular y las acciones principales, la opción activa del segmentado subrayado y el anillo de las sugerencias. Su versión más profunda (`kmila-blue-hover`) es el hover del botón principal. El texto sobre el azul es **Tinta de acento** (`accent-ink`), nunca blanco: el par azul/tinta da el contraste en los dos temas. Para el azul como texto o enlace se usa `accent-text`, que pasa 4.5:1 sobre el canvas.

### Neutral
- **Riel** (`rail`): fondo del riel de navegación, el tono más hundido del marco.
- **Lienzo** (`canvas`): donde vive el contenido: el código, la línea de tiempo y el fondo de los segmentados.
- **Panel** (`panel`): barras de página, árbol, inspector y cajones.
- **Elevado** (`raised`): hover, fila seleccionada y opción elegida del segmentado.
- **Flotante** (`pop`): menús y popovers.
- **Línea** (`line`, `line-strong`): divisores y bordes de contenedores. `line-strong` para chips y separadores que deben verse.
- **Borde de control** (`edge`): el borde de un campo o control interactivo; pasa 3:1 contra su fondo.
- **Texto** (`text`, `text-2`, `text-3`): títulos y valores, texto de interfaz, texto secundario e íconos en reposo.

### Tertiary
- **Estado** (`ok`, `warn`, `err`): éxito, advertencia y error, con sus fondos traslúcidos `--warn-bg` y `--err-bg` al 10–16 %. Solo marcan un estado real (un problema, un veredicto, un guardado fallido).
- **Señales** (`wave-in`, `wave-out`, `wave-internal`, `wave-clock`): el color de una señal dice su dirección: entrada, salida, interna o reloj. Se usa igual en las ondas, el esquemático, los puertos del inspector y el lienzo Visual.
- **Sintaxis** (`--tk-kw`, `--tk-type`, `--tk-str`, `--tk-num`, `--tk-fn`, `--tk-com`): el resaltado de VHDL en Monaco y en los bloques de código de las lecciones.

### Named Rules
**The One Blue Rule.** El azul de Kmila es el único acento. Va en la acción principal de cada barra y en la selección; si una pantalla tiene tres botones azules, sobran dos.

**The Meaningful Hue Rule.** Fuera del azul, un color solo aparece si dice un estado o una dirección de señal. Ninguna tarjeta, ícono ni categoría lleva color decorativo.

**The Two Themes, One Name Rule.** Todo color se pide por su token semántico (`--canvas`, `--text-2`, `--err`…); el tema oscuro redefine el valor, nunca el nombre. Los nombres viejos (`--surface-*`, `--text-default`, `--slate-*`) quedan solo para lo que aún no se migra.

## 3. Typography

**Body Font:** IBM Plex Sans (con system-ui)
**Label/Mono Font:** IBM Plex Mono (con JetBrains Mono, ui-monospace)

**Character:** Una sola familia sans, técnica y humanista, para toda la interfaz; su pareja mono para el código, los valores de señal, los tiempos y los chips de configuración. La jerarquía sale del tamaño y del peso, no de una segunda familia.

### Hierarchy
- **Display** (600, clamp 1.35–1.9rem, 1.2): el título de Inicio y de las portadas de Aprender.
- **Headline** (600, clamp 1.125–1.3rem, 1.35): títulos de página en la `KPageBar`.
- **Title** (600, 0.875rem, 1.35): encabezados de sección, del inspector y de los cajones.
- **Body** (400, 0.8125rem, 1.5): el texto de la interfaz. Denso a propósito, como un IDE.
- **Reading** (400, clamp 0.94–1rem, 1.65): el cuerpo de las lecciones y los enunciados. En modo lectura va en una columna de `--read-w` (70ch).
- **Label** (500, 0.75rem): etiquetas de campos, metadatos y contadores.
- **Code** (400, 0.84375rem, Plex Mono): el editor, los valores de las ondas, los chips y los tiempos.

### Named Rules
**The Mono Means Data Rule.** La mono se usa para lo que es dato del diseño (código, valores, tiempos, nombres de puertos), nunca para decorar un título.

**The rem Rule.** Ningún tamaño de letra va en px: todo está en rem o en clamp(), para que crezca con el tamaño de letra que el usuario elige en Ajustes.

## 4. Elevation

El sistema es plano en reposo. La profundidad se lee por tono: el riel es el tono más bajo, el lienzo el más claro, los paneles y barras quedan entre ambos y lo seleccionado sube a `raised`. Las sombras se reservan para lo que flota sobre la página: menús, popovers y cajones, que además llevan detrás un velo (`--scrim`).

### Shadow Vocabulary
- **Flotante** (`box-shadow: 0 0.625rem 1.875rem oklch(0.21 0.035 265 / 0.16)`; en oscuro, al 0.6 sobre un tono casi negro): menús `KMenu`, popovers `KPopover` y cajones `KDrawer`.
- **Foco** (`outline: 0.125rem solid var(--focus)`): el anillo de foco de teclado. Es un contorno, no una sombra.

### Named Rules
**The Flat-By-Default Rule.** Una superficie que no flota no lleva sombra. Si una tarjeta necesita sombra para separarse, le falta un cambio de tono o un borde de `--line`.

## 5. Components

Todos los controles son del mismo alto (`--ctl-h`, 1.875rem con puntero fino) y en pantallas táctiles crecen a `--tap` (2.75rem). Las esquinas son suaves y pequeñas: 0.3125rem en controles, 0.4375rem en menús y segmentados.

### Buttons
- **Shape:** esquinas apenas redondeadas (0.3125rem).
- **Principal (Simular / Ejecutar):** fondo azul Kmila, texto en tinta de acento, peso 600, ícono a la izquierda. Mientras corre se vuelve neutro (`raised` con borde `edge`) y dice Detener.
- **Ícono:** cuadrado de `--ctl-h`, transparente, ícono en `text-2`; en hover y cuando su menú está abierto pasa a `raised` y `text`. Deshabilitado baja a 45 % de opacidad.
- **Fantasma / secundario (`kmila-btn--ghost`):** sin relleno, borde de línea; el azul solo como texto (`accent-text`).
- **Hover / Focus:** transiciones de color de 180 ms con `--ease` (cubic-bezier 0.22, 1, 0.36, 1); el foco es el contorno de 0.125rem en `--focus`.

### Chips
- **Style:** contorno de `line-strong`, sin relleno, texto mono en `text-2`, al alto de un control. Resumen una configuración (FPGA, duración, reloj) y se tocan para cambiarla.
- **State:** hover o abierto pasa el texto a `text` y el borde a `edge`; `is-warn` tiñe borde y texto con `warn`.

### Segmented control (`KSegmented`)
- La única fila de opciones excluyentes de la app: vistas del editor, pestañas de la línea de tiempo, unidades, tema, nivel de registros, filtros. Fondo `canvas`, borde `line`, opción elegida en `raised`.
- Variantes: `--underline` (pestañas con subrayado azul), `--fill` (opciones de igual ancho) y `--wrap` (se parte en renglones en pantallas angostas). Es `tablist` o `radiogroup` según el caso.

### Cards / Containers
- **Corner Style:** 0.5rem.
- **Background:** `panel` sobre `canvas`, con borde de `line`.
- **Shadow Strategy:** ninguna (ver Elevation).
- **Internal Padding:** `--sp-3` a `--sp-5`, fluido.
- Las listas (proyectos, registros, lecciones de un módulo) son filas separadas por línea, no rejillas de tarjetas iguales.

### Inputs / Fields
- **Style:** fondo `canvas`, borde `edge`, esquina 0.3125rem, alto de control.
- **Focus:** contorno de `--focus`.
- **Error / Disabled:** el error se dice en texto junto al campo, con qué pasó, dónde y qué hacer (regla 25); el borde toma `err`.

### Navigation
- **Riel (`AppRail`):** columna de íconos con etiqueta sobre `rail`; reposo en `text-3`, hover en `panel` y `text`, activo marcado con `aria-current`. Abajo, Ajustes y la cuenta. Mientras corre una simulación muestra su avance con pausar, reanudar y detener. En el teléfono baja y se vuelve la barra de navegación inferior; en pantallas bajas se compacta.
- **Barra de página (`KPageBar`):** pegajosa arriba de cada página, de borde a borde de `main`, fondo `panel`: regreso, título y acciones a la derecha. Nada de su contenido se sale de ella.

### Drawers, menus and hints
- **`KDrawer`:** panel lateral (o de abajo en el teléfono) sobre `panel` con velo; reemplaza a los modales para crear proyectos, abrir ejemplos, el índice de la lección y el control de versiones. Con `InlineFrom` se vuelve columna fija en pantallas anchas. `Side="center"` es la única forma de diálogo: tarjeta centrada desde 40em y hoja inferior en el teléfono, con la misma pila de capas (Esc, foco atrapado, Atrás de Android); la usa «Guardar acomodo».
- **`KMenu` (⋯):** las acciones secundarias de una barra van aquí, con atajo y detalle a la derecha.
- **`KHint` (sugerencia):** recuadro corto en su sitio, borde azul al 35 % sobre `line`, que se cierra con × y no vuelve; reemplaza a los recorridos guiados.

### Mesa de trabajo del Editor (Avanzado, desde 64em)
- **Zonas y pilas:** izquierda, derecha y abajo, cada una con pilas de paneles en pestañas (`KSegmented` subrayado sobre `panel`), partidas o flotantes. Los divisores son un canal de `--wb-gap` con línea guía `line-strong` que se vuelve `edge` al tomarlo; se mueven con flechas. Un panel se arrastra por su pestaña (o por el asa de una sección) y una vista previa `edge` al 35 % dice dónde caerá. Toda medida en %, rem y variables (`--wb-left`, `--wb-head`), nunca px.
- **Dos vistas del lienzo:** lado a lado o una sobre otra; la vista de trabajo lleva un anillo de 1px `--focus`.
- **Qué se ve y dónde:** «dónde» es uno para todas las vistas; «qué se ve» es por vista (⋯ › Vista). Los cambios son borrador hasta «Guardar acomodo», que pregunta si es para todos los proyectos o solo para este (`.kmila-layout.json`, viaja con el proyecto). Simple y las pantallas angostas conservan los cajones de UI1.

### Waveform viewer (signature)
La línea de tiempo pinta cada señal con su color de dirección. Hay dos estilos que se eligen en la barra del visor y en Ajustes: **Kmila** (filas de 2.5rem, el de siempre) y **Clásico** (filas de 1.625rem, buses como hexágonos con el valor dentro y tramos U/X/Z con borde rojo punteado). El alto de fila es un token en rem que el visor mide; el SVG nunca fija px.

## 6. Do's and Don'ts

### Do:
- **Do** pedir cada color por su token semántico (`--canvas`, `--panel`, `--text-2`, `--edge`, `--err`) y dejar que el tema cambie el valor.
- **Do** medir todo en rem, %, fr, clamp() o cqi; las únicas excepciones son `1px` de borde, `0` y `var(--tap)` (regla 29, vigilada por `fixed_sizes`).
- **Do** probar cada pantalla a 390×844, 844×390, 768×1024, 1024×768 y 1440×900, en Simple y Avanzado, sin desborde ni controles tapados, con 44 px de objetivo táctil en el teléfono (regla 27).
- **Do** poner las acciones secundarias en el menú ⋯ y dejar una sola acción principal azul por barra.
- **Do** explicar con una sugerencia (`KHint`) o un estado vacío que enseña, en el lugar donde hace falta.
- **Do** usar íconos de línea (Bootstrap Icons) en `text-2`/`text-3`.

### Don't:
- **Don't** usar emoji a color en la interfaz, las figuras ni las lecciones.
- **Don't** volver a la sobrecarga de antes de UI1: 40 controles visibles en el Editor, una barra lateral de 20 entradas o un dock de 9 pestañas.
- **Don't** abrir un modal como primera respuesta; primero un cajón, un menú o algo en línea. Cuando una pregunta sí necesita respuesta (el alcance de «Guardar acomodo»), es un `KDrawer` centrado, nunca un Modal de Bootstrap sobre un cajón.
- **Don't** volver a los recorridos guiados que oscurecen la pantalla.
- **Don't** fijar anchos, altos, fuentes ni separaciones en px.
- **Don't** usar `<article>`: `blazor.bootstrap.css` le pone relleno con `!important` desde 641 px. Usar `<section>` o `<div>`.
- **Don't** poner sombra a una superficie que no flota, ni bordes laterales de color como acento de tarjetas o avisos.
- **Don't** usar un color que no signifique un estado o una dirección de señal; si alguien puede adivinar la categoría de un elemento solo por su color decorativo, sobra el color.
- **Don't** poner texto blanco sobre el azul de Kmila; el texto sobre el acento es `accent-ink`.
