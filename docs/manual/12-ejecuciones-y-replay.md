# 12. Ejecuciones y paso a paso

[← Runtime visual](11-runtime-visual.md) · [Índice](README.md) · Siguiente: [Control de versiones →](13-control-de-versiones.md)

---

Kmila guarda un **historial de tus simulaciones** y te deja **reproducirlas
instante por instante**. Son dos herramientas distintas que se complementan:
**Ejecuciones** (el historial, en modo avanzado) y el **Paso a paso** (la
reproducción detallada).

## Historial de ejecuciones y comparar

Cada vez que simulas, Kmila guarda esa corrida. En el botón **Ejecuciones** de
la línea de tiempo (modo avanzado) las ves todas, con su **fecha**,
**duración**, **dispositivo** y **número de señales**:

![Historial de ejecuciones con dos corridas seleccionadas](img/kmila_ejecuciones_comparar_escritorio.png)

1. **Cada ejecución guardada** — con su hora, duración, dispositivo y número de
   señales, y sus acciones: **fijar**, **renombrar**, **exportar** (JSON) y
   **eliminar**.
2. **Comparar** — al marcar dos ejecuciones aparece la barra con
   **«Comparar en Formas de onda»**.
3. **Importar** — carga una ejecución exportada (`.json`).

Lo más útil: **marca dos corridas** y pulsa **«Comparar en Formas de onda»**.
Kmila las **superpone** en el visor con una leyenda de colores, para que veas el
efecto de un cambio en tu diseño **sin volver a simular** la versión anterior.

> ✅ **Consejo** — Ideal para los ejercicios de «corrige el error»: compara la
> corrida con el error contra la corregida y ve exactamente qué cambió.

---

## Paso a paso: reproducir la ejecución

Al terminar una simulación, la barra de la línea de tiempo muestra los
controles **Paso a paso**: reproducen la simulación como una película que puedes
**pausar y avanzar cuadro por cuadro**. En cada instante el editor te muestra qué
línea de código se está ejecutando y qué valen las señales:

![El paso a paso con sus partes señaladas](img/kmila_paso_a_paso_escritorio.png)

1. **Controles de reproducción** — **reiniciar**, **paso atrás**,
   **reproducir/pausar** y **paso adelante**, con el **tiempo** del paso. El
   primer control que usas entra en la reproducción; la **×** sale de ella.
2. **El código** — se **resalta la línea** que se ejecuta en ese instante.
3. **Las ondas** — el **cursor** marca ese instante y cada señal muestra su
   valor (en modo avanzado, el esquemático también sigue el paso).

> 💡 **¿Sabías que…?** Ver la línea resaltada mientras cambian las señales es la
> forma más clara de entender **por qué** tu diseño hace lo que hace —y de
> encontrar el punto exacto donde algo sale mal.

---

[← Runtime visual](11-runtime-visual.md) · [Índice](README.md) · Siguiente: [Control de versiones →](13-control-de-versiones.md)
