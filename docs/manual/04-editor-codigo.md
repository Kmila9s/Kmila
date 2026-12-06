# 4. Editor de código

[← Proyectos](03-proyectos.md) · [Índice](README.md) · Siguiente: [Editor por bloques →](05-editor-bloques.md)

---

El editor es el corazón de Kmila: aquí **escribes y editas** tu código VHDL. Está
construido sobre *Monaco* —el mismo motor del editor Visual Studio Code—, así que
se siente moderno y cómodo.

![El editor de código con sus partes señaladas](img/kmila_editor_escritorio.png)

1. **La barra del editor** — de izquierda a derecha: **Proyectos › nombre del
   proyecto** y si está **Guardado** (mientras haya cambios es un botón que
   guarda); las **vistas** del diseño; los ajustes de la simulación
   ([Cap. 6](06-simulacion.md)); **Simular** (**F5**) y el menú **⋯** (nuevo
   archivo, guardar, revisar sintaxis, dividir, exportar e importar el proyecto,
   detalles del proyecto, control de versiones, atajos de teclado y el modo
   avanzado). Las vistas son formas de ver y trabajar el mismo diseño:
   - **Código** — el editor de texto VHDL (esta pantalla).
   - **Bloques** — el mismo diseño como bloques arrastrables ([Cap. 5](05-editor-bloques.md)).
   - **Circuito** *(avanzado)* — el esquemático o el flujo de control ([Cap. 8](08-esquematico.md) y [Cap. 9](09-flujo-control.md)).
   - **Visual** — un tablero con LEDs, displays y botones ([Cap. 11](11-runtime-visual.md)).

   A la izquierda está el **árbol** con los archivos del proyecto (en modo
   avanzado también el diseño: entidades, puertos, señales y procesos); abajo,
   la **línea de tiempo** con las ondas. En el teléfono, el árbol se abre con el
   botón de la barra.
2. **El área de edición** — donde escribes tu VHDL. Incluye **resaltado de
   sintaxis** (colores por tipo de palabra), **números de línea** y un **minimapa**
   a la derecha para moverte por archivos largos.
3. **Posición del cursor** — indica la **Línea** y **Columna** actuales (útil
   cuando un error menciona «línea 23»).
4. **Guardar** — con **Ctrl + S** (**⌘ S** en Mac) o el botón de la barra
   mientras haya cambios.

---

## Trabajar con varios archivos

Arriba del área de edición verás las **pestañas de archivo** (por ejemplo
`main.vhd`). Un proyecto puede tener varios archivos abiertos a la vez; haz clic
en cada pestaña para cambiar, y en la **✕** para cerrarla. Para crear uno nuevo
usa **⋯ › Nuevo archivo** o el botón del árbol de archivos — ver
[Cap. 3](03-proyectos.md).

> ✅ **Consejo** — Con dos o más archivos abiertos puedes dividir el editor para
> verlos lado a lado: **⋯ › Dividir editor** (**Ctrl T**).

---

## Ayudas mientras escribes

El editor no solo colorea el código: también te **enseña** mientras trabajas.

### Descripciones al pasar el cursor (tooltips)

Pon el cursor sobre una palabra clave de VHDL y Kmila muestra una tarjeta que la
explica. Por ejemplo, sobre `STD_LOGIC` aparece su descripción y la lista de los
nueve valores lógicos de la norma IEEE (`'0'`, `'1'`, `'Z'`, `'X'`, …):

![Tooltip de ayuda sobre el tipo STD_LOGIC](img/kmila_editor_tooltip_tipo_escritorio.png)

> 💡 **¿Sabías que…?** Estas ayudas están traducidas a los siete idiomas de la
> interfaz, así que las lees en tu propio idioma.

### Autocompletado inteligente

Al empezar a escribir ciertas estructuras (como un `process`), Kmila ofrece
**plantillas** listas con variantes pedagógicas (proceso combinacional, proceso
síncrono con *reset*, etc.) para guiarte hacia el estilo correcto. Elige una de
la lista y se inserta por ti.

---

## Detección de errores en vivo

No necesitas compilar para empezar a ver problemas. El editor **subraya** lo que
está mal y, al pasar el cursor, muestra un mensaje claro con una **sugerencia de
arreglo** y su código de diagnóstico:

![Error subrayado con mensaje y sugerencia](img/kmila_editor_diagnostico_escritorio.png)

En el ejemplo, al escribir `STD_LOGI` (mal escrito) Kmila avisa *«Unknown port
type 'STD_LOGI'. Did you mean 'std_logic'?»* justo donde está el error, **antes
de compilar**.

> ✅ **Consejo** — Los mensajes técnicos de compilación se muestran en inglés por
> diseño (coinciden con las herramientas estándar de la industria). En el
> [Cap. 18](18-solucion-de-problemas.md) traducimos y explicamos los más comunes.

Cuando quieras una revisión completa, usa **⋯ › Revisar sintaxis**; los
errores aparecen en la línea de tiempo (en modo avanzado, en la pestaña
**Problemas**) — lo vemos en el [Cap. 6](06-simulacion.md).

---

## ¿Y ahora qué?

Con tu código listo, el siguiente paso es **simularlo** para ver cómo se comporta:

- Prefieres construir el diseño sin escribir texto → [Cap. 5: Editor por bloques](05-editor-bloques.md).
- Listo para simular → [Cap. 6: Simular tu diseño](06-simulacion.md).

---

[← Proyectos](03-proyectos.md) · [Índice](README.md) · Siguiente: [Editor por bloques →](05-editor-bloques.md)
