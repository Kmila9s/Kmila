# 11. Runtime visual: LEDs, displays y botones

[← Entidades y recursos](10-entidades-y-recursos.md) · [Índice](README.md) · Siguiente: [Ejecuciones y paso a paso →](12-ejecuciones-y-replay.md)

---

El **runtime visual** es la parte más divertida de Kmila: convierte tu diseño en
un **tablero interactivo** con LEDs, displays de 7 segmentos, botones,
interruptores, pantallas LCD, un motor a pasos y más. Puedes **presionar** los
controles para mover las entradas y **ver** las salidas encenderse en tiempo
real, como si tuvieras la tarjeta física enfrente.

Lo abres con la vista **Visual** del editor (o ejecutando en modo **Visual**,
ver [Cap. 6](06-simulacion.md)).

![El runtime visual con sus partes señaladas](img/kmila_visual_tablero_escritorio.png)

1. **Widgets** (la paleta, a la izquierda; en pantallas angostas se abre con el
   botón **+** de la barra) — los componentes que puedes agregar, agrupados en
   **Entradas** (botón, interruptor, DIP, teclado), **LEDs** (LED, tira,
   matriz, RGB), **Pantallas** (7 segmentos, banco de 7 segmentos, LCD) y
   **Actuadores** (buzzer, motor a pasos). Tiene buscador. **Arrástralos al
   lienzo** o tócalos para agregarlos.
2. **El lienzo** — donde colocas y usas los widgets. Se mueve arrastrando el
   fondo y se acerca con los botones de zoom de la barra (o Ctrl + rueda).
3. **El inspector** (a la derecha; en pantallas angostas, una hoja que sube) —
   la lista de **widgets en el lienzo** y, del que selecciones, sus
   **Conexiones** y sus **Ajustes**.
4. **La barra** — **Ejecutar** / **Detener**, deshacer y rehacer, el estado de
   guardado, el zoom y el menú **⋯**.

---

## Conectar un widget a tu diseño

Para que un botón mueva una entrada, o un LED muestre una salida, hay que
**conectarlos**:

1. Arrastra el widget que quieras desde la **paleta** al **lienzo**.
2. Selecciónalo: en el inspector, **Conexiones** tiene una lista por cada **pin
   del widget**; elige en ella el **puerto** compatible de tu entidad (por
   ejemplo, el pin del interruptor **RUN** al puerto `run`). Si **Mostrar
   cables** (menú ⋯) está activo, verás la conexión dibujada.
3. Pulsa **Ejecutar** (en el editor, **Simular**) y empieza a interactuar.

> ✅ **Consejo** — Un **LED** solo se conecta a una **salida**; un **botón** o
> **interruptor**, a una **entrada**. Kmila solo te deja hacer conexiones válidas.

---

## Interactuar y controlar el tiempo

- **Presiona** botones e interruptores para cambiar las entradas mientras corre.
- Mientras corre, la barra muestra el **recorrido de la ejecución**: pausar y
  continuar, volver al inicio y avanzar o retroceder un tick por los cuadros
  guardados, con el **tick** actual.
- En **⋯** eliges la **velocidad**; **⋯ › Velocidad y pausas** permite fijar
  los milisegundos por tick y agregar **puntos de interrupción**: la
  simulación se pausa sola al llegar a ese tick.
- En **⋯** también puedes **exportar** el lienzo (PNG, SVG o PDF), **grabar un
  video** (solo el lienzo o en vista dividida con las ondas) y pasar a
  **pantalla completa**.

Kmila incluye widgets avanzados; aquí un ejemplo con **pantalla LCD**, **matriz de
LEDs**, **banco de 7 segmentos**, **teclado 4×4** y **buzzer** funcionando juntos:

![Ejemplo visual con LCD, matriz, 7 segmentos y teclado](img/kmila_visual_capstone_escritorio.png)

> 💡 **¿Sabías que…?** El lienzo **se guarda solo** un momento después de cada
> cambio (la barra dice **Guardado**), en un archivo **`.kviz`** del proyecto,
> así que lo recuperas tal cual lo dejaste. No hay botón Guardar.

---

[← Entidades y recursos](10-entidades-y-recursos.md) · [Índice](README.md) · Siguiente: [Ejecuciones y paso a paso →](12-ejecuciones-y-replay.md)
