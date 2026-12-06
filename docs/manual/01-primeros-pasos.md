# 1. Primeros pasos: instalar y abrir Kmila

[← Volver al índice](README.md) · Siguiente: [La interfaz de un vistazo →](02-interfaz-general.md)

---

Kmila funciona de cuatro maneras distintas. Todas muestran **la misma
aplicación**; solo cambia la forma de abrirla. Elige la que mejor se adapte a ti.

| Si quieres… | Usa… |
|---|---|
| Tenerla instalada y abrirla con un clic | **App de escritorio o móvil** |
| Usarla desde el navegador en tu red o servidor | **Web local** |
| Probarla ya mismo, sin instalar nada | **Demo en el navegador** |
| Automatizar simulaciones o trabajar por consola | **Terminal (CLI)** |

---

## Opción A — App de escritorio y móvil (lo más cómodo)

Es la versión nativa para **Windows, macOS, Android, iPhone/iPad**. Se instala
como cualquier otra aplicación.

1. Entra al sitio oficial de Kmila (botón **«Sitio web»** en **Ajustes ›
   Acerca de**) y abre la sección de **descargas**.
2. Descarga el instalador que corresponda a tu sistema.
3. Instálalo y ábrelo. La primera vez verás la **pantalla de inicio** con la
   bienvenida y tres pasos para empezar.

> ✅ **Consejo** — En macOS la app añade un menú **Archivo ▸ Guardar (⌘S)**
> para guardar tu trabajo con el atajo de siempre.

## Opción B — Web local (desde el navegador)

Pensada para usarla **en tu propia computadora como un servicio local**, o para
que un profesor/administrador la publique en la red del laboratorio. Una vez
que está corriendo, solo abres la dirección que te indiquen (por ejemplo
`http://localhost:8080`) en cualquier navegador moderno.

Si **tú** vas a ponerla en marcha, la forma más sencilla es:

```bash
# Desde la carpeta App/Kmila del proyecto:
./build.sh --native --run      # la compila y la abre en http://localhost:8080
```

o, si prefieres contenedores:

```bash
./build.sh --docker --run      # la ejecuta dentro de Docker
```

> 💡 **¿Sabías que…?** La web local guarda tus proyectos en una base de datos
> en la misma máquina (`kmila.db`). No se envía nada a internet.

## Opción C — Demo en el navegador (sin instalar)

Es Kmila funcionando **por completo dentro del navegador** (tecnología
WebAssembly). Ideal para una primera prueba: abres el enlace de la demo del
sitio oficial y empiezas a usarla al instante.

> ⚠️ **Atención** — En la demo del navegador hay dos límites: la página **se
> queda «congelada» mientras dura una simulación** (está trabajando, espera a
> que termine) y el **control de versiones con GitHub no está disponible**. Para
> esas funciones usa la app de escritorio o la web local.

## Opción D — Terminal (CLI), para usuarios avanzados

Si te gusta la consola, existe el comando **`kmila`** para simular, revisar y
generar resultados sin abrir la interfaz gráfica. Lo ves a fondo en el
[Capítulo 16](16-cli-y-terminal.md). Un ejemplo:

```bash
kmila sim --top-file mi_diseno.vhdl --duration 200ns
```

---

## Tu primera vez en Kmila

Al abrir Kmila llegas a la **pantalla de inicio**:

![Pantalla de inicio de Kmila](img/kmila_inicio_escritorio.png)

- A la **izquierda**, el **riel** con las secciones: Inicio, Proyectos,
  Aprender y Práctica, y abajo Ajustes y tu cuenta. En el teléfono es la barra
  de abajo ([Cap. 2](02-interfaz-general.md)).
- Mientras no tengas proyectos, el inicio te da la **bienvenida** con tres
  pasos (**Escribe**, **Simula**, **Pruébalo**) y tres caminos: **Crear un
  proyecto nuevo**, **Abrir un ejemplo** o **Aprender desde cero**.
- Cuando ya tienes proyectos, el inicio te ofrece **continuar** el último (con
  un resumen de su última simulación) y la lista de **recientes**; muévete con
  ↑ ↓ y abre con Enter.

**Para empezar a trabajar**, pulsa **«Crear un proyecto nuevo»** y sigue con el
[Capítulo 3](03-proyectos.md). Si prefieres aprender VHDL desde cero con
lecciones guiadas, ve directo al [Capítulo 14](14-aprender-practica-conceptos.md).

> ✅ **Consejo** — En algunos lugares aparece una **sugerencia** que explica
> algo en su sitio. Ciérrala con la **×**; si quieres volver a verlas, ve a
> **Ajustes › Sugerencias › Mostrar de nuevo**.

---

[← Volver al índice](README.md) · Siguiente: [La interfaz de un vistazo →](02-interfaz-general.md)
