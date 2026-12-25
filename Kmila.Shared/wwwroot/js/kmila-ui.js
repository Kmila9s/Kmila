/* ============================================================================
   kmila-ui.js — interfaz de UI1 («B · Estudio»), una sola implementación para
   las primitivas K* de Components/Ui:
     1) kmilaUi.overlays — pila única de capas (KPopover, KMenu, KDrawer): Esc,
        clic fuera, foco atrapado en cajones y el botón Atrás de Android.
     2) kmilaUi.place — coloca un popover junto a su ancla sin salirse de la
        pantalla (portado de KM.place de la maqueta).
     3) kmilaUi.theme — aplica el tema y pone Monaco en kmila-dark/kmila-light,
        temas construidos con los mismos tokens de tokens.css.
     4) kmilaUi.mode — data-mode="simple|advanced" en <html>.
     4b) kmilaUi.matches — si una media query de CSS se cumple ahora (C# decide
        con los mismos cortes que las hojas de estilo); kmilaUi.watchMedia — avisa
        cuando cambia; kmilaUi.pointerDrag — un arrastre de puntero con Esc; kmilaUi.blockSize — el
        alto medido de un elemento (C# dibuja con el tamaño que fijó el CSS);
        kmilaUi.scrollToEnd — una lista que crece muestra su última fila.
     4c) kmilaUi.listbox — una lista de opciones movida con ↑ ↓ Inicio Fin.
     5) kmilaUi.prefs — limpieza de claves retiradas.
     5b) kmilaUi.workbench — la mesa del Editor (UI2-A): divisores, mover paneles por su pestaña
         (vista previa del destino; pulsación larga en táctil) y paneles flotantes.
     6) kmilaUi.code — el Monaco del Editor: clic en una señal, aviso en línea
        (zona de vista bajo la línea del problema) e ir a una línea.
   Las medidas que calcula este archivo son del momento (posición de un
   popover); ningún tamaño de la interfaz se fija aquí (regla 29).
   ============================================================================ */
