# 3. Proyectos: crear, abrir, plantillas y archivos

[← La interfaz de un vistazo](02-interfaz-general.md) · [Índice](README.md) · Siguiente: [Editor de código →](04-editor-codigo.md)

---

En Kmila, **todo tu trabajo vive dentro de un proyecto**: los archivos VHDL, los
bancos de prueba, la configuración de simulación y el historial de ejecuciones.
Este capítulo te muestra cómo crear proyectos, abrirlos y manejar sus archivos.

## La pantalla de Proyectos

Haz clic en **Proyectos** (en el riel) para ver tu biblioteca:

![Pantalla de Proyectos con sus acciones señaladas](img/kmila_proyectos_escritorio.png)

1. **Importar** — trae un proyecto de un paquete `.kmila` (ver «Exportar e
   importar» más abajo).
2. **Abrir un ejemplo** — abre la galería de ejemplos incluidos (y los que tú
   guardaste); elige uno y Kmila lo crea y lo abre, listo para simular.
3. **Nuevo proyecto** — empieza uno desde una plantilla (ver más abajo).
4. **Buscar** — filtra tus proyectos escribiendo parte del nombre.
5. **La lista** — cada fila es un proyecto, con su nombre, su descripción y
   cuándo lo abriste; **el último que abriste va primero**. **Toca una fila para
   abrirla.** Su menú **⋯** tiene **Abrir proyecto**, **Detalles del
   proyecto**, **Exportar proyecto** y **Eliminar proyecto**.

---

## Crear un proyecto nuevo

Al pulsar **Nuevo proyecto** se abre, a un lado, el panel **Nuevo proyecto**
con la lista **Elegir una plantilla**. Una *plantilla* es solo un punto de partida con archivos de
ejemplo; **siempre puedes cambiar todo después**.

![Panel para elegir plantilla y nombrar el proyecto](img/kmila_plantillas_proyecto_escritorio.png)

1. **Elige una plantilla** según lo que vayas a hacer:

   | Plantilla | Ideal para… |
   |---|---|
   | **Esqueleto vacío** | Empezar de cero con lo mínimo que ya compila y corre. |
   | **Tarea académica** | Entregas escolares: trae carpetas `src/`, `tb/` y `docs/`. |
   | **Biblioteca VHDL** | Crear un paquete reutilizable por otros proyectos. |
   | **Máquina de estados Moore** | Practicar una FSM con el patrón IDLE / WORK / DONE. |
   | **Contador genérico** | Un contador configurable con *reset*, *enable* y acarreo. |

2. **Escribe el nombre** del proyecto (es obligatorio, lo marca el asterisco
   `*`). Debajo verás el nombre de la carpeta que tendrá.
3. **Pulsa «Crear un proyecto»**. Kmila lo crea y te lleva directo al editor.

> ✅ **Consejo** — ¿No sabes cuál elegir? Usa **Esqueleto vacío** para
> experimentar o **Contador genérico** para ver algo funcionando enseguida.

---

## Abrir, renombrar o borrar un proyecto

- **Abrir**: toca su fila (o **⋯ › Abrir proyecto**).
- **Renombrar o cambiar la descripción**: **⋯ › Detalles del proyecto** (también
  desde el menú **⋯** del editor). Renombrar no mueve sus archivos.
- **Eliminar**: **⋯ › Eliminar proyecto**; Kmila te pide confirmarlo.

> ⚠️ **Atención** — Borrar un proyecto quita su contenido de tu equipo. Si te
> interesa conservarlo, **expórtalo primero** (ver «Exportar e importar» más
> abajo).

---

## Los archivos de un proyecto

Dentro del editor, el **árbol** de la izquierda lista todos los archivos del
proyecto (en el teléfono, ábrelo con el botón de la barra del editor):

![Archivos del proyecto en el árbol del editor](img/kmila_archivos_proyecto_escritorio.png)

Reconocerás estos tipos:

- **`.vhd` / `.vhdl`** — tu código VHDL (el diseño).
- **`_tb.vhd`** — un *testbench* o banco de pruebas (código que estimula tu
  diseño automáticamente).
- **`.bvhdl`** — el diseño guardado como **bloques** (ver [Cap. 5](05-editor-bloques.md)).
- **`.kviz`** — la configuración del **tablero visual** (ver [Cap. 11](11-runtime-visual.md)).

Para **añadir un archivo** usa el botón del árbol de archivos o **⋯ › Nuevo
archivo** en la barra del editor; para abrir uno, haz clic en su nombre. El menú
de cada archivo te deja renombrarlo, borrarlo o marcarlo como **punto de
entrada** (el archivo que se simula).

---

## Guardar tu trabajo

En cuanto hay cambios sin guardar, la barra del editor lo dice junto al nombre
del proyecto; ese aviso es también el botón para **guardar**. Cuando todo está
guardado verás **Guardado**.

> ✅ **Consejo** — El atajo **Ctrl+S** (⌘S en macOS) guarda rápido. Para llevar
> un historial de versiones de tu proyecto, usa el **control de versiones**
> ([Cap. 13](13-control-de-versiones.md)).

---

## Exportar e importar (llevar un proyecto a otra parte)

Un proyecto viaja como un **paquete** `.kmila` (un solo archivo). Puedes:

- **Exportar** un proyecto para respaldarlo o compartirlo con un compañero o tu
  profesor: **⋯ › Exportar proyecto** en su fila de Proyectos o en el editor, o
  **Ajustes › Paquetes de proyecto**.
- **Importar** un paquete que te hayan pasado: **Importar** en Proyectos,
  **⋯ › Importar proyecto…** en el editor o **Ajustes › Paquetes de proyecto**.
  Kmila te pregunta si lo quieres como **proyecto** o guardarlo como **ejemplo**
  tuyo (aparece en «Abrir un ejemplo»). Si el archivo no es un paquete válido,
  te dice por qué y en qué parte se rompe.

> 💡 **¿Sabías que…?** El paquete incluye los archivos del proyecto y su
> configuración, así que al importarlo la otra persona ve exactamente lo mismo
> que tú.

---

[← La interfaz de un vistazo](02-interfaz-general.md) · [Índice](README.md) · Siguiente: [Editor de código →](04-editor-codigo.md)
