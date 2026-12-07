# 2. La interfaz de un vistazo: cómo moverte

[← Primeros pasos](01-primeros-pasos.md) · [Índice](README.md) · Siguiente: [Proyectos →](03-proyectos.md)

---

Kmila tiene siempre la misma estructura, sin importar en qué sección estés: un
**riel** con las secciones a la izquierda y, arriba de cada página, **su barra**
con el título, el camino de regreso y las acciones de esa página. En el
teléfono, el riel baja y se vuelve la **barra de navegación** inferior.

![Pantalla de inicio con el riel y la barra de la página](img/kmila_inicio_escritorio.png)

---

## El riel (izquierda)

Es tu menú principal:

- **Inicio** — tu punto de partida: continuar el último proyecto y la última
  lección, tus proyectos recientes y abrir un ejemplo.
- **Proyectos** — la lista de todos tus proyectos, el último que abriste
  primero.
- **Aprender** — lecciones, conceptos y tu avance.
- **Práctica** — ejercicios que se califican solos.
- Abajo: **Ajustes** y tu **cuenta** (el círculo con tu inicial o el icono de
  persona). En el teléfono, la cuenta se abre desde Ajustes.

Mientras una simulación corre o está en pausa, el riel muestra un **indicador**
con su avance; desde ahí puedes volver al proyecto, pausar, reanudar o detener.

> ✅ **Consejo** — En una pantalla baja (un teléfono de lado), el riel se
> compacta para dejarle el espacio a la página.

---

## La barra de cada página

Cada página empieza con su barra: el **título**, a veces un **regreso** (por
ejemplo, de una lección al catálogo) y las **acciones** de esa página a la
derecha (en Proyectos: **Importar**, **Abrir un ejemplo** y **Nuevo
proyecto**). El editor tiene su propia barra, que vemos en el
[Capítulo 4](04-editor-codigo.md).

---

## Modo simple y modo avanzado

Kmila tiene dos modos para toda la app:

- **Simple** (el que viene por defecto) — muestra lo que necesitas para
  escribir, simular y ver las ondas. Los ajustes de la simulación están en un
  chip de la barra del editor.
- **Avanzado** — muestra el estudio completo: el árbol del diseño, el
  inspector, la vista **Circuito**, los problemas, la salida y las ejecuciones
  guardadas.

Cámbialo con **Modo avanzado** en **Ajustes** o en el menú **⋯** del editor.

---

## Acomodar el editor a tu gusto (modo avanzado)

En modo avanzado, con la ventana ancha (computadora o tableta horizontal), el
editor es una **mesa de trabajo** que acomodas como en VS Code: decides qué ves,
cómo y dónde.

![Editor en modo avanzado con el código y los bloques lado a lado](img/kmila_mesa_trabajo_escritorio.png)

- **Cambiar tamaños** — arrastra la línea entre dos zonas (o tómala con el
  teclado y usa las flechas).
- **Mover un panel** — arrástralo por su pestaña: a otra columna, abajo, junto a
  otro panel para partir la zona en dos, o suéltalo sobre el código para que
  quede **flotante**. Cada panel tiene también su menú **⋯** con **Mover a…**,
  **Separar**, **Hacer flotante**, **Maximizar** y **Ocultar en esta vista**.
- **Secciones** — Archivos, Recursos, Señal, Problema, Simulación, Estímulos y
  Paso a paso viven dentro del árbol o del inspector, pero cada una puede salir
  a su propio panel con su asa (y volver con **⋯ › Volver a…**).
- **Dos vistas a la vez** — el botón junto a **Simular** abre otra vista a un
  lado (por ejemplo, el código y los bloques, o el código y el Visual), una al
  lado de la otra o una debajo de la otra. La vista donde haces clic es la de
  trabajo: Simular, Compilar y Guardar actúan sobre ella.

En **⋯ › Vista** eliges qué paneles se ven **en cada vista** (por ejemplo,
ocultar el árbol solo en Visual), aplicas un **acomodo listo** (Escribir,
Depurar, Visual, Enfoque o De fábrica) o uno **tuyo con nombre**.