(function () {
    "use strict";
    var ui = window.kmilaUi = window.kmilaUi || {};

    function warn(what, e) {
        // Mejor esfuerzo de la interfaz: se registra el motivo y la capa sigue usable (regla 25).
        try { console.warn("[kmilaUi] " + what + ": " + (e && e.message ? e.message : e)); } catch (_) { /* sin consola */ }
    }

    // ------------------------------------------------------------------
    // 1) Capas
    // ------------------------------------------------------------------
    var stack = [];
    var FOCUSABLE = 'a[href], button:not([disabled]), input:not([disabled]):not([type=hidden]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';

    function topLayer() { return stack.length ? stack[stack.length - 1] : null; }

    function requestClose(layer, reason) {
        if (!layer || !layer.dotnet) return false;
        layer.dotnet.invokeMethodAsync("CloseFromJs", reason).catch(function (e) { warn("no se pudo cerrar la capa " + layer.id, e); });
        return true;
    }

    ui.overlays = {
        /**
         * Registra una capa abierta. opts: { trap: bool (cajón), focusFirst: bool, restoreFocus: bool,
         * inlineFrom: "48em" }. Con inlineFrom, la capa es una columna desde ese ancho: si ya lo es,
         * no se abre (devuelve false), y si la pantalla llega a ese ancho con la capa abierta, se cierra.
         */
        open: function (id, el, anchor, dotnet, opts) {
            opts = opts || {};
            ui.overlays.forget(id);
            var inline = null;
            if (opts.inlineFrom) {
                inline = window.matchMedia("(min-width: " + opts.inlineFrom + ")");
                if (inline.matches) return false;
            }
            var layer = { id: id, el: el, anchor: anchor || null, dotnet: dotnet, trap: !!opts.trap,
                restore: opts.restoreFocus !== false ? (document.activeElement || anchor) : null };
            if (inline) {
                layer.unwatch = function () { inline.removeEventListener("change", onWide); };
                var onWide = function () { if (inline.matches) requestClose(layer, "inline"); };
                inline.addEventListener("change", onWide);
            }
            stack.push(layer);
            if (el && !(el instanceof Element)) {
                // A Blazor ElementReference that was never rendered arrives as {__internalId: null}: the layer still
                // closes by Esc and Back, but there is nothing to focus or to test a click against.
                warn("la capa " + id + " se abrió sin su elemento en la página (¿se abrió antes de renderizarse?)", JSON.stringify(el));
                layer.el = null;
                return true;
            }
            if (opts.focusFirst && el) {
                requestAnimationFrame(function () {
                    var f = el.querySelector("[data-autofocus]") || el.querySelector(FOCUSABLE);
                    if (f) { try { f.focus({ preventScroll: true }); } catch (e) { warn("foco inicial de " + id, e); } }
                });
            }
            return true;
        },
        /** Quita la capa de la pila y devuelve el foco a donde estaba. */
        close: function (id) {
            for (var i = stack.length - 1; i >= 0; i--) {
                if (stack[i].id === id) {
                    var layer = stack.splice(i, 1)[0];
                    if (layer.unwatch) layer.unwatch();
                    var r = layer.restore;
                    if (r && r.isConnected && typeof r.focus === "function") {
                        try { r.focus({ preventScroll: true }); } catch (e) { warn("devolver el foco de " + id, e); }
                    }
                    return true;
                }
            }
            return false;
        },
        /** Quita la capa sin mover el foco (el componente se desmontó). */
        forget: function (id) {
            for (var i = stack.length - 1; i >= 0; i--) {
                if (stack[i].id !== id) continue;
                if (stack[i].unwatch) stack[i].unwatch();
                stack.splice(i, 1);
            }
        },
        /** Cierra la capa de arriba (Esc, Atrás). Devuelve true si había una. */
        closeTop: function (reason) { return requestClose(topLayer(), reason || "back"); },
        count: function () { return stack.length; }
    };

    document.addEventListener("keydown", function (e) {
        var t = topLayer();
        if (!t) return;
        if (e.key === "Escape") {
            e.preventDefault();
            e.stopPropagation();
            requestClose(t, "escape");
            return;
        }
        if (e.key === "Tab" && t.trap && t.el) {
            var items = Array.prototype.filter.call(t.el.querySelectorAll(FOCUSABLE), function (n) { return n.offsetParent !== null; });
            if (!items.length) { e.preventDefault(); return; }
            var first = items[0], last = items[items.length - 1];
            if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus(); }
            else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
        }
    }, true);

    document.addEventListener("pointerdown", function (e) {
        var t = topLayer();
        if (!t || !t.el) return;
        if (t.el.contains(e.target)) return;
        if (t.anchor && t.anchor.contains(e.target)) return; // el ancla alterna la capa por su cuenta
        requestClose(t, "outside");
    }, true);

    // ------------------------------------------------------------------
    // 1b) Pantallas completas (UI2-I2)
    // ------------------------------------------------------------------
    /**
     * Una vista en pantalla completa lleva data-kmila-fullscreen="on" ("off" fuera de ella) y, dentro,
     * su botón de salida con data-kmila-fullscreen-toggle. Se sale haciendo clic en ese botón, así el
     * estado de C# no se duplica. La de más arriba es la más interna (Visual dentro de un panel
     * maximizado sale primero). Esc y el Atrás de Android usan esta misma función.
     */
    /** Dónde cae un clic a lo ancho de un elemento: 0 en su borde izquierdo, 1 en el derecho (la onda del inspector, UI2-I5). */
    ui.fractionX = function (id, clientX) {
        var el = document.getElementById(id);
        if (!el) throw new Error("fractionX: no hay ningún elemento con id «" + id + "» (¿se volvió a dibujar?)");
        var r = el.getBoundingClientRect();
        if (r.width <= 0) throw new Error("fractionX: «" + id + "» no tiene ancho (¿está oculto?)");
        return (clientX - r.left) / r.width;
    };

    ui.fullscreen = {
        top: function () {
            var on = document.querySelectorAll('[data-kmila-fullscreen="on"]');
            for (var i = on.length - 1; i >= 0; i--) {
                if (!on[i].querySelector('[data-kmila-fullscreen="on"]')) return on[i];
            }
            return null;
        },
        exitTop: function () {
            var owner = ui.fullscreen.top();
            if (!owner) return false;
            var toggles = owner.querySelectorAll("[data-kmila-fullscreen-toggle]");
            for (var i = 0; i < toggles.length; i++) {
                if (toggles[i].closest("[data-kmila-fullscreen]") !== owner) continue; // de una vista interna
                toggles[i].click();
                return true;
            }
            warn("salir de la pantalla completa", (owner.getAttribute("data-testid") || owner.className) +
                " no tiene su botón [data-kmila-fullscreen-toggle]; usa el botón de salir de la vista");
            return false;
        }
    };

    // Esc en burbuja: Monaco y los demás controles ven la tecla antes; si la usaron (sugerencias,
    // buscar) llega con defaultPrevented o no llega. Las capas ya se cerraron en captura (arriba), y
    // un modal de Bootstrap se cierra solo con Esc: entonces la pantalla completa de abajo se queda.
    document.addEventListener("keydown", function (e) {
        if (e.key !== "Escape" || e.defaultPrevented || e.isComposing) return;
        if (topLayer()) return;
        if (window.kmilaVisibleModal && window.kmilaVisibleModal()) return;
        if (ui.fullscreen.exitTop()) e.preventDefault();
    });

    // UI2-I6: un <select> recorta su opción larga con «…»; su title lleva el texto completo de la
    // elegida. Un solo delegado para todos (no se editan uno por uno). Un title escrito por el autor
    // se respeta: solo se toca el que puso este delegado (data-kmila-auto-title).
    function syncSelectTitle(e) {
        var s = e.target;
        if (!(s instanceof HTMLSelectElement) || s.multiple) return;
        var authored = s.hasAttribute("title") && s.getAttribute("title") !== s.getAttribute("data-kmila-auto-title");
        if (authored) return;
        var o = s.selectedOptions && s.selectedOptions[0];
        var text = o ? o.textContent.trim() : "";
        s.setAttribute("title", text);
        s.setAttribute("data-kmila-auto-title", text);
    }
    ["focusin", "pointerover", "change"].forEach(function (type) {
        document.addEventListener(type, syncSelectTitle, true);
    });

    // ------------------------------------------------------------------
    // 2) Colocación
    // ------------------------------------------------------------------
    function rem(n) {
        var fs = parseFloat(getComputedStyle(document.documentElement).fontSize) || 16;
        return n * fs;
    }

    /**
     * Coloca `el` (position: fixed) junto a `anchor`. placement: "bottom-start" | "bottom-end" |
     * "top-start" | "top-end" | "right-start" | "left-start" ("start/end" respetan RTL). Si no cabe
     * del lado pedido, se voltea; siempre queda dentro de la pantalla con un margen de 0.5rem.
     */
    ui.place = function (el, anchor, placement) {
        if (!el || !anchor) return;
        try {
            var m = rem(0.5), gap = rem(0.25);
            var vw = document.documentElement.clientWidth, vh = window.innerHeight;
            var a = anchor.getBoundingClientRect();
            el.style.position = "fixed";
            el.style.insetInlineStart = "auto";
            el.style.left = "0"; el.style.top = "0";
            el.style.maxHeight = "calc(100dvh - 1rem)";
            var r = el.getBoundingClientRect();
            var rtl = (anchor.closest("[dir]") || document.documentElement).getAttribute("dir") === "rtl";
            var parts = (placement || "bottom-start").split("-");
            var side = parts[0], align = parts[1] || "start";
            if (rtl && (align === "start" || align === "end")) align = align === "start" ? "end" : "start";
            if (rtl && (side === "left" || side === "right")) side = side === "left" ? "right" : "left";
            var left, top;
            if (side === "bottom" || side === "top") {
                left = align === "end" ? a.right - r.width : a.left;
                top = side === "bottom" ? a.bottom + gap : a.top - r.height - gap;
                if (side === "bottom" && top + r.height > vh - m && a.top - r.height - gap >= m) top = a.top - r.height - gap;
                if (side === "top" && top < m && a.bottom + gap + r.height <= vh - m) top = a.bottom + gap;
            } else {
                top = align === "end" ? a.bottom - r.height : a.top;
                left = side === "right" ? a.right + gap : a.left - r.width - gap;
                if (side === "right" && left + r.width > vw - m) left = a.left - r.width - gap;
                if (side === "left" && left < m) left = a.right + gap;
            }
            left = Math.max(m, Math.min(left, vw - r.width - m));
            top = Math.max(m, Math.min(top, vh - r.height - m));
            el.style.left = Math.round(left) + "px";
            el.style.top = Math.round(top) + "px";
        } catch (e) { warn("colocar el popover", e); }
    };

    /**
     * El ancla real: el contenedor .k-anchor usa display: contents y no tiene caja, y el disparador
     * puede ir dentro de otro envoltorio sin caja (KmilaTooltip): se baja hasta la primera caja.
     */
    function anchorBox(anchor) {
        if (!anchor) return null;
        var el = anchor;
        while (el.firstElementChild) {
            var r = el.getBoundingClientRect();
            if (r.width !== 0 || r.height !== 0) return el;
            el = el.firstElementChild;
        }
        return el;
    }

    /**
     * Sube un panel con popover="manual" a la capa superior del navegador (UI2-I1): ningún
     * contenedor lo recorta (overflow, contain/container) y ninguna vista lo tapa (z-index).
     * Va antes de medir: sin abrir, el navegador lo deja en display: none. Sin la API
     * (iOS < 17, WebView viejo) el panel se queda en su contenedor, como antes, con un aviso.
     */
    var noTopLayerWarned = false;
    function showOnTop(el) {
        if (!el.hasAttribute("popover")) return;
        if (typeof el.showPopover !== "function") {
            if (!noTopLayerWarned) {
                noTopLayerWarned = true;
                warn("este navegador no tiene la API popover de HTML", "los menús se dibujan dentro de su panel y uno de ellos puede recortarlos; actualiza el navegador o el WebView del sistema");
            }
            return;
        }
        try { if (!el.matches(":popover-open")) el.showPopover(); }
        catch (e) { warn("subir el panel a la capa superior", e); }
    }

    /** Coloca y muestra un panel de KPopover (en celular, una hoja inferior se queda abajo). */
    ui.placeAndShow = function (el, anchor, placement) {
        if (!el) return;
        showOnTop(el);
        var sheet = el.classList.contains("k-pop--sheet") && window.matchMedia("(max-width: 47.99em)").matches;
        if (!sheet) ui.place(el, anchorBox(anchor), placement);
        el.removeAttribute("data-placing");
        if (el.getAttribute("role") === "menu") menuKeys(el);
    };

    /** Igual que placeAndShow, pero junto a un punto de la pantalla (la ficha de una señal tocada en el código). */
    ui.placeAtPointAndShow = function (el, x, y, placement) {
        if (!el) return;
        showOnTop(el);
        var point = {
            getBoundingClientRect: function () { return { left: x, right: x, top: y, bottom: y, width: 0, height: 0 }; },
            closest: function () { return document.documentElement; }
        };
        var sheet = el.classList.contains("k-pop--sheet") && window.matchMedia("(max-width: 47.99em)").matches;
        if (!sheet) ui.place(el, point, placement);
        el.removeAttribute("data-placing");
    };

    /** Flechas, Inicio y Fin recorren los elementos de un menú. */
    function menuKeys(el) {
        if (el._kmilaMenuKeys) return;
        el._kmilaMenuKeys = true;
        el.addEventListener("keydown", function (e) {
            var items = Array.prototype.filter.call(
                el.querySelectorAll('[role^="menuitem"]:not([disabled])'),
                function (n) { return n.offsetParent !== null; });
            if (!items.length) return;
            var i = items.indexOf(document.activeElement), next = -1;
            if (e.key === "ArrowDown") next = i < 0 ? 0 : (i + 1) % items.length;
            else if (e.key === "ArrowUp") next = i <= 0 ? items.length - 1 : i - 1;
            else if (e.key === "Home") next = 0;
            else if (e.key === "End") next = items.length - 1;
            if (next >= 0) { e.preventDefault(); items[next].focus(); }
        });
    }

    // ------------------------------------------------------------------
    // 3) Tema
    // ------------------------------------------------------------------
    var mq = null;
    try { mq = window.matchMedia("(prefers-color-scheme: dark)"); } catch (e) { warn("prefers-color-scheme no disponible", e); }
    var currentChoice = null;

    function resolveTheme(choice) {
        if (choice === "dark" || choice === "light") return choice;
        return mq && mq.matches ? "dark" : "light";
    }

    var probeCtx = null;
    /** Un color de CSS (cualquier sintaxis, también var()) como #rrggbb, para Monaco. */
    function cssColor(name) {
        var probe = document.createElement("span");
        probe.style.color = "var(" + name + ")";
        probe.style.display = "none";
        document.body.appendChild(probe);
        var c = getComputedStyle(probe).color;
        probe.remove();
        if (!probeCtx) {
            var cv = document.createElement("canvas");
            cv.width = 1; cv.height = 1;
            probeCtx = cv.getContext("2d", { willReadFrequently: true });
        }
        probeCtx.clearRect(0, 0, 1, 1);
        probeCtx.fillStyle = "#000";
        probeCtx.fillStyle = c;
        probeCtx.fillRect(0, 0, 1, 1);
        var d = probeCtx.getImageData(0, 0, 1, 1).data;
        function h(n) { return ("0" + n.toString(16)).slice(-2); }
        return "#" + h(d[0]) + h(d[1]) + h(d[2]);
    }

    function monacoThemeData(base) {
        var tok = function (n) { return cssColor(n).slice(1); };
        return {
            base: base === "dark" ? "vs-dark" : "vs",
            inherit: true,
            rules: [
                { token: "", foreground: tok("--text") },
                { token: "keyword", foreground: tok("--tk-kw") },
                { token: "type", foreground: tok("--tk-type") },
                { token: "predefined", foreground: tok("--tk-fn") },
                { token: "string", foreground: tok("--tk-str") },
                { token: "number", foreground: tok("--tk-num") },
                { token: "number.hex", foreground: tok("--tk-num") },
                { token: "number.float", foreground: tok("--tk-num") },
                { token: "comment", foreground: tok("--tk-com"), fontStyle: "italic" },
                { token: "operator", foreground: tok("--text-2") },
                { token: "delimiter", foreground: tok("--text-2") }
            ],
            colors: {
                "editor.background": cssColor("--canvas"),
                "editor.foreground": cssColor("--text"),
                "editorGutter.background": cssColor("--canvas"),
                "editorLineNumber.foreground": cssColor("--text-3"),
                "editorLineNumber.activeForeground": cssColor("--text"),
                "editor.lineHighlightBackground": cssColor("--panel"),
                "editor.lineHighlightBorder": cssColor("--panel"),
                "editorCursor.foreground": cssColor("--kmila-accent"),
                "editor.selectionBackground": cssColor("--raised"),
                "editor.inactiveSelectionBackground": cssColor("--raised"),
                "editorIndentGuide.background1": cssColor("--line"),
                "editorWidget.background": cssColor("--pop"),
                "editorWidget.border": cssColor("--line-strong"),
                "editorHoverWidget.background": cssColor("--pop"),
                "editorHoverWidget.border": cssColor("--line-strong"),
                "editorSuggestWidget.background": cssColor("--pop"),
                "editorSuggestWidget.border": cssColor("--line-strong"),
                "editorSuggestWidget.selectedBackground": cssColor("--raised"),
                "minimap.background": cssColor("--canvas"),
                "scrollbarSlider.background": cssColor("--line") + "aa",
                "scrollbarSlider.hoverBackground": cssColor("--line-strong") + "cc",
                "editorWarning.foreground": cssColor("--warn"),
                "editorError.foreground": cssColor("--err"),
                "focusBorder": cssColor("--focus")
            }
        };
    }

    ui.theme = {
        resolve: resolveTheme,
        /** Aplica la elección (dark, light, auto) y devuelve el tema resuelto. */
        apply: function (choice) {
            currentChoice = choice || "dark";
            var resolved = resolveTheme(currentChoice);
            document.documentElement.setAttribute("data-bs-theme", resolved);
            ui.theme.syncMonaco();
            return resolved;
        },
        current: function () { return document.documentElement.getAttribute("data-bs-theme") || "dark"; },
        /** Sigue al sistema mientras la elección sea auto y avisa a .NET. */
        watch: function (dotnet) {
            if (!mq || ui.theme._watching) return;
            ui.theme._watching = true;
            var onChange = function () {
                var choice = currentChoice || localStorage.getItem("kmila-theme") || "dark";
                if (choice !== "auto") return;
                var resolved = ui.theme.apply("auto");
                dotnet.invokeMethodAsync("OnSystemThemeChanged", resolved).catch(function (e) { warn("avisar el cambio de tema del sistema", e); });
            };
            if (mq.addEventListener) mq.addEventListener("change", onChange); else mq.addListener(onChange);
        },
        /** Pone todos los editores Monaco en kmila-dark o kmila-light según el tema actual. */
        syncMonaco: function () {
            if (!window.monaco || !window.monaco.editor || !document.body) return false;
            try {
                var t = ui.theme.current();
                window.monaco.editor.defineTheme("kmila-" + t, monacoThemeData(t));
                window.monaco.editor.setTheme("kmila-" + t);
                if (ui.editorFont) ui.editorFont.applyAll();
                return true;
            } catch (e) { warn("tema de Monaco", e); return false; }
        }
    };

    // Cualquier cambio de data-bs-theme (también desde código viejo) recolorea Monaco.
    try {
        new MutationObserver(function () { ui.theme.syncMonaco(); })
            .observe(document.documentElement, { attributes: true, attributeFilter: ["data-bs-theme"] });
    } catch (e) { warn("observar el tema", e); }

    // ------------------------------------------------------------------
    // 3b) Letra de los editores Monaco (UI2-H2). Cada editor declara su tamaño base al construirse
    //     (Editor 14, Práctica 16, «Pruébalo» 13…); aquí se escala con el tamaño de texto global
    //     (--user-text-scale), salvo que el usuario fije uno en Ajustes › Editor (kmila-editor-font-size,
    //     escrito por UserPreferences). Un editor nuevo, un cambio de escala o de ajuste lo aplica sin recargar.
    // ------------------------------------------------------------------
    var EDITOR_FONT_KEY = "kmila-editor-font-size";
    function textScale() {
        var v = parseFloat(getComputedStyle(document.documentElement).getPropertyValue("--user-text-scale"));
        return v > 0 ? v : 1;
    }
    function fixedEditorFont() {
        var v = parseInt(localStorage.getItem(EDITOR_FONT_KEY), 10);
        return v > 0 ? v : null;
    }
    ui.editorFont = {
        _hooked: false,
        /** Aplica el tamaño a un editor (su base es la de su construcción). */
        apply: function (ed) {
            if (!ed.__kmilaFontBase) ed.__kmilaFontBase = ed.getRawOptions().fontSize || 14;
            var size = fixedEditorFont() || Math.round(ed.__kmilaFontBase * textScale());
            if (ed.getRawOptions().fontSize !== size) ed.updateOptions({ fontSize: size });
        },
        /** Aplica el tamaño a todos los editores abiertos; engancha los que se creen después. */
        applyAll: function () {
            if (!window.monaco || !window.monaco.editor) return false;
            try {
                if (!ui.editorFont._hooked) {
                    ui.editorFont._hooked = true;
                    window.monaco.editor.onDidCreateEditor(function (ed) {
                        // Después de la construcción: el tamaño base ya está en sus opciones.
                        setTimeout(function () {
                            try { ui.editorFont.apply(ed); } catch (e) { warn("letra de un editor nuevo", e); }
                        }, 0);
                    });
                }
                window.monaco.editor.getEditors().forEach(ui.editorFont.apply);
                return true;
            } catch (e) { warn("letra de los editores", e); return false; }
        }
    };
    ui.editorFont.applyAll();
    // El tamaño de texto global cambia por kmilaApplyTextScale (style de <html>).
    try {
        new MutationObserver(function () { ui.editorFont.applyAll(); })
            .observe(document.documentElement, { attributes: true, attributeFilter: ["style"] });
    } catch (e) { warn("observar el tamaño de texto", e); }

    // ------------------------------------------------------------------
    // 4) Modo
    // ------------------------------------------------------------------
    ui.mode = {
        apply: function (mode) { document.documentElement.setAttribute("data-mode", mode === "advanced" ? "advanced" : "simple"); }
    };

    // 4a) Modo lectura de las lecciones (UI1-G): columna centrada en vez de todo el ancho.
    ui.reading = {
        apply: function (on) { document.documentElement.setAttribute("data-reading", on ? "on" : "off"); }
    };

    // 4b) Media queries
    /** Si la media query se cumple ahora: el código C# usa los mismos cortes que el CSS. */
    ui.matches = function (query) { return !!(window.matchMedia && window.matchMedia(query).matches); };

    /**
     * Avisa a .NET cada vez que la media query cambia (la mesa del Editor pasa de cajones a zonas a
     * 64em). Llama a dotnet.invokeMethodAsync(method, cumple) y devuelve el id para dejar de mirar.
     */
    var mediaWatches = {}, mediaSeq = 0;
    ui.watchMedia = function (query, dotnet, method) {
        var mq = window.matchMedia(query), id = ++mediaSeq;
        var on = function () {
            dotnet.invokeMethodAsync(method, mq.matches).catch(function (e) { warn("watchMedia " + query + " → " + method, e); });
        };
        mq.addEventListener("change", on);
        mediaWatches[id] = function () { mq.removeEventListener("change", on); };
        return id;
    };
    ui.unwatchMedia = function (id) {
        var off = mediaWatches[id];
        if (off) { off(); delete mediaWatches[id]; }
    };

    /**
     * Un arrastre de puntero (divisores de la mesa, columna de nombres de las ondas): mueve sin
     * pasar por .NET y avisa una vez al soltar. opts.onMove(ev) en cada movimiento, opts.onEnd(ev)
     * al soltar, opts.onCancel() con Esc o pointercancel; opts.axis "row" (cursor col-resize),
     * "column" (row-resize) o "move" (grabbing) pone la clase del cursor en <body> mientras dura.
     */
    ui.pointerDrag = function (down, opts) {
        var cls = opts.axis === "column" ? "kmila-row-resizing" : opts.axis === "move" ? "kmila-moving" : "kmila-col-resizing";
        function done() {
            window.removeEventListener("pointermove", move);
            window.removeEventListener("pointerup", up);
            window.removeEventListener("pointercancel", cancel);
            window.removeEventListener("keydown", key, true);
            document.body.classList.remove(cls);
        }
        function move(ev) { ev.preventDefault(); opts.onMove(ev); }
        function up(ev) { done(); opts.onEnd(ev); }
        function cancel() { done(); if (opts.onCancel) opts.onCancel(); }
        function key(ev) { if (ev.key === "Escape") { ev.preventDefault(); ev.stopPropagation(); cancel(); } }
        down.preventDefault();
        document.body.classList.add(cls);
        window.addEventListener("pointermove", move, { passive: false });
        window.addEventListener("pointerup", up);
        window.addEventListener("pointercancel", cancel);
        window.addEventListener("keydown", key, true);
    };

    // ---- Mesa (UI2-A4): mover un panel por su pestaña ----------------------------------------

    function wbRtl(root) { return getComputedStyle(root).direction === "rtl"; }

    function wbHeadOf(root, panel) {
        return Array.prototype.find.call(root.querySelectorAll(":scope > .wb-head"), function (h) { return h.dataset.active === panel; }) || null;
    }

    // The box a stack fills (its header and the open panel's body), as client coordinates.
    function wbStackRect(root, head) {
        var hr = head.getBoundingClientRect();
        var body = root.querySelector(':scope > .wb-panel[data-panel="' + head.dataset.active + '"]:not([hidden])');
        var br = body ? body.getBoundingClientRect() : hr;
        return { left: Math.min(hr.left, br.left), top: hr.top, right: Math.max(hr.right, br.right), bottom: Math.max(hr.bottom, br.bottom) };
    }

    /**
     * Where a panel dragged to (x, y) would land: { kind, target, edge, box, frac }. Over a stack:
     * its middle adds a tab, its outer quarter splits it on that side. Over the canvas: its edges
     * send the panel to that zone, the rest floats it there. Null over anything else.
     */
    function wbDropAt(root, panel, x, y) {
        var r = root.getBoundingClientRect(), rtl = wbRtl(root);
        var hit = document.elementFromPoint(x, y);
        var el = hit && hit.closest ? hit.closest(".wb-head, .wb-panel, .wb-canvas") : null;
        if (!el || el.parentElement !== root) return null;
        if (el.classList.contains("wb-canvas")) {
            // The canvas covers the workbench and places its views (UI2-A6): its room is its cell.
            var cell = document.getElementById("wb-cell-canvas");
            if (!cell) return null;
            var c = cell.getBoundingClientRect();
            var fx = (x - c.left) / c.width, fy = (y - c.top) / c.height;
            var startSide = rtl ? "Right" : "Left", endSide = rtl ? "Left" : "Right";
            if (fx < 0.2) return { kind: "zone", target: startSide, edge: "Center", box: { left: c.left, top: c.top, right: c.left + c.width * 0.25, bottom: c.bottom } };
            if (fx > 0.8) return { kind: "zone", target: endSide, edge: "Center", box: { left: c.right - c.width * 0.25, top: c.top, right: c.right, bottom: c.bottom } };
            if (fy > 0.75) return { kind: "zone", target: "Bottom", edge: "Center", box: { left: c.left, top: c.bottom - c.height * 0.3, right: c.right, bottom: c.bottom } };
            var w = r.width * 0.32, h = r.height * 0.42;
            var left = Math.min(Math.max(x - w / 2, r.left), r.right - w), top = Math.min(Math.max(y - h / 2, r.top), r.bottom - h);
            return {
                kind: "float", target: "", edge: "Center", box: { left: left, top: top, right: left + w, bottom: top + h },
                frac: { x: (rtl ? r.right - (left + w) : left - r.left) / r.width, y: (top - r.top) / r.height, w: w / r.width, h: h / r.height }
            };
        }
        var head = el.classList.contains("wb-head") ? el : wbHeadOf(root, el.dataset.panel);
        if (!head) return null;
        var s = wbStackRect(root, head), target = head.dataset.active;
        if (el === head) return { kind: "panel", target: target, edge: "Center", box: s };
        var b = el.getBoundingClientRect();
        var px = (x - b.left) / b.width, py = (y - b.top) / b.height;
        var near = Math.min(px, 1 - px, py, 1 - py);
        if (near > 0.25) return { kind: "panel", target: target, edge: "Center", box: s };
        var midX = (s.left + s.right) / 2, midY = (b.top + b.bottom) / 2;
        if (near === px) return { kind: "panel", target: target, edge: rtl ? "End" : "Start", box: { left: s.left, top: s.top, right: midX, bottom: s.bottom } };
        if (near === 1 - px) return { kind: "panel", target: target, edge: rtl ? "Start" : "End", box: { left: midX, top: s.top, right: s.right, bottom: s.bottom } };
        if (near === py) return { kind: "panel", target: target, edge: "Top", box: { left: s.left, top: s.top, right: s.right, bottom: midY } };
        return { kind: "panel", target: target, edge: "Bottom", box: { left: s.left, top: midY, right: s.right, bottom: s.bottom } };
    }

    /**
     * A tab of a stack is the handle of its panel, and the grip of a section drawn inside its home
     * (.wb-grip[data-wb-drag], UI2-A5) the handle of that section: dragging it (with a mouse past a
     * few pixels, with a finger after holding it) shows where it would land and, on release, tells
     * .NET once. A drag never also picks the tab or presses the grip; Esc cancels.
     */
    var WB_HANDLE = ".wb-head .k-seg__opt, .wb-grip[data-wb-drag]";

    function wbHandlePanel(handle) {
        if (handle.dataset.wbDrag) return handle.dataset.wbDrag;
        var head = handle.closest(".wb-head");
        var tabs = Array.prototype.slice.call(head.querySelectorAll(".k-seg__opt"));
        return (head.dataset.panels || "").split(" ")[tabs.indexOf(handle)];
    }

    function initPanelDrag(root, dotnet) {
        root.addEventListener("contextmenu", function (ev) {
            if (ev.target.closest && ev.target.closest(WB_HANDLE)) ev.preventDefault();
        });
        root.addEventListener("pointerdown", function (down) {
            var handle = down.target.closest && down.target.closest(WB_HANDLE);
            if (!handle || !root.contains(handle) || down.button !== 0) return;
            var panel = wbHandlePanel(handle);
            if (!panel) return;
            var touch = down.pointerType !== "mouse", x0 = down.clientX, y0 = down.clientY, started = false;
            var hold = touch ? setTimeout(function () { begin(down); }, 450) : 0;
            function stop() {
                clearTimeout(hold);
                window.removeEventListener("pointermove", wait);
                window.removeEventListener("pointerup", stop);
                window.removeEventListener("pointercancel", stop);
            }
            function wait(ev) {
                var far = Math.hypot(ev.clientX - x0, ev.clientY - y0);
                if (touch) { if (far > 8) stop(); return; }
                if (far > 6) { stop(); begin(ev); }
            }
            window.addEventListener("pointermove", wait);
            window.addEventListener("pointerup", stop);
            window.addEventListener("pointercancel", stop);

            function begin(ev) {
                if (started) return;
                started = true;
                stop();
                if (touch && navigator.vibrate) { try { navigator.vibrate(10); } catch (_) { /* sin vibración */ } }
                var r = root.getBoundingClientRect();
                var preview = document.createElement("div");
                preview.className = "wb-drop";
                preview.hidden = true;
                root.appendChild(preview);
                var drop = null;
                function at(e) {
                    drop = wbDropAt(root, panel, e.clientX, e.clientY);
                    preview.hidden = !drop;
                    if (!drop) return;
                    var b = drop.box;
                    preview.style.left = (b.left - r.left) + "px";
                    preview.style.top = (b.top - r.top) + "px";
                    preview.style.width = (b.right - b.left) + "px";
                    preview.style.height = (b.bottom - b.top) + "px";
                }
                // The click that ends a drag must not also pick the tab.
                function swallow(e) { e.stopPropagation(); e.preventDefault(); }
                at(ev);
                ui.pointerDrag(ev, {
                    axis: "move",
                    onMove: at,
                    onCancel: function () { preview.remove(); },
                    onEnd: function (e) {
                        at(e);
                        preview.remove();
                        window.addEventListener("click", swallow, true);
                        setTimeout(function () { window.removeEventListener("click", swallow, true); }, 0);
                        // A finger held on a section's grip and lifted where it was: nothing moves.
                        if (handle.dataset.wbDrag && Math.hypot(e.clientX - x0, e.clientY - y0) < 8) return;
                        if (!drop) return;
                        var f = drop.frac || { x: 0, y: 0, w: 0, h: 0 };
                        dotnet.invokeMethodAsync("OnPanelDrop", panel, drop.kind, drop.target, drop.edge, f.x, f.y, f.w, f.h)
                            .catch(function (err) { warn("workbench: el panel «" + panel + "» no llegó a su lugar nuevo", err); });
                    }
                });
            }
        }, true);
    }

    /**
     * With two views on the canvas (UI2-A6), a click or the focus in the one the user is not working
     * in ([data-wb-view] without [data-focused]) makes it the one: .NET is told once per change.
     */
    function initViewFocus(root, dotnet) {
        function into(ev) {
            var v = ev.target.closest && ev.target.closest("[data-wb-view]");
            if (!v || !root.contains(v) || v.hasAttribute("data-focused")) return;
            v.setAttribute("data-focused", "");
            dotnet.invokeMethodAsync("OnCanvasFocus", v.dataset.wbView)
                .catch(function (err) { warn("workbench: la vista «" + v.dataset.wbView + "» no quedó como la de trabajo", err); });
        }
        root.addEventListener("pointerdown", into, true);
        root.addEventListener("focusin", into, true);
    }

    /**
     * A floating panel moves by its header (not by its tab or buttons) and is resized from the grip
     * at its end corner. While dragging only its box moves (no .NET call per frame); on release the
     * box is told to .NET in fractions of the workbench. Esc puts it back.
     */
    function initFloats(root, dotnet) {
        root.addEventListener("pointerdown", function (down) {
            if (down.button !== 0 || !down.target.closest) return;
            var grip = down.target.closest(".wb-float-grip");
            var head = grip ? null : down.target.closest(".wb-head--float");
            if (!grip && (!head || down.target.closest(".k-seg__opt, button, a, input, select"))) return;
            var panel = grip ? grip.dataset.panel : head.dataset.active;
            var body = root.querySelector(':scope > .wb-panel[data-panel="' + panel + '"]');
            var frame = root.querySelector(':scope > .wb-float-frame[data-panel="' + panel + '"]');
            head = head || wbHeadOf(root, panel);
            if (!body || !head) return;
            var r = root.getBoundingClientRect(), rtl = wbRtl(root);
            var hr = head.getBoundingClientRect(), br = body.getBoundingClientRect();
            var parts = [head, body].concat(frame ? [frame] : []);
            var saved = parts.map(function (p) { return p.getAttribute("style"); });
            var x0 = down.clientX, y0 = down.clientY, box = null;
            function restore() { parts.forEach(function (p, i) { p.setAttribute("style", saved[i] || ""); }); }
            function at(e) {
                var dx = e.clientX - x0, dy = e.clientY - y0;
                var left = hr.left, top = hr.top, w = hr.width, h = br.bottom - hr.top;
                if (grip) {
                    var minW = r.width * 0.15, minH = r.height * 0.15;
                    if (rtl) { var nw = Math.max(minW, w - dx); left = hr.right - nw; w = nw; }
                    else w = Math.max(minW, w + dx);
                    h = Math.max(minH, h + dy);
                } else {
                    left = Math.min(Math.max(left + dx, r.left), r.right - w);
                    top = Math.min(Math.max(top + dy, r.top), r.bottom - h);
                }
                box = { left: left, top: top, w: w, h: h };
                var headH = hr.height;
                [[head, headH, 0], [body, h - headH, headH]].concat(frame ? [[frame, h, 0]] : []).forEach(function (p) {
                    p[0].style.left = (left - r.left) + "px";
                    p[0].style.right = "auto";
                    p[0].style.insetInlineStart = "";
                    p[0].style.top = (top - r.top + p[2]) + "px";
                    p[0].style.width = w + "px";
                    p[0].style.height = p[1] + "px";
                });
            }
            ui.pointerDrag(down, {
                axis: grip ? "row" : "move",
                onMove: at,
                onCancel: restore,
                onEnd: function () {
                    restore();
                    if (!box) return;
                    var fx = (rtl ? r.right - (box.left + box.w) : box.left - r.left) / r.width;
                    dotnet.invokeMethodAsync("OnFloatBox", panel, fx, (box.top - r.top) / r.height, box.w / r.width, box.h / r.height)
                        .catch(function (err) { warn("workbench: el panel flotante «" + panel + "» no guardó su lugar", err); });
                }
            });
        }, true);
    }

    /**
     * La mesa del Editor (UI2-A): los divisores, mover paneles por su pestaña y los paneles
     * flotantes (ver initPanelDrag e initFloats). Un divisor se arrastra con una línea guía (nada se
     * reacomoda mientras se mueve, así Monaco y las ondas no se redibujan en cada cuadro) y al
     * soltar se avisa una vez a .NET con el valor: el tamaño de la zona (fracción del ancho o del
     * alto de la mesa) o la parte de la primera de las dos piezas que separa. Esc cancela.
     */
    ui.workbench = {
        init: function (root, dotnet) {
            if (!root || root._kmilaWb) return;
            root._kmilaWb = true;
            initPanelDrag(root, dotnet);
            initFloats(root, dotnet);
            initViewFocus(root, dotnet);
            root.addEventListener("pointerdown", function (ev) {
                var div = ev.target.closest && ev.target.closest(".wb-div");
                if (!div || !root.contains(div) || ev.button !== 0) return;
                var d = div.dataset, row = d.axis === "row";
                var rtl = getComputedStyle(root).direction === "rtl";
                var r = root.getBoundingClientRect();
                var a = null, b = null;
                if (d.kind !== "zone") {
                    a = document.getElementById("wb-cell-" + d.a);
                    b = document.getElementById("wb-cell-" + d.b);
                    if (!a || !b) { warn("workbench: el divisor no encontró sus piezas (" + d.a + ", " + d.b + ")", ""); return; }
                    a = a.getBoundingClientRect(); b = b.getBoundingClientRect();
                }
                var ghost = document.createElement("div");
                ghost.className = "wb-ghost wb-ghost--" + (row ? "row" : "column");
                root.appendChild(ghost);
                var value = null;
                function at(e) {
                    var x = Math.min(Math.max(e.clientX, r.left), r.right), y = Math.min(Math.max(e.clientY, r.top), r.bottom);
                    if (row) ghost.style.left = (x - r.left) + "px"; else ghost.style.top = (y - r.top) + "px";
                    if (d.kind === "zone") {
                        if (d.zone === "Bottom") value = (r.bottom - y) / r.height;
                        else value = ((d.zone === "Left") !== rtl ? x - r.left : r.right - x) / r.width;
                    } else if (row) {
                        var total = a.width + b.width;
                        value = rtl ? (a.right - x) / total : (x - a.left) / total;
                    } else {
                        value = (y - a.top) / (a.height + b.height);
                    }
                }
                at(ev);
                ui.pointerDrag(ev, {
                    axis: row ? "row" : "column",
                    onMove: at,
                    onCancel: function () { ghost.remove(); },
                    onEnd: function () {
                        ghost.remove();
                        dotnet.invokeMethodAsync("OnDivider", d.kind, d.zone || "", d.path || "", parseInt(d.index || "0", 10), value)
                            .catch(function (e) { warn("workbench: el tamaño nuevo no llegó a la mesa", e); });
                    }
                });
            }, true);
        }
    };

    /**
     * Lleva a la vista el elemento con ese id (el destino de un enlace #fragmento: Blazor navega
     * con pushState, que no activa :target, y el destino puede no existir aún al navegar), le da
     * el foco sin volver a desplazar y lo marca un momento con .is-revealed.
     * Devuelve false si no hay tal elemento, para que C# lo registre.
     */
    ui.reveal = function (id) {
        var el = id ? document.getElementById(id) : null;
        if (!el) return false;
        var still = ui.matches("(prefers-reduced-motion: reduce)");
        el.scrollIntoView({ behavior: still ? "auto" : "smooth", block: "start" });
        if (!el.hasAttribute("tabindex")) el.setAttribute("tabindex", "-1");
        el.focus({ preventScroll: true });
        el.classList.add("is-revealed");
        clearTimeout(el._kmilaReveal);
        el._kmilaReveal = setTimeout(function () { el.classList.remove("is-revealed"); }, 2400);
        return true;
    };

    /*
     * Un enlace a un #fragmento de la misma página (<a href="/learn#mod-x" data-reveal="mod-x">):
     * Blazor guarda la dirección y salta al destino sin avisar a C# (LocationChanged no se dispara
     * en la misma página), así que el resaltado y el foco los pone este delegado, después del salto.
     */
    document.addEventListener("click", function (e) {
        if (e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
        var a = e.target && e.target.closest ? e.target.closest("a[data-reveal]") : null;
        if (!a) return;
        var id = a.getAttribute("data-reveal");
        setTimeout(function () {
            if (!ui.reveal(id)) console.warn("[kmila-ui] the link «" + a.getAttribute("href") + "» names #" + id + ", which is not on the page (hidden by a search or a view?)");
        }, 0);
    });

    /** El alto que el CSS le dio a un elemento (p. ej. una sonda con un token en rem); 0 si no hay elemento. */
    ui.blockSize = function (el) { return el && el.getBoundingClientRect ? el.getBoundingClientRect().height : 0; };

    /** Lleva al final una lista que crece y se desplaza sola (Registros, «seguir lo nuevo»). */
    ui.scrollToEnd = function (el) {
        if (!el) return false;
        el.scrollTop = el.scrollHeight;
        return true;
    };

    /** Una página nueva dentro del mismo componente (otra lección) empieza arriba: la ventana y el contenido principal. */
    ui.scrollToStart = function () {
        window.scrollTo(0, 0);
        var main = document.getElementById("kmila-main-content");
        if (main) main.scrollTop = 0;
        return true;
    };

    /**
     * Lista de opciones movida con el teclado (listbox de WAI-ARIA con foco itinerante, el lanzador
     * de Inicio): ↑ ↓ pasan a la opción vecina, Inicio y Fin a la primera y la última. Mover el foco
     * dispara el onfocus de C#, que marca la opción elegida y su tabindex. Se conecta una vez por
     * elemento; devuelve false si no hay elemento, para que C# lo registre.
     */
    ui.listbox = function (el) {
        if (!el) return false;
        if (el._kmilaListbox) return true;
        el._kmilaListbox = true;
        el.addEventListener("keydown", function (e) {
            var opts = Array.prototype.slice.call(el.querySelectorAll('[role="option"]'));
            if (!opts.length) return;
            var i = opts.indexOf(document.activeElement);
            var next = e.key === "ArrowDown" ? Math.min(i + 1, opts.length - 1)
                : e.key === "ArrowUp" ? Math.max(i - 1, 0)
                : e.key === "Home" ? 0
                : e.key === "End" ? opts.length - 1 : -1;
            if (next < 0) return;
            e.preventDefault();
            opts[next].focus();
            opts[next].scrollIntoView({ block: "nearest" });
        });
        return true;
    };

    // ------------------------------------------------------------------
    // 5) Preferencias
    // ------------------------------------------------------------------
    // Las claves que empiezan con prefix (se juntan antes de borrar: borrar mueve los índices).
    function keysStartingWith(prefix) {
        var found = [];
        for (var i = 0; i < localStorage.length; i++) {
            var k = localStorage.key(i);
            if (k && k.indexOf(prefix) === 0) found.push(k);
        }
        return found;
    }

    ui.prefs = {
        removeRetired: function (keys, prefixes) {
            try {
                (keys || []).forEach(function (k) { localStorage.removeItem(k); });
                (prefixes || []).forEach(function (p) { keysStartingWith(p).forEach(function (k) { localStorage.removeItem(k); }); });
            }
            catch (e) { warn("borrar claves retiradas", e); }
        },
        // Borra las claves que empiezan con prefix y dice cuántas eran. Sin try: SafeJs registra el fallo.
        removePrefix: function (prefix) {
            var found = keysStartingWith(prefix);
            found.forEach(function (k) { localStorage.removeItem(k); });
            return found.length;
        }
    };

    // ------------------------------------------------------------------
    // 6) Monaco del Editor (.editor-monaco)
    // ------------------------------------------------------------------
    function editorMonacos() {
        if (!window.monaco || !window.monaco.editor) return [];
        return window.monaco.editor.getEditors().filter(function (e) {
            var dom = e.getDomNode && e.getDomNode();
            return dom && dom.isConnected && dom.closest && dom.closest(".editor-monaco");
        });
    }

    // The notice is a Monaco "zone widget": a view zone only reserves the room under the line
    // (view zones sit under the text layer, which takes their clicks) and an overlay widget,
    // above the text, holds the notice with its buttons at the zone's top.
    var zone = null; // { editor, id, zone, node, widget, layoutSub, observer }

    function removeZone() {
        if (!zone) return;
        var z = zone;
        zone = null;
        try { z.editor.changeViewZones(function (acc) { acc.removeZone(z.id); }); }
        catch (e) { warn("quitar el aviso en línea", e); }
        try { if (z.widget) z.editor.removeOverlayWidget(z.widget); }
        catch (e) { warn("quitar el aviso en línea (capa)", e); }
        if (z.layoutSub) z.layoutSub.dispose();
        if (z.observer) z.observer.disconnect();
    }

    /** La altura del aviso con el ancho de texto del editor (una medida del momento, no un tamaño fijo). */
    function measure(editor, node) {
        var host = editor.getDomNode();
        var info = editor.getLayoutInfo();
        var probe = node.cloneNode(true);
        probe.style.position = "absolute";
        probe.style.visibility = "hidden";
        probe.style.inlineSize = Math.max(0, info.contentWidth - info.verticalScrollbarWidth) + "px";
        host.appendChild(probe);
        var cs = getComputedStyle(probe);
        var h = probe.getBoundingClientRect().height + parseFloat(cs.marginTop) + parseFloat(cs.marginBottom);
        probe.remove();
        return Math.ceil(h);
    }

    function diagNode(data, dotnet) {
        var node = document.createElement("div");
        node.className = "ed-diag ed-diag--" + (data.error ? "error" : "warning");
        node.setAttribute("role", "group");
        node.setAttribute("aria-label", data.label || "");
        node.setAttribute("data-testid", "inline-diagnostic");
        var head = document.createElement("div");
        head.className = "ed-diag__head";
        var icon = document.createElement("i");
        icon.className = "bi " + (data.error ? "bi-x-octagon" : "bi-exclamation-triangle") + " ed-diag__icon";
        icon.setAttribute("aria-hidden", "true");
        var what = document.createElement("strong");
        what.className = "ed-diag__what";
        what.textContent = data.what || "";
        var where = document.createElement("span");
        where.className = "ed-diag__where";
        where.textContent = data.where || "";
        head.appendChild(icon); head.appendChild(what); head.appendChild(where);
        node.appendChild(head);
        if (data.why) {
            var p = document.createElement("p");
            p.className = "ed-diag__why";
            p.textContent = data.why;
            node.appendChild(p);
        }
        var actions = document.createElement("div");
        actions.className = "ed-diag__actions";
        (data.actions || []).forEach(function (a) {
            var b = document.createElement("button");
            b.type = "button";
            b.className = "kmila-btn kmila-btn--sm" + (a.primary ? " kmila-btn--accent" : " kmila-btn--ghost");
            b.textContent = a.label;
            b.setAttribute("data-testid", "inline-diagnostic-" + a.id);
            b.addEventListener("mousedown", function (e) { e.stopPropagation(); });
            b.addEventListener("click", function (e) {
                e.preventDefault();
                e.stopPropagation();
                dotnet.invokeMethodAsync("OnProblemAction", a.id).catch(function (err) { warn("acción del aviso " + a.id, err); });
            });
            actions.appendChild(b);
        });
        node.appendChild(actions);
        return node;
    }

    ui.code = {
        /**
         * Avisa a .NET (OnCodeWord) de cada clic en el texto del código: la palabra tocada (o null),
         * su línea y el punto de la pantalla. Un solo manejador por editor.
         */
        attach: function (dotnet) {
            editorMonacos().forEach(function (editor) {
                if (editor._kmilaCodeClicks) editor._kmilaCodeClicks.dispose();
                editor._kmilaCodeClicks = editor.onMouseUp(function (e) {
                    if (!e || !e.target || e.target.type !== 6 /* CONTENT_TEXT */) return;
                    var pos = e.target.position, model = editor.getModel();
                    if (!pos || !model) return;
                    var sel = editor.getSelection();
                    if (sel && !sel.isEmpty()) return; // seleccionar texto no es tocar una señal
                    var w = model.getWordAtPosition(pos);
                    var ev = e.event && e.event.browserEvent;
                    dotnet.invokeMethodAsync("OnCodeWord", w ? w.word : null, pos.lineNumber,
                        ev ? ev.clientX : 0, ev ? ev.clientY : 0).catch(function (err) { warn("clic en el código", err); });
                });
            });
        },
        /**
         * Muestra el aviso de un problema bajo su línea en el Monaco del archivo `file` (una zona de
         * vista). data: { what, where, why, error, label, actions: [{ id, label, primary }] }.
         */
        showProblem: function (line, data, dotnet) {
            removeZone();
            var editor = editorMonacos().find(function (e) { return e.hasTextFocus() || e.hasWidgetFocus(); }) || editorMonacos()[0];
            if (!editor || !editor.getModel()) return false;
            line = Math.max(1, Math.min(line, editor.getModel().getLineCount()));
            var node = diagNode(data, dotnet);
            node.style.position = "absolute";
            var z = { editor: editor, node: node, line: line, id: null };
            // Runtime measures of the editor (not fixed sizes): where its text starts and how wide it is.
            function place(top) {
                var info = editor.getLayoutInfo();
                node.style.top = top + "px";
                node.style.left = info.contentLeft + "px";
                node.style.width = Math.max(0, info.contentWidth - info.verticalScrollbarWidth) + "px";
            }
            z.widget = {
                getId: function () { return "kmila.inline-problem"; },
                getDomNode: function () { return node; },
                getPosition: function () { return null; }
            };
            // Monaco hides a zone's node (display: none) once it scrolls out of view; the notice follows.
            var holder = document.createElement("div");
            z.observer = new MutationObserver(function () { node.style.display = holder.style.display === "none" ? "none" : ""; });
            z.observer.observe(holder, { attributes: true, attributeFilter: ["style"] });
            try {
                editor.addOverlayWidget(z.widget);
                editor.changeViewZones(function (acc) {
                    z.zone = { afterLineNumber: line, heightInPx: measure(editor, node), domNode: holder, onDomNodeTop: place };
                    z.id = acc.addZone(z.zone);
                });
                z.layoutSub = editor.onDidLayoutChange(function () {
                    z.zone.heightInPx = measure(editor, node);
                    editor.changeViewZones(function (acc) { acc.layoutZone(z.id); });
                });
                zone = z;
                // A notice under a line out of view would go unseen (on a phone the editor shows a few
                // lines): bring its line to the middle, without moving the cursor.
                editor.revealLineInCenterIfOutsideViewport(line);
                return true;
            } catch (e) { warn("mostrar el aviso en línea", e); return false; }
        },
        clearProblem: removeZone,
        /** Lleva el cursor a la línea, la centra y la resalta un momento. */
        revealLine: function (line) {
            var editor = editorMonacos()[0];
            if (!editor || !editor.getModel()) return false;
            line = Math.max(1, Math.min(line, editor.getModel().getLineCount()));
            editor.revealLineInCenter(line);
            editor.setPosition({ lineNumber: line, column: 1 });
            editor.focus();
            var ids = editor.deltaDecorations([], [{ range: new window.monaco.Range(line, 1, line, 1), options: { isWholeLine: true, className: "ed-goto" } }]);
            setTimeout(function () { try { editor.deltaDecorations(ids, []); } catch (e) { warn("quitar el resaltado de la línea", e); } }, 1600);
            return true;
        }
    };
})();
