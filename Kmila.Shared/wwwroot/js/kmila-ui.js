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
     5) kmilaUi.prefs — limpieza de claves retiradas.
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
        /** Registra una capa abierta. opts: { trap: bool (cajón), focusFirst: bool, restoreFocus: bool }. */
        open: function (id, el, anchor, dotnet, opts) {
            opts = opts || {};
            ui.overlays.forget(id);
            var layer = { id: id, el: el, anchor: anchor || null, dotnet: dotnet, trap: !!opts.trap,
                restore: opts.restoreFocus !== false ? (document.activeElement || anchor) : null };
            stack.push(layer);
            if (opts.focusFirst && el) {
                requestAnimationFrame(function () {
                    var f = el.querySelector("[data-autofocus]") || el.querySelector(FOCUSABLE);
                    if (f) { try { f.focus({ preventScroll: true }); } catch (e) { warn("foco inicial de " + id, e); } }
                });
            }
        },
        /** Quita la capa de la pila y devuelve el foco a donde estaba. */
        close: function (id) {
            for (var i = stack.length - 1; i >= 0; i--) {
                if (stack[i].id === id) {
                    var layer = stack.splice(i, 1)[0];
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
            for (var i = stack.length - 1; i >= 0; i--) if (stack[i].id === id) stack.splice(i, 1);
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

    /** El ancla real: el contenedor .k-anchor usa display: contents y no tiene caja. */
    function anchorBox(anchor) {
        if (!anchor) return null;
        var r = anchor.getBoundingClientRect();
        if (r.width === 0 && r.height === 0 && anchor.firstElementChild) return anchor.firstElementChild;
        return anchor;
    }

    /** Coloca y muestra un panel de KPopover (en celular, una hoja inferior se queda abajo). */
    ui.placeAndShow = function (el, anchor, placement) {
        if (!el) return;
        var sheet = el.classList.contains("k-pop--sheet") && window.matchMedia("(max-width: 47.99em)").matches;
        if (!sheet) ui.place(el, anchorBox(anchor), placement);
        el.removeAttribute("data-placing");
        if (el.getAttribute("role") === "menu") menuKeys(el);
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
    // 4) Modo
    // ------------------------------------------------------------------
    ui.mode = {
        apply: function (mode) { document.documentElement.setAttribute("data-mode", mode === "advanced" ? "advanced" : "simple"); }
    };

    // ------------------------------------------------------------------
    // 5) Preferencias
    // ------------------------------------------------------------------
    ui.prefs = {
        removeRetired: function (keys) {
            try { (keys || []).forEach(function (k) { localStorage.removeItem(k); }); }
            catch (e) { warn("borrar claves retiradas", e); }
        }
    };
})();
