# 10. Entidades y uso de recursos (FPGA)

[← Diagrama de flujo](09-flujo-control.md) · [Índice](README.md) · Siguiente: [Runtime visual →](11-runtime-visual.md)

---

El árbol **Diseño**, a la izquierda del editor, te ayuda a **entender la
estructura** de tu diseño y a saber **cuánto «cabría»** en una FPGA real. En
modo avanzado muestra, bajo los archivos, las **entidades** y, al pie, el **uso
de recursos**. Ambos se llenan al compilar o simular.

## Entidades: la estructura de tu diseño

Bajo los archivos aparece cada **entidad** que Kmila detectó en tu código, con
sus **puertos**, **señales** y **procesos** en grupos que se abren y cierran:

![El árbol Diseño con la entidad, sus puertos, señales y procesos](img/kmila_entidades_puertos_escritorio.png)

1. **Entidades, puertos, señales y procesos** — cada grupo indica cuántos
   elementos tiene. Los puertos dicen si son de entrada o de salida y su tipo
   (por ejemplo `STD_LOGIC` o `STD_LOGIC_VECTOR`). Después de una simulación,
   cada señal muestra su **valor** en el instante del cursor.

El selector de arriba (**Archivo principal**) elige qué se muestra: solo el
archivo principal, **todas** las entidades del proyecto, una vista
**aplanada** de la jerarquía o las de las **bibliotecas**.

> ✅ **Consejo** — Es la forma más rápida de confirmar que tu entidad tiene los
> puertos que esperas, con los tipos correctos, antes de simular.

---

## Uso de recursos: ¿cabe en mi FPGA?

Al pie del árbol, Kmila **estima** cuánto de la FPGA objetivo usaría tu diseño:

![Estimación de uso de la FPGA objetivo, al pie del árbol](img/kmila_recursos_fpga_escritorio.png)

1. **Recursos** — el porcentaje de las **LUTs** (las tablas que implementan la
   lógica) de la FPGA elegida que ocuparía tu diseño, con una barra. Si la FPGA
   no declara su número de LUTs, verás el conteo estimado de **LUTs** y
   **flip-flops** (FF, los registros).

> ⚠️ **Atención** — Es una **estimación**: el uso real cambia según la
> herramienta de síntesis y la FPGA concreta. Úsalo como **guía**, no como cifra
> definitiva.

---

## Elegir la FPGA de referencia

El cálculo se hace contra una **tarjeta FPGA** concreta. La eliges en el editor
(el chip de simulación o, en modo avanzado, el inspector) o, como valor por
defecto, en **Ajustes › Simulación › FPGA objetivo**, con un catálogo
organizado por fabricante (**AMD/Xilinx**, **Intel/Altera**, **Lattice**). Al
cambiar de dispositivo, la estimación **se recalcula** automáticamente.

![Selector de dispositivo FPGA](img/kmila_editor_menu_cuenta_escritorio.png)

> 💡 **¿Sabías que…?** Si tu tarjeta no está en el catálogo, puedes **crear una
> FPGA personalizada** en **Configuración ▸ FPGAs personalizadas** ([Cap. 15](15-configuracion.md)).

---

[← Diagrama de flujo](09-flujo-control.md) · [Índice](README.md) · Siguiente: [Runtime visual →](11-runtime-visual.md)
