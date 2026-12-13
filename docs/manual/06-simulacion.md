# 6. Simular tu diseño

[← Editor por bloques](05-editor-bloques.md) · [Índice](README.md) · Siguiente: [Formas de onda →](07-formas-de-onda.md)

---

Simular es **hacer que tu diseño «corra»** en la computadora para ver cómo se
comporta: cómo cambian sus señales con el tiempo, si el reloj avanza bien, si las
salidas son las esperadas. Todo esto sin una tarjeta FPGA física.

El flujo es siempre el mismo:

> **1) Ajustas** cómo quieres simular → **2) Simulas** (Kmila compila primero si
> hace falta) → **3) Revisas** los resultados (ondas, visual, paso a paso).

---

## Los ajustes de la simulación

Dónde están depende del modo (ver [Cap. 2](02-interfaz-general.md)):

- **Simple** — en el **chip de simulación** de la barra del editor (muestra la
  FPGA, la duración y el reloj). Tócalo para cambiarlos.
- **Avanzado** — en la sección **Simulación** del **inspector** (la columna de
  la derecha); pulsa **Editar** para cambiarlos.

![Los ajustes de la simulación](img/kmila_runbar_escritorio.png)

1. **FPGA** — la tarjeta de referencia (para estimar recursos; ver
   [Cap. 10](10-entidades-y-recursos.md)). Sin FPGA no se puede simular: Kmila
   te lo dice y abre la lista para que elijas una.
2. **Duración** y **unidad** — cuánto tiempo «simulado» quieres correr y en qué
   unidad (**ns**, **µs**, **ms**… hasta segundos, minutos u horas para corridas
   largas).
3. **Reloj del sistema** — la frecuencia del reloj en **MHz**. Puedes
   personalizarla por proyecto; **Restablecer al valor de la FPGA** la regresa.
4. *(Avanzado)* **Qué se ejecuta** — el **punto de entrada** del proyecto o el
   **archivo activo** (o **Elegir un archivo…** si aún no hay punto de entrada).
5. *(Avanzado)* **Velocidad** — **Rápido** o **Visual** (ver abajo).

Después pulsa **Simular** (o **F5**) en la barra del editor. Mientras corre, el
botón se vuelve **Detener**, y la cabecera de la **línea de tiempo** muestra el
avance con **Pausar** y **Reanudar**. Para solo revisar que el diseño compile,
sin simular, usa **⋯ › Revisar sintaxis**.

### Rápido vs. Visual

| Modo | Qué hace | Cuándo usarlo |
|---|---|---|
| **Rápido** | Simula de corrido y te muestra las **formas de onda al final**. Optimizado para corridas largas. | Cuando solo quieres el resultado. |
| **Visual** | Simula **en vivo**, paso a paso, y puedes poner *breakpoints*. | Cuando quieres **ver** qué pasa mientras ocurre. |

---

## Darle entradas a tu diseño

Un diseño necesita que «algo» mueva sus entradas (como el reset, el run, etc.).
En modo avanzado, la sección **Estímulos** del inspector te deja elegir entre
dos formas:

### Opción 1 — Momentos de puerto

Defines, para cada entrada, una lista de **momentos**: en qué instante cambia y
a qué valor.

![Editor de estímulos](img/kmila_puertos_estimulos_escritorio.png)

1. **Cada entrada** (reset, run, …) se configura por separado.
2. **Un «momento»** se define con tres datos: **Tiempo** (el instante),
   **Escala** (ns/µs/ms) y **Valor** (0, 1, …). Por ejemplo, *reset = 1 en el
   instante 50 µs*.
3. Pulsa **«Añadir momento»** para agregar más cambios. La línea de arriba
   muestra visualmente las transiciones que programaste.

Además, cualquier señal puede marcarse como **reloj** con un interruptor, para
que conmute automáticamente.

### Opción 2 — Testbench VHDL

Si tu proyecto incluye un archivo `_tb.vhd`, ese *testbench* escribe en VHDL cómo
estimular el diseño (genera el reloj, aplica el reset, etc.). Es la forma habitual
para diseños más grandes. Elige **Testbench VHDL** como estímulo, escoge el
archivo y pulsa **Simular**.

---

## Guardar tus ajustes de simulación

¿Usas siempre la misma duración, reloj y estímulos? En modo avanzado, al editar
la sección **Simulación** del inspector puedes **guardarlos con nombre**
(**Guardar como…**), **cargar** una configuración guardada, **guardar cambios**
sobre la que tienes cargada o **eliminarla**.

> 💡 **¿Sabías que…?** Esto te deja tener, por ejemplo, una config «prueba rápida»
> y otra «corrida larga» y cambiar entre ellas con un clic.

---

## Después de simular: ¿dónde veo los resultados?

Abajo del editor está la **línea de tiempo**:

- **Ondas** — las señales en el tiempo → [Cap. 7](07-formas-de-onda.md).
- *(Avanzado)* **Problemas** — cada error y aviso con su archivo y línea.
- *(Avanzado)* **Salida** — el registro de la compilación y la simulación.
- *(Avanzado)* **Ejecuciones** — tus corridas guardadas → [Cap. 12](12-ejecuciones-y-replay.md).

Y en la barra del editor, la vista **Visual** muestra el tablero con LEDs y
displays → [Cap. 11](11-runtime-visual.md). Al terminar, la cabecera de la línea
de tiempo te deja avanzar **paso a paso** → [Cap. 12](12-ejecuciones-y-replay.md).

> ⚠️ **Atención** — Si la compilación marca errores, en modo simple la cabecera
> de la línea de tiempo muestra cuántos hay y dónde está el primero (tócalo para
> ir a esa línea); en modo avanzado, la pestaña **Problemas** los lista todos. El
> [Cap. 18](18-solucion-de-problemas.md) explica los errores más comunes.

---

[← Editor por bloques](05-editor-bloques.md) · [Índice](README.md) · Siguiente: [Formas de onda →](07-formas-de-onda.md)
