// kmila-mermaid.mjs — the one Mermaid setup of the three hosts (Web, Wasm, MAUI), loaded as
// <script type="module" src="_content/Kmila.Shared/js/kmila-mermaid.mjs?v=N">. Until UI1-D3 each
// host page carried its own inline copy and they had drifted (Wasm drew labels as HTML, which the
// SVG/PNG export strips, leaving empty boxes).
//
// It exposes:
//   window.kmilaMermaidRun()            renders every visible <pre class="mermaid"> not yet drawn
//                                       (lessons, concepts, the editor's control flow);
//   window.kmilaMermaidError(root)      the reason the diagram inside `root` could not be drawn, or null.
//
// Two rules keep a diagram from breaking (UI1-D3):
//   1. A diagram is drawn only while it is visible. Mermaid measures text and boxes with getBBox;
//      inside a hidden element everything measures 0, the edge layout throws ("Could not find a
//      suitable point for the given distance") and leaves half an SVG behind. A hidden diagram
//      waits (ResizeObserver) and is drawn when it gets a size.
//   2. A failed render puts the original source back. Mermaid reads the element's text; after a
//      failure that text was the half-drawn SVG (~400 000 characters), so the next attempt drew
//      "Maximum text size in diagram exceeded" instead of the diagram.
import mermaid from '../lib/mermaid/mermaid.esm.min.mjs';

// Live token values, so diagrams follow the light and the dark theme (audit 2026-06-14, A-12:
// Mermaid's default theme draws pale-yellow boxes that clash with the app).
const cssVar = (name, fallback) => {
    const v = getComputedStyle(document.documentElement).getPropertyValue(name).trim();
    return v || fallback;
};

const kmilaMermaidConfig = () => {
    const dark = document.documentElement.getAttribute('data-bs-theme') === 'dark';
    return {
        startOnLoad: false,
        securityLevel: 'strict',
        theme: 'base',
        // Top-level htmlLabels governs NODE labels (Mermaid's labelHelper reads
        // getConfig().htmlLabels; flowchart.htmlLabels only governs edge labels). Both must be
        // false, or the text goes into a <foreignObject> that the export sanitiser strips.
        htmlLabels: false,
        // Large control-flow diagrams pass Mermaid's default ceilings (maxEdges 500,
        // maxTextSize 50 000) and fall back to an error box.
        maxEdges: 2000,
        maxTextSize: 200000,
        flowchart: {
            // Wide diagrams keep their size; the viewer's pan and zoom handle it.
            useMaxWidth: false,
            // Native SVG <text>: survives serialisation and never taints the export canvas.
            htmlLabels: false,
            nodeSpacing: 40,
            rankSpacing: 50,
            padding: 12,
        },
        themeVariables: {
            fontFamily: cssVar('--font-sans', 'system-ui, sans-serif'),
            background: cssVar('--surface-1', dark ? '#0f172a' : '#ffffff'),
            primaryColor: cssVar('--surface-2', dark ? '#1e293b' : '#f1f5f9'),
            primaryTextColor: cssVar('--text-strong', dark ? '#f8fafc' : '#0f172a'),
            primaryBorderColor: cssVar('--kmila-accent', '#1f57c4'),
            lineColor: cssVar('--text-muted', dark ? '#94a3b8' : '#64748b'),
            secondaryColor: cssVar('--surface-3', dark ? '#334155' : '#e2e8f0'),
            tertiaryColor: cssVar('--surface-2', dark ? '#1e293b' : '#f8fafc'),
            textColor: cssVar('--text-default', dark ? '#e2e8f0' : '#1e293b'),
        },
    };
};
mermaid.initialize(kmilaMermaidConfig());

const SRC = 'data-kmila-mermaid-src';
const ERR = 'data-kmila-mermaid-error';

/** Is the element laid out (not inside display:none / [hidden])? */
const isShown = el => el.isConnected && el.getClientRects().length > 0;

// Hidden diagrams wait here and are drawn as soon as they get a size (rule 1).
const waitingToShow = new ResizeObserver(entries => {
    let any = false;
    for (const e of entries) {
        if (isShown(e.target)) { waitingToShow.unobserve(e.target); any = true; }
    }
    if (any) window.kmilaMermaidRun();
});

// v11.15 splits the diagram grammars into lazy chunks: `run` alone can race the first import()
// of the flowchart chunk, so `parse(src)` is awaited first. Single flight + a pending flag
// coalesce overlapping calls (page load, LessonView/FlowDiagramViewer renders, theme swaps).
let running = false;
let pending = false;
window.kmilaMermaidRun = async function () {
    if (running) { pending = true; return; }
    running = true;
    try {
        do {
            pending = false;
            await new Promise(r => requestAnimationFrame(r));
            const nodes = Array.from(document.querySelectorAll('pre.mermaid:not([data-processed])'));
            for (const el of nodes) {
                // Mermaid replaces the element's content with the SVG: keep the source to redraw it
                // (theme switch, a failed attempt).
                if (!el.hasAttribute(SRC)) el.setAttribute(SRC, el.textContent || '');
            }
            for (const el of nodes) {
                if (!isShown(el)) { waitingToShow.observe(el); continue; }
                const src = el.getAttribute(SRC) || '';
                try {
                    await mermaid.parse(src);
                    await mermaid.run({ nodes: [el] });
                    el.removeAttribute(ERR);
                } catch (e) {
                    const reason = (e && e.message) ? e.message : String(e);
                    console.warn('[mermaid] the diagram could not be drawn:', reason, '| source starts:', src.slice(0, 80));
                    // Rule 2: back to the source, so the next attempt draws the diagram and not the
                    // half-drawn SVG; the reason stays on the element for the page to show.
                    el.textContent = src;
                    el.removeAttribute('data-processed');
                    el.setAttribute(ERR, reason);
                }
            }
        } while (pending);
    } finally {
        running = false;
    }
};

/** The reason the diagram inside `root` (element or selector) was not drawn, or null when it was. */
window.kmilaMermaidError = function (root) {
    const r = typeof root === 'string' ? document.querySelector(root) : root;
    const pre = r && r.querySelector('pre.mermaid');
    return pre ? pre.getAttribute(ERR) : null;
};

// Theme switch: redraw every diagram from its source with the new colours.
new MutationObserver(() => {
    mermaid.initialize(kmilaMermaidConfig());
    document.querySelectorAll('pre.mermaid').forEach(el => {
        const src = el.getAttribute(SRC);
        if (src !== null) el.textContent = src;
        el.removeAttribute('data-processed');
    });
    window.kmilaMermaidRun();
}).observe(document.documentElement, { attributes: true, attributeFilter: ['data-bs-theme'] });

if (document.readyState === 'complete') window.kmilaMermaidRun();
else window.addEventListener('load', () => window.kmilaMermaidRun());