![El panel Vista con los paneles por vista, los acomodos listos y los tuyos](img/kmila_mesa_vista_escritorio.png)

### Guardar el acomodo: para todos los proyectos o solo para este

Lo que cambias es **temporal**: si cierras y vuelves a abrir el proyecto, vuelve
el acomodo guardado. Para conservarlo, usa **⋯ › Vista › Guardar acomodo…** (o
**⌘/Ctrl + ⇧ + S**). Kmila te pregunta:

![Diálogo Guardar acomodo: todos los proyectos o solo este](img/kmila_mesa_guardar_escritorio.png)

- **Todos los proyectos** — se guarda en este equipo y lo usan los proyectos que
  no tienen uno propio.
- **Solo este proyecto** — se guarda en el archivo `.kmila-layout.json` del
  proyecto (lo verás en Archivos). **Viaja con el proyecto** cuando lo exportas
  (`.kmila`) y tiene prioridad sobre el global.

Siempre puedes cambiar de idea: guardar otra vez con la otra opción, o pulsar
**Usar el acomodo global** para que el proyecto deje el suyo. Si el archivo del
proyecto se daña, Kmila te dice en qué línea, usa el global y no toca el
archivo hasta que lo corrijas o guardes de nuevo.

En el modo simple y en pantallas angostas (teléfono, tableta vertical) el editor
se queda como siempre: los paneles se abren como cajones.

---

## El menú de cuenta: cuenta, idioma y tema

Al tocar tu cuenta (abajo en el riel) tienes a la mano:

![Menú de cuenta con idioma y tema](img/kmila_editor_menu_cuenta_escritorio.png)

- **Cuenta** — puedes usar Kmila como **invitado** (sin registrarte) o iniciar
  sesión; el inicio de sesión solo hace falta para el control de versiones con
  GitHub.
- **Idioma** — Kmila está traducido a **siete idiomas** (español, inglés,
  francés, alemán, chino, japonés y árabe).
- **Tema** — **Claro**, **Oscuro** o **Automático** (sigue al sistema).
- **Acerca de Kmila**.

La **FPGA** de referencia ya no está aquí: es el destino de la simulación, así
que se elige en el editor (el chip de simulación o el inspector) o en
**Ajustes › FPGA objetivo**. Más en el [Capítulo 6](06-simulacion.md).

> 💡 **¿Sabías que…?** El idioma no solo cambia los menús: también traduce las
> ayudas y descripciones que aparecen mientras escribes código.

---

## Sugerencias

En algunos lugares verás una **sugerencia**: un recuadro corto que explica algo
en su sitio (por ejemplo, cómo leer el mapa de módulos de Aprender). Ciérrala
con la **×** y no vuelve a salir en ese dispositivo. Para verlas otra vez, ve a
**Ajustes › Sugerencias › Mostrar de nuevo**.

---

## ¿Dónde está cada cosa? (mapa rápido)

| Quiero… | Voy a… |
|---|---|
| Crear o abrir un proyecto | **Proyectos** (riel) → [Cap. 3](03-proyectos.md) |
| Escribir y simular código | Abrir un proyecto → **Editor** → [Cap. 4](04-editor-codigo.md) y [Cap. 6](06-simulacion.md) |
| Ver señales/ondas | Dentro del editor, la **línea de tiempo** de abajo → [Cap. 7](07-formas-de-onda.md) |
| Aprender VHDL con lecciones | **Aprender** → [Cap. 14](14-aprender-practica-conceptos.md) |
| Cambiar idioma o tema | **Cuenta** (abajo en el riel) o **Ajustes** |
| Acomodar los paneles del editor | Modo avanzado: **⋯ › Vista** → [arriba](#acomodar-el-editor-a-tu-gusto-modo-avanzado) |
| Elegir la FPGA | Editor: chip de simulación o inspector; o **Ajustes › FPGA objetivo** |
| Revisar errores de la app | **Ajustes › Registros** → [Cap. 18](18-solucion-de-problemas.md) |

---

[← Primeros pasos](01-primeros-pasos.md) · [Índice](README.md) · Siguiente: [Proyectos →](03-proyectos.md)
