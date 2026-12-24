# Kmila-9s: A Multiplatform VHDL Learning and Debugging Tool

**Official Title:** Aplicación Multiplataforma para el Aprendizaje y Depuración de Código VHDL sin Requerimiento de Hardware Físico (Multiplatform Application for Learning and Debugging VHDL Code without Requiring Physical Hardware)

**Author:** Ulrich Tamayo Daniel
**Version:** 1.62.0
**Last Updated:** November 15, 2026

📖 **[Manual de Usuario (español)](../docs/manual/README.md)** — guía paso a paso de cada sección de la app, con capturas anotadas, FAQ y solución de errores.

> **Note:** the in-app version string (`APP_VERSION`), the README and the push branch are all `v1.62.0`.

> **Recent changelog highlights** (full details in [`Documentacion/`](../../../Documentacion/)):
> - **2026-12-21 Own IR and neutral semantics (v3.3.1, Fase 3 stage 2)**: bench VCDs unchanged (hashes identical to `Tests/baseline/2026-11-24-v320`); traces, `shape` and the CLI are unchanged too.
>   - **Behaviour, checked against GHDL 6.0.0:**
>     - `kmila check` reports a package's scalar subtype used without a `use` clause (`GHDL-NOT-VISIBLE`).
>     - A driver of a target with a dynamic index covers the target's longest static prefix (LRM 14.7.2), so `r.data(i)` in one process and `r.valid` in another no longer resolve to `X`.
>   - **Front-end API:**
>     - `IrDesign.Runtime` (an `IrRuntime`) replaces the internal `IrDesign.Context`, and `Kmila.Frontend` uses no internal of the Interpreter.
>     - `IHdlLibraryService`/`HdlLibraries` prepare libraries, which is no longer part of `IHdlFrontend`.
>     - `ProgramBuilder.Libraries`/`PreparedLibraries.Catalog` give a neutral library tree (UI queue P19).
>     - `IrSignal.DeclaredType` (`IrType`: `Name`, `Resolved`, `RecordLeaves`) is filled.
> - **2026-12-18 VHDL analyzer apart from the neutral engine, opaque load (v3.3.0, Fase 3 stage 1)** — bench VCDs unchanged (hashes identical to `Tests/baseline/2026-11-24-v320`), traces, `shape` and the CLI unchanged.
>   - **Namespaces:** the Interpreter is folder = namespace: `Interpreter.Vhdl.{Analysis,Semantics,Readers,Lowering,Models}` (the VHDL analyzer) and `Interpreter.Engine{,.Execution,.Models}` (the neutral engine); `Interpreter.Services`/`Interpreter.Models` are gone.
>   - **Front-end API:** `DesignLoad` (a load, opaque) replaces `DesignContext` in `IHdlFrontend`; `PreparedLibraries` replaces the `CompiledLibrary` lists; a parse is read through `DesignUnit` (`Name`, `HasBody`, `PortCount`, `Design`) — `ParsedUnit.Units`, `DesignResult.Units`/`TopUnit`, `PickTop(units)`, `DesignHierarchy.DesignUnits`. `Entities`/`Top`/`IrOf(Entity)`/`PickTop(Entity)`/`DesignHierarchy.Units` stay hidden for the UI until it moves (UI queue P17). `ParseFile(path)` without a load is gone (`AnalyzeEach([path])`); `IrDesign.Context` is internal (`IrDesign.CompileCount` is the neutral counter).
>   - **One scan per build:** `ProgramBuilder` builds the hierarchy from its own load (`DesignHierarchy.Of(result)`), not by analysing the project again.
> - **2026-12-13 End of Phase 2 (v3.2.8)** — bench VCDs unchanged (hashes identical to `Tests/baseline/2026-11-24-v320`).
>   - **Culture:** the engine, the front-end and the CLI give the same results under any culture (`tr_TR` included).
>   - **UI queue:** M8 (Visual Run pauses on the tick it shows) and M9 (running the active file elaborates its instances); removing a project removes its files, runs and settings in one transaction.
>   - **Seams:** `IReferenceSynthesizer`, `IBlockCodec`, `IHighlighter`, `IHdlFrontend.LoadCounters`; `DesignHierarchy.WithFabric` (another FPGA does not parse the project again).
>   - **LUT oracle:** `GhdlReferenceSimulator.SynthAsync` keeps GHDL's notes out of the Verilog netlist, so yosys reads the memories.
> - **2026-12-11 The rest of the viewer in femtoseconds (UI2-B4b, unreleased; branch `ui2-b`)** — simulation output unchanged. **Step-by-step replay:** `TimelineStep.TFs` (JSON `tfs`, optional) holds each step's exact instant and `TimelineStep.InstantFs` is the one place that turns a step into a time (`TFs`, or the start of ns `T` for lesson timelines, whose `T` stays an ordinal); `ReplayBuilder` steps on the distinct instants in fs (two changes inside one ns are two steps) and evaluates each step at `TimeFs <= instant`; `ReplayBuilder.Step` builds the steps of the post-run builder and of the live tape alike; `ReplayState` puts the shared cursor on the step's instant, so the transport, the schematic's wire values and the signal card read the same instant (before: the cursor at the start of the ns, the values at its end). **Full view:** `WaveformData.ViewEndFs` pads one unit of the run's length — 1 ns for a run of at least 1 ns (as before), 1 ps or 1 fs for a shorter one (a 5 ps run opens to 6 ps instead of 1 ns). **Time text by resolution:** `WaveformData.FormatTime(fs, resolutionFs)` writes the decimals the resolution can tell apart; `WaveformData.RulerLabel` (viewer ruler and image export) uses the coarser of the ticks' grain and one pixel, so a ruler never mixes 2 and 3 decimals and a tick reads exactly (`1.041 µs`, not `1.04 µs`); the hover chip (`formatTime(fs, resFs)` in `app.js`) uses one pixel. `FormatTime(fs)` keeps its output. The transport buttons have test ids (`{TestId}-restart|back|forward|close`).
> - **2026-12-11 Waveform viewer in femtoseconds (UI2-B4, unreleased; branch `ui2-b`)** — simulation output unchanged. The waveform keeps every instant in fs, as the engine runs: `WaveformTransition.TimeFs` (built with `WaveformTransition.AtFs`), no collapse to whole ns (each distinct instant is kept; the deltas of one fs still keep the last value), so an `after 3 ps` is drawn and exported at its instant and a glitch inside one ns is visible. Queries, windows (`GetWindowFs`, `IndexAtOrBeforeFs`, `TransitionAtOrBeforeFs`, `ValueAtFs`), the long-run archive (`ITransitionArchive.LastAtOrBeforeFs`/`ReadRangeFs`, trace file in fs), the trace geometry (`WaveTraceGeometry.SliceFs`/`AppendTraceFs`), the image export (`WaveformExporter.BuildSvgFs`, `PaginateRange` and `WaveformExportRequest` in fs), the ruler (`WaveformData.RulerTickFs`), the cursor (JS rounds to the nearest fs) and time breakpoints are in fs; the zoom goes down to 10 px/ps. One time text, `WaveformData.FormatTime` (whole ns read as before; a sub-ns instant keeps three decimals: `1.003 ns`, `250 ps`), mirrored by `formatTime` in `app.js` for the hover chip. The viewer's VCD moved to `Services/Waveform/WaveformVcdWriter` (fs, `$timescale` `1ps` or `1fs` as the engine chooses; bit helpers in `WaveBits`); using the engine's `ExportToVcd` for the current run waits on an engine filter (queue M4). The embedded lesson viewer no longer shows a VCD button that did nothing. JSON writes `TimeFs` and still reads the `TimeNs` of runs saved before. **Compatibility in ns (rule 34 of the handoff):** the ns constructor and `TimeNs` of `WaveformTransition`, the ns members of `ITransitionArchive` and the ns queries (`ValueAtNs`, `IndexAtOrBefore`, `GetWindow`, `Slice`, `AppendTrace`, `BuildSvg`) stay with the meaning they had — a point query reads the end of that ns, a view starts at the start of its ns — so existing tests and the grade (`PracticeEvaluator` samples whole ns) are unchanged. `ExecutionTimeline.T` stays in ns.
> - **2026-12-11 Explicit contexts, names by scope, LUT estimate within yosys (v3.2.7, Fase 2)** — bench VCDs unchanged (hashes identical to `Tests/baseline/2026-11-24-v320`).
>   - **Contexts:** every load has its own `DesignContext` and every run its own `SimulationContext`. Nothing is ambient or global anymore (`EngineState`, the global lock, is gone), so loads and runs work concurrently.
>   - **Front-end API:**
>     - `ParseSource`/`ParseFile` are a load of their own, which scans std/IEEE and the text itself;
>     - `Flatten(DesignResult, top)` flattens a design in its own load, with its packages;
>     - `DesignResult.CheckErrors` lists what a syntax check rejects (M6);
>     - `DesignLoadException` reports a testbench that does not load (M2);
>     - `HdlRegistry` is the immutable language and front-end registry behind `HdlLanguages`/`Frontends`.
>   - **Names and architectures:** a name is resolved where a unit sees it (its regions and `use` clauses; one that is not visible still runs and warns `GHDL-NOT-VISIBLE`). An instance `entity work.e(arch)` binds the architecture it names, in simulation and synthesis.
>   - **LUT estimate:** 422 of 442 corpus designs fall within `max(4, 0.5 × yosys)`.
>   - **Cleanup:** the stale `App/Kmila/Devices/` copy is removed; the catalogue is `Kmila.Shared/wwwroot/Devices`.
> - **2026-12-06 Engine queue items in the UI (UI2-B, unreleased; branch `ui2-b`)** — simulation output unchanged (VCD hashes identical to `Tests/baseline/2026-11-24-v320`). (1) The end-of-run OS notification no longer holds the interop call while the browser's permission prompt is pending, so an unanswered prompt or a page change is not logged as an unexpected failure (`app.js` `kmilaNotifySimEnd`, `WebSimEndNotifier` uses `SafeJs.IsTransient`). (2) In testbench mode **Run compiles first** and stops at «Compilación fallida»; a failure that happens before the design loads (an unknown library) shows alone in Problems (`ProblemsList.ShowFailure`), not attached to the previous design; the unused `SimulationControl.RunFailed` was removed. (3) **Every enumeration is drawn as a lane labelled with its literal**, whether it is a signal or a record field and whatever its width: the waveform kind `"enum"` (`WaveformSignal.IsEnum`, `Literals`, `HasRadix`, `HasBits`), one classifier `WaveformData.Classify`, no width badge, bit rows or base; the viewer's VCD writes the literal's position, as the engine does; `Value` stays null, so practice grading is unchanged. Kmila-style bus labels are written only when the text fits its plateau. Engine-side gaps go to `Documentacion/handoffs/planes/PENDIENTES_MOTOR_desde_la_UI.md` (M1–M3). The waveform viewer in fs (P2) was postponed by the user.
> - **2026-12-06 LUT estimate against yosys, fabric profiles, exact Visual Run delays (v3.2.6, Fase 2)** — simulation output unchanged (VCD hashes identical to `Tests/baseline/2026-11-24-v320`). The LUT estimate is calibrated against yosys `synth_ice40` (398 of 442 corpus designs within `max(4, 0.5 × yosys)`; e.g. an 8-bit counter is 9 LUTs, a 7-segment decoder 7). Each device JSON in `Kmila.Shared/wwwroot/Devices` carries a `fabric` block (LUT inputs, carry chain, flip-flop CE/reset, block RAM size, multiplier width) read as `FPGA.FabricProfile()`; `kmila fit --fpga` maps with the chosen device's profile (the editor's resource panels still use the generic profile until their razor passes it). Visual Run keeps its 10 ns frames but runs the design's own instants between frames at their exact time. Port paths (`v(3)`, `p.lo`) resolve through the design's front-end (`IHdlFrontend.ResolvePort`). One table of time units (`TimeScale.FsPerUnit`).
> - **2026-12-05 Packed values and per-run store (v3.2.5, Fase 2)** — simulation output unchanged (VCD hashes identical to `Tests/baseline/2026-11-24-v320`). **Run again** without recompiling now starts from the declared values (it used to inherit the previous run's final values). Stimulus and initial values are parsed by the design's front-end (`IHdlFrontend.ParseValue`); waveforms, replay and Visual Run read `IrValue`. Permissive execution (rule 26): code GHDL rejects but with a clear intent runs with a warning; `kmila check` stays strict. IEEE 2008 `math_real`/`fixed_pkg`/`float_pkg` read verbatim; `real` signals in the VCD. No silent `catch` in the UI (`SafeJs`, `KmilaToastService.Failure`).
> - **2026-11-30 Synthesis, resources and flow over the IR; clear errors (v3.2.4, Fase 2)** — simulation output unchanged (VCD hashes identical to `Tests/baseline/2026-11-24-v320`). The **Flujo** tab and `kmila flow` are built from `Services/Flow/FlowModel` (PlantUML and Mermaid renderers; the real number of case branches); the schematic, `kmila synth` and resource figures read the engine's public IR (`IrNode`, statement views, `IrWalk`) and the resources are counted from the synthesized netlist. `Kmila.Frontend/DesignHierarchy` resolves instances (specialized by `generic map`, also non-leaf children) and owns the shared netlist and the self/hierarchical resources used by the entity view, the status bar and `kmila fit`. Errors: run-time messages in GHDL style (`file:line:@time:(severity): text`, no stack trace in Output), analysis errors as `file:line:col: error [code]: reason` in the editor, the CLI (`CliError`, one printer for every command) and the API (422 `design_error` with file/line/column); the local API fails closed when its token does not load. Removed: `PlantUmlFlowEmitter`, `HierarchyLoader`. See `Documentacion/CHANGELOG.md`.
> - **2026-11-15 Concepts › Execution models rework (v2.5.0)** — additive; simulation core untouched. Four phases on the `m-execution-models` module. (1) **Anatomy figures** — six interactive isometric figures served from `wwwroot/anatomia/` and embedded in the lessons through `<iframe>` (all 7 languages, language-neutral drawings): `exec-restaurant` (the waitress analogy — sequential / concurrent-polling / concurrent-with-bells / 5 waitresses in parallel, live Gantt chart; lessons 01, 03, 04), `exec-mailbox` (variable notepad vs signal letter delivered by the δ mail truck; 02), `exec-photo` (one snapshot, one flash = one delta; 03), `exec-conveyor` (simulator event queue vs hardware pipes; 04), `exec-doorbell` (sensitivity list, `process(a, b)` bug vs `process(a, b, out1)` fix; 05), `exec-turnstile` (half-adder pipes + clocked register; 06). (2) **Player ↔ figure sync** — once the student uses the lesson's `ExecutionPlayer`, each step is mirrored into the figures (`kmilaFigureStep` → `postMessage {kmilaFig:"step", index}`); fixed off-by-one line highlights in the lesson-05/06 timelines. (3) **Block-exercise interpreter** — new `wwwroot/js/kmila-exec-sim.js` runs *any* block arrangement in a per-exercise world (`recipe`, `kitchen`, `logic`, `clocked`, `restaurant`, `signals`) and returns a timeline + verdict + 0–3 stars (pre-baked compositions are now only a fallback); `ConceptExerciseView` adds a live VHDL/program panel, progressive hints and best-stars (per device, `localStorage`). e2 renamed **Parallel kitchen** (it showed parallelism, not concurrency); new **e5 Waitress scheduler** (its run replays in the restaurant figure) and **e6 Notepad or mailbox?**. (4) **i18n** — block labels translated through a `kmilaBlockText` hook in `kmila-blocks.js` (emoji removed); 8 new `CONCEPTS_EXERCISE_*` keys × 7 dictionaries; exercise briefs in all 7 languages. Also fixed an app-wide opaque backdrop behind every anatomy iframe (`color-scheme` mismatch) and unwrapped hard-wrapped lesson prose (the Markdown renderer turns newlines into `<br>`). Files: `wwwroot/js/kmila-exec-sim.js` (new), `wwwroot/js/kmila-blocks.js`, `wwwroot/js/app.js`, `Components/ExecutionPlayer.razor`, `Pages/ConceptExerciseView.razor`, `Models/ConceptExercise.cs`, `wwwroot/css/pages.css`, `wwwroot/anatomia/exec-*.html`, `wwwroot/Concepts/**`, 3 host pages (`kmila-blocks.js?v=5`, new `kmila-exec-sim.js?v=1`). Tests: `node --test Tests/Unit/js/kmila-exec-sim.test.mjs` (20/20) + the exercise/catalog xUnit tests.
> - **2026-11-03 Schematic Replay + bundled release (v1.62.0)** — The **Schematic** view (`SchematicViewer.razor`) gains a step-by-step **Replay** ("Reproducción"): once a run is captured, a Replay button plays that execution back through the circuit diagram with a full transport — Restart / Step± / Play-Pause / scrubber, plus **speed** (0.25×–4×), **detail / number of stops** (Bajo 50 / Normal 200 / Alto 1000 / Máximo 5000), **loop**, **focus active path**, and **auto-replay-on-run** (persisted in `localStorage`); keyboard Space/←/→/R. The circuit glow, the Monaco code-line highlight and the waveform cursor all advance from one step cursor, so a student sees directly how the circuit interacts with the code. App-layer only (no Parser/Interpreter/Debugger/Synthesis edits): reuses the already-captured `ExecutionTimelineDoc` + `TimelineRunner` and drives the existing `ReplayState` / `SignalCursorBus` / `OnLiveStepChanged` pathway the schematic and editor already consume. Key points: cell glow fires on a cell's **output** net change only ("this gate drove a new value") so a propagation reads as a wave rather than lighting whole fan-out regions; the `is-active-step` Blazor glow is gated to replay/paused (`ShowStepGlow`) so the free-run JS glow (`is-live-on`) is not clobbered; the shared cursor is advanced during live stepping and during a free run (~5 Hz) so the Debug value chips + wire colours track the engine instead of freezing. Files: `Services/ReplayState.cs`, `Components/SchematicViewer.razor`, `Pages/Editor.razor`, `wwwroot/css/pages.css`, 7 dictionaries (`SCHEMATIC_REPLAY_*`). This tag also ships the previously-unreleased work carried in the tree: **Practice tiered hints** (3-level escalated hints, `hints.json` per exercise, `PRACTICE_HINT_*`), **schematic cell sizing** (`SchematicCellSizing`, `BlockSkins`), and the **entity-scope "Flattened"** option (parses a structural design's flat source so its gate schematic renders). `APP_VERSION v1.61.0 → v1.62.0`; cache-bust `pages.css?v=58 → v=59` in all 3 hosts. Web + Wasm Release builds green; `Kmila.Shared.Tests` 196/196.
> - **2026-10-30 Run-target menu opens upward (v1.60.1)** — display/UI only; simulation core untouched; follow-up polish on v1.60.0. The Run-target caret panel (`.run-bar__run-target-panel`) was anchored `top: calc(100% + 4px)` and opened **downward**; because the run bar sits low in the editor layout, the panel — especially with the new entry-point file picker expanded — clipped off the bottom of the viewport (confirmed live: the file list rendered below the fold). Fix: anchor it `bottom: calc(100% + 4px)` so it opens **upward** into the tall editor, which always has room, plus a `max-height: min(70vh, 460px); overflow-y: auto` safety cap (rarely engages — the inner picker already bounds itself at 220px). CSS-only; no `.razor` or engine edits. Cache-bust `pages.css?v=57 → v=58` in all 3 hosts; `APP_VERSION v1.60.0 → v1.60.1`.
> - **2026-10-29 Run-target chooser always discoverable (v1.60.0)** — display/UI only; simulation core untouched; Web + Wasm Release builds green. The Run-button caret menu that chooses whether **Run** simulates the project's **entry point** or the **active file** was gated behind `ShowRunTargetMenu => !string.IsNullOrEmpty(EntryPointFileName)` (`Components/RunBar.razor`), so a project with **no entry point set showed no caret at all** — the user's "the build current file or another file option is not showing and won't let me select which one". The only way to designate an entry point was the FilesCard kebab ★ "Set as entry point", undiscoverable from the run bar. Fix: (1) **Caret always shows** when a run is meaningful (`ShowRunTargetMenu` now true when there's an active file, an entry point, or selectable files). (2) When **no entry point is set**, the Entry-point row expands an **inline VHDL file picker** (new `SelectableFiles` param + `run-bar__entry-picker` list) so the user can promote any file to entry point right from the menu; picking one persists it via the **same `KMILA_PROJECT_MAIN_FILE_` marker** the FilesCard ★ uses (`OnEntryPointChosenAsync` in `Pages/Editor.razor` → `SetProjectMainFileAsync`), so both UIs stay in sync, then runs it. (3) With an entry point set, the menu is the unchanged 2-way radio; the Active-file row reads as current when none is set. **Build is unchanged** — still a per-file syntax check of the active tab. Unsaved/transient projects (`_projectId <= 0`) get an empty picker (the marker can't persist) and just run the active file. 3 new i18n keys (`RUNBAR_RUN_ENTRY_CHOOSE` / `RUNBAR_RUN_PICK_ENTRY_TIP` / `RUNBAR_RUN_NO_VHDL`) × 7 languages. No Interpreter/engine edits. Cache-bust `pages.css?v=56 → v=57` in all 3 hosts; `APP_VERSION v1.59.0 → v1.60.0`.
> - **2026-10-27 Schematic path colours + fused run-bar grouping + Grouped routing (v1.59.0)** — display/UI only; simulation core untouched; Web + Wasm Release builds green. (1) **Wire colours now key on the driving signal, not the gate kind.** `RegenerateColours` (`Components/SchematicViewer.razor`) previously gave one random hue per gate *kind*, so any region dominated by one kind (a carry chain, a bank of adders/muxes) drew every wire in a single colour — the user's "many sections, the paths all have the same colour". A new `_wireColours` map assigns each **driver** (the cell producing a net) its own hue spaced by the golden angle (137.5°); a net and all its fan-out branches keep the one driver hue (the tree still reads as one), but different signals are always distinct. `WireColour` prefers it, the export palette carries it via the already-present `SchematicColourPalette.Wires` channel, and `SchematicExporter` reads it first. Gate-body kind colouring is untouched. (2) **Run-bar grouping → "Option C: fused segments"** (user pick after an HTML mock-up). Build+Run(+caret)+Stop are one connected segment and Save+New a second: members overlap their 1.5 px borders into a single hairline seam and only each group's outer corners round (logical radius props, RTL-safe); the old thin divider is gone, the two segments split by the actions-row gap. The segment-end corner follows state (Run → caret → Stop) via a `run-bar__seg-end` hook, and at ≤640 px Run inherits the leading corner when Build folds into the burger. (3) **Grouped schematic routing** now runs through the obstacle-aware `OrthogonalRouter` (`groupAware:true, obstacleRouting:true, crossingSweeps:4`) like RTL/Nodes, so wires no longer cut through the labelled group boxes or components; `SetRenderMode` rebuilds Raw↔Grouped (their geometry differs) and the CLI `kmila synth` mirrors the per-mode dispatch. (4) **Estilo picker** converted from a native `<select>` (which the browser collapsed on every live-sim re-render) to the app's button+backdrop custom dropdown, so it no longer gets stuck mid-simulation. No Interpreter/engine edits. Verified live on the web host via Chrome MCP (fused toolbar, distinct Grouped wire colours, dropdown survives a running sim). Cache-bust `pages.css?v=55 → v=56` in all 3 hosts; `APP_VERSION v1.48.0 → v1.59.0`.
> - **2026-10-27 Mobile schematic-toolbar clipping fix (v1.58.0)** — display/UI only; simulation core untouched; Web + Wasm Release builds green. On phones (≤ 640.98 px) the **Schematic / Esquema** dock toolbar's action cluster (`.schematic-viewer__actions`) had **no mobile branch** — unlike its already-hardened siblings **Waveform** and **Flow** — so its non-wrapping `inline-flex` row overflowed and the viewer's `overflow:hidden` clipped **Zoom− / Reset / Fullscreen** off the right edge, leaving them unreachable (real-device audit, Xiaomi 13, ~411 px CSS width). Fix mirrors the waveform/flow treatment inside the `@media (max-width: 640.98px)` block in `Kmila.Shared/wwwroot/css/pages.css`: wrap the cluster (`flex-wrap: wrap; justify-content: flex-end`) and collapse the lone text label (**Export**) to icon-only, while **keeping the select-mode count badge** (`:not(.schematic-toolbar__count)`) and adding an `aria-label` to the Export button in `Components/SchematicViewer.razor` so its accessible name survives icon-only mode. Defensively added `flex-wrap` to the `runs` / `output` / `files` dock toolbars, which also lacked a mobile branch (`.sc-toolbar` already wrapped). Verified live on device: every Schematic action reachable, Waveform/Files unchanged, no regressions. Cache-bust `pages.css?v=54 → v=55` in all 3 hosts.
> - **2026-10-18 Data Sources (citations) + ESCOM asignatura grouping + multilingual re-sourcing (v1.51.0)** — additive; simulation core untouched. (1) **Data Sources / bibliography** — every lesson now cites its sources: a per-lesson **"Fuentes"** block (`Components/SourcesList.razor` + `.css`) at the foot of `LessonView` and a global **`/sources`** page (`Pages/Sources.razor`), backed by new `Models/Source.cs` + `Services/SourceCatalogService.cs` reading `wwwroot/Data/sources.json` (citation keys mirror the TT `references.bib`); a new **Fuentes** `NavMenu` entry. Books/standards link to **Google Books**, online sources to their canonical URL, and ESCOM-syllabus "preferred" reading is badged. DI registered in all three heads (`Kmila.Web`/`Kmila.Wasm`/`MauiProgram`) + a MAUI asset glob for `wwwroot/Data/**` in `Kmila.csproj`. (2) **Learn grouping toggle** — `Pages/Learn.razor` groups the 14 modules **By difficulty** (as before) or **By asignatura** — the 5 ESCOM ISC-2020 subjects (Matemáticas Discretas · Fundamentos de Diseño Digital · Diseño de Sistemas Digitales · Arquitectura de Computadoras · Sistemas en Chip) → *Unidad* sub-tracks, via new `Services/Curriculum.cs`; the level filter + per-card level chips hide in asignatura mode. New `LessonModule.Asignatura/Bimestre` + `Lesson.Sources` manifest keys. (3) **Content** — all 31 Learn lessons deep-extended, fact-verified, and cited against the ESCOM preferred bibliography, then re-translated across all 7 languages (Japanese in plain 常体). New `SOURCES_*` / `LEARN_GROUPBY_*` / `LEARN_ASIGNATURA_*` / `LEARN_BIMESTRE_LABEL` i18n keys in every dictionary. (4) **Docs (this batch)** — README (§3, §10.1 pages/components/services/models, file tree, `fig_5_3_c4_componentes` + `fig_5_13_1_app_learn_subsystem` diagrams), `Kmila.Wasm/README.md`, and the `Learn.razor` header comment synced; the rendered presentation PNGs still need regeneration from the updated mermaid.
> - **2026-10-11 Split-editor move semantics + empty-pane collapse (v1.48.0)** — display/UI only; simulation core untouched. Finalizes the two-pane **Split Editor** (`Pages/Editor.razor`, `Components/EditorTabStrip.razor`, `Models/EditorPaneState.cs`) and reverses the earlier shared-buffer design per user request. Three UX fixes: (1) **Splitting now MOVES** the focused pane's active file into the new pane instead of mirroring it — `ToggleSplitAsync` removes the active tab from pane A, re-points pane A to a surviving tab via `ActivateTabAsync`, and focuses pane B, so the file lands in the new pane **only** (no duplicate, no shared `TextModel`). (2) **Split toggle is disabled with <2 open files** (`disabled="@(!IsSplit && _pane.Tabs.Count < 2)"` + `.editor-split-toggle:disabled` dim in `pages.css`) — with one file there'd be nothing left to split off. (3) **Emptying a pane collapses the split** to a single full-width pane (reclaiming the dead half-width band): new `CollapseEmptyPaneAsync` removes a pane whose last tab was **closed** (`CloseTabAsync`) **or dragged out** (`HandleTabMoveAsync`), keeping the "pane 0 survives, index 1 removed" invariant that the markup `@key` + `.editor-pane { flex:1 1 0 }` rely on. Unsplit-merge now dedups by `File.Id`. Tab drag-and-drop is PointerEvents-based (`app.js kmilaSetupTabDrag` + `@onpointerup`), and `kmilaRelayoutMonacoSoon` force-relayouts Monaco with explicit dims after any pane-count change (a no-arg `layout()` reuses Monaco's stale cached size, leaving a white band). Also fixes a FilesCard **double-open** (row `<li>` + inner name/Open buttons both fired `OpenFileAsync` — added `@onclick:stopPropagation`). Verified live on the web host via Chrome MCP. Cache-bust `pages.css?v=50` + `app.js?v=20261011b` in all 3 hosts; `APP_VERSION v1.48.0`.
> - **2026-10-10 Editor-dock resize fix (v1.47.0)** — display/UI only; simulation core untouched. The bottom **EditorDock** grabber highlighted on hover but never resized the dock (collapse worked). Root cause was host-specific: on the **web/Blazor-Server** head every `pointermove` did a full SignalR round-trip (`OnGrabberMove`→`SetHeight`→`OnChange`→`PersistAsync`'s 3 `localStorage` writes + a re-render), flooding the circuit until the dock looked frozen; on the **MAUI macOS/iOS (WKWebView)** head the drag listened on `window` and relied on implicit pointer capture, which WKWebView withholds for trackpad/mouse (its pan recogniser fires `pointercancel`), so the drag never tracked. Fixed in `wwwroot/js/kmila-shared-head.js` (`kmilaDockDragStart`): the grabber now takes **explicit `setPointerCapture`** (passing `e.PointerId` from `EditorDock.razor`), listens for move/up/cancel/`lostpointercapture` **on the grabber** (window fallback), updates `--kmila-dock-height` **directly on the DOM** during the drag, and commits to C# **once** on pointer-up (persist + sync `DockState.Height`); JS clamp aligned to C#'s 200–1200. The previously silent `catch {}` around the interop now logs to the console. Cache-bust `kmila-shared-head.js?v=19` in all 3 hosts.
> - **2026-10-10 Flow-diagram polish (v1.46.0)** — display/UI only; simulation core untouched. The **Flujo (control-flow)** tab (`Components/FlowDiagramViewer.razor` + `Services/PlantUmlFlowEmitter.cs`) overhauled. (1) **Decision-tree rendering** — `if/elsif/else` and `case` now draw as chained diamonds via the "no" edge (`sí`/`no` labels), dropping the redundant `then`/`elsif`/`else`/`when #n` label boxes (the "3× if" bug). (2) **Real selector & `when` values** — case labels read from the AST (`CaseStructure.SelectorName`, `CaseWhenBranch.Choices`/`IsOthers`), fixing the `switch("?")` / `when #1` export placeholders. (3) **Zoom toolbar** (in/out/fit/reset) over the shared pan-zoom lib, attaching only on render-key change so toolbar clicks no longer reset the zoom. (4) **Large diagrams** — Mermaid config in all 3 hosts sets `flowchart.useMaxWidth:false`, `maxEdges:2000`, `maxTextSize:200000`; CSS lets the SVG render at natural size (pan-zoom handles navigation) so wide diagrams no longer clip. (5) **Reliable PNG/SVG export** — PNG now rasterises at a ladder of pixel ratios (crisp 2× first, stepping down) and keeps the first that yields bytes, working around `canvas.toBlob` returning null on large canvases (the misleading "diagram not ready" toast); SVG is always lossless. New i18n keys `FLOW_YES/NO/ZOOM_FIT/PNG_TOO_LARGE/PNG_FAILED` across all 7 dictionaries.
> - **2026-10-08 Schematic interactivity batch (v1.45.0)** — display/UI only; simulation core untouched; builds green on `net9.0` + `net9.0-maccatalyst`. (1) **Obstacle-aware wire routing** for the block styles (RTL/Nodos): new `Interpreter/Synthesis/Layout/OrthogonalRouter.cs` threads every wire through the empty column corridors and a feedback lane so no route crosses a block or overlaps a self-loop (`LayeredLayout.Layout(obstacleRouting:true)`); block positions unchanged. (2) **Unified selection highlighting** across all view modes — one signal-path trace (hide off-path in Naive/Synthesis, dim in Debug); fixed Synthesis-only bugs where pinned constant chips floated and fan-out wires dangled after the owning cell hid (`WireCssClasses`/`BypassWireCssClasses` now require both endpoint cells visible). (3) **Canvas annotations** — movable/resizable post-it notes (free colour, title, body) and pinned component-info cards (full snapshot incl. truth table), in canvas coordinates, persisted per-user per-design in `localStorage`, and rendered into the SVG/PNG export via the shared `Components/Schematic/AnnotationSkins.cs`; new `Models/Schematic/SchematicAnnotation.cs`; drag/resize in `app.js` (`kmilaAttachAnnotations`). The SVG no longer clips to its viewBox (`overflow: visible`) so cards stay visible at the diagram edges. (4) **Restored the multi-select export basket** (orphaned after an earlier refactor). (5) **Adaptive tooltips** — `KmilaTooltip` rewritten to a single body-portal bubble (`kmila-shared-head.js`) that escapes every ancestor stacking context and flips/clamps to the viewport, so tooltips never render hidden or off-screen. (6) **Debug live activity** — components glow when the simulation calls them and fade when idle, animated during a free run via a throttled JS DOM path (`ReplayState.OnLiveRunFrame` + `kmilaSchematicActivity`) with no Blazor re-render; a per-run toggle switches between **focus active path** (dim the rest) and **whole diagram**. New i18n keys across all 7 dictionaries. Also adds a build-stamp (sidebar version-chip shows build time + git commit; `BuildInfo.cs` + `KmilaBuildStamp` MSBuild target).
> - **2026-09-29 Welcome-tour overhaul (v1.30.0)** — additive, shared-UI only (simulation core untouched; `dotnet build Kmila.Web -f net9.0` green). The guided onboarding tour "sometimes showed, sometimes not, and wasn't in every view" — root-caused and fixed. (1) **Skip now dismisses only the current view's tour** (was: one Skip — or an accidental backdrop click — marked *every* tour seen forever, the main failure); added an explicit **"Don't show tours again"** opt-out (`kmila.tutorialsDisabled`). (2) **localStorage fallback** so a blocked store shows each tour once per session instead of never; **orphan-step auto-skip** when a step's target is absent (empty states / mid-hydration). (3) **One-time first-run welcome on any route** (prepended to the view's tour for deep-links). (4) **Full coverage** — new tours for Visual, lesson/concept/practice detail pages, Logs and Privacy; sub-routes resolve to their tour; fixed the Home topbar orphan step and the fragile `:nth-of-type(3)` Settings selector (→ `data-tour`). (5) **77 new i18n keys × 7 languages** (parity 1761 keys each); "Replay tours" also re-enables the opt-out; cache-bust `?v=4`. New manual `Documentacion/WELCOME_TOUR.md` (linked from `INDEX.md`). Files: `Kmila.Shared/wwwroot/js/kmila-tutorial.js`, `Services/TourCatalog.cs`, `Layout/MainLayout.razor`, `Pages/{Settings,LessonView,ConceptView,ConceptExerciseView,Logs,Privacy}.razor`, `wwwroot/Dictionaries/*.json`. See `Documentacion/CHANGELOG.md`.
> - **2026-09-23 Feature batch (v1.27.0)** — additive, simulation core untouched (equivalence + **172/172** unit tests green). (1) **Import-as-sample** + a user-sample store (imported `.kmila` bundles promoted to gallery entries) — `Models/UserSample.cs`, `Services/UserSampleService.cs`, `Modals/ImportModeModal.razor`; **bundle schema v2** now preserves `DirectoryPath` (subfolders survive export/import). (2) **Two built-in counter samples** (`contador_9`, `contador_9999`) with raw `.kviz` wiring + pre-loaded testbenches (`Pages/ProjectsView.Counters.cs`; `CLK_FREQ=50` sim-scaled). (3) **Workbench (VHDL testbench) stimulus mode** — a per-run alternative to the port-moment timeline, reusing the existing `SourceElaborator`/`HeadlessSimulator` path (`ProgramBuilder.RunTestbenchAsync` + `OnReport`, `PortsPanel` selector). (4) **Per-project GitHub source control** — a new **Source Control** dock tab (`Components/VersionControl/SourceControlPanel.razor`, `Services/VersionControl/*`, `Models/VersionControl/*`) using GitHub's Git Data API; link/create repo, status/diff, commit→push, pull-fast-forward, history, opt-in per-project auto-commit; scope configurable (`public_repo`/`repo`). (5) **Feedback links** — "Report to Kmila servers" (Settings + Logs) → `kmila.com.mx/bug-report`, and an occasional satisfaction prompt → `/satisfaction`; both are browser hand-offs (no telemetry). (6) **WASM demo sim notice** — an overlay while a simulation runs explains the single-thread freeze and points to the desktop app. (7) A **Website** button on Home → `https://kmila.com.mx`. See `Documentacion/CHANGELOG.md` + `STATUS.md §0`.
> - **2026-09-21 One-command build/install scripts** — `App/Kmila/build.sh` + `build.ps1` clone all 6 repos into a workspace, force `net9.0` (no MAUI workload), and build native (`dotnet publish`) or Docker; `App/Kmila/install.sh` installs the .NET 9 SDK (or Docker) on Linux and registers a `systemd` service on `:8080`. Container assets moved to `App/Kmila/deploy/`. Verified: native + docker builds on macOS, `install.sh` end-to-end on `ubuntu:24.04`. See §14 + `Documentacion/CHANGELOG.md`.
> - **2026-09-17 Docker web self-hosting** — `Dockerfile` + `docker-compose.yml` + `.dockerignore` at the repo root run `App/Kmila/Kmila.Web` (Blazor Server) in a container on any Docker host, no local .NET needed. Multi-stage `sdk:9.0`→`aspnet:9.0`, net9.0-only build (**no MAUI workload** — the transitive libs multi-target the MAUI heads, so the build forces `-p:TargetFrameworks=net9.0 -f net9.0`), non-root, SQLite + user assets persisted in a `kmila-data` volume at `/data`, healthcheck + `restart: unless-stopped`. Verified end-to-end (HTTP 200, DB in the volume, healthy, data intact across restart). See **§14** + `Documentacion/CHANGELOG.md`.
> - **2026-09-17 Logic-schematic redesign (display-only)** — group-aware **swimlane** layout (`LayeredLayout.cs`) + a pre-layout `SchematicSimplifier.SimplifyNetlist` (passthrough-buffer elision, constants as wire chips, `case` → single `ROM_LOOKUP`/N-way-`MUX` collapse) take the `Contador_9999` clean view from **104 → 34 cells** with **zero** overlapping group boxes; MUX trapezoid + ROM memory-block glyphs. Naive stays byte-for-byte literal and simulation output is unchanged (`Synthesizer` untouched). See `Documentacion/CHANGELOG.md`.
> - **2026-09-17 Mac Catalyst export fix** — schematic/report exports now land in a visible `~/Documents/Kmila/…` instead of the invisible per-app sandbox container: wired `Platforms/MacCatalyst/Entitlements.plist` into `Kmila.csproj` (`<CodesignEntitlements>`) + hardened `MauiFileExportService.ResolveDocumentsRoot()`. Confirmed the signed `.app` now embeds `app-sandbox=false`. See `Documentacion/CHANGELOG.md`.
> - **2026-08-11 Visual-sim background prevention + toolbar polish** — Visual simulations no longer keep ticking when hidden. New `SimMode { Signal, Visual }` enum + `RunningMode` property on `SimulationParameters`, new DI service `Kmila.Shared/Services/VisualRun/VisualRunRegistry.cs` (scoped Web / singleton MAUI), new `[Parameter] bool IsActiveTab` on `VisualPanel` that auto-pauses the coord on tab-switch and stops it on project-switch (with `_autoPausedByTabHide` guarding so a user Pause survives tab flips). `OnStopped` captures per-run pid + coord locals so a fast Stop→Run→new-project sequence can't have an old loop task clear the new run's state. NavMenu / ProjectsView inject the registry, distinguish visual runs via a "Visual" mode chip, and route their Pause/Resume/Stop buttons through `Registry.TryGet` when `Sim.RunningMode == SimMode.Visual`. Seven new dictionary keys (`SIM_MODE_VISUAL`). Phone-verified on device 2eec4397 via CDP: tab-switch pause (125→18→122 ticks/2s windows), manual-pause preservation (0 tick advance across hide/show), editor-unmount full stop, sidebar Stop terminates coord, mode chip renders. **Toolbar polish surfaced during verification**: Unicode emoji prefixes (`⏸`, `▶`, `●`) replaced with Bootstrap-icon components — see `memory/feedback_no_ui_emojis`. Global `html, body { overflow-x: hidden }` closes the "slide" issue where a diagonal pan-zoom gesture on the canvas made `document.body.scrollWidth` exceed viewport and let the browser pan the whole document sideways. Mobile toolbar CTA (`Ejecutar` / `Detener`) is now `position: sticky; inset-inline-start: 0` with a solid background so the primary action stays visible while trailing buttons scroll; `> span` labels hide via CSS on `≤640.98 px` (Wire/Save/Clear-changes retrofitted with icons; Save gets an `.is-dirty::after` pseudo-dot to preserve state feedback). See `Documentacion/CHANGELOG.md` + memories `project_visual_run_bg_prevent_2026-08-11`, `feedback_no_ui_emojis`, `project_maui_fast_deploy_trap_2026-08-11`.
> - **2026-07-20 Ring 5 A3-A7 unblocked + user-fn reactivity CLOSED** — Parked interpreter bug from 2026-07-05 closed. New `Interpreter/Vhdl/Models/DeferredUserFunction.cs` wrapper defers user-declared VHDL function calls to `Operation.Execute` / `ScheduledOperation.Execute` per fire, re-parsing arg expressions against live signal state. Four wiring sites: `Operation.cs::ParseUserDefinedFunctionCall`, `Operation.cs::Execute`, `ScheduledOperation.cs::Execute`, `ShuntingYard.cs` allowlist. Two SimulatorBench fences shipped: `139-lfsr-through-fn` (single-arg) + `140-multiarg-userfn` (two-arg — mirrors capstone `q_mul`/`q_div` shape). Ring 5's A3 (MUL) / A4 (DIV) / A5 (POW) / A6 (POW) / A7 (LN) cases previously flagged "USR-FN GAP" now compute live per clock. **SimulatorBench source 123/123 + --roundtrip 123/123**. See `Documentacion/CHANGELOG.md` + memory `project_user_fn_reactivity_gap`.
> - **2026-07-20 Block editor 1:1 audit + Phases 19/20/21/22/23/23a — SHIPPED, AUDIT COMPLETE** — Corpus **1218 → 36 raws (−97.0 %)**, byte-idem **226/226** (100 %), 133/133 xUnit, Playwright 10/10, SimulatorBench source + --roundtrip both **123/123** (full semantic parity). Silent-loss diagnostics now line-marked in Monaco under owner `"kmila-vhdl-emit"`. Toolbox palette categorized into 6 sections (Top-level/Declarations/Concurrent/Sequential/Expressions/Comments) via real `categoryToolbox`. New block families in schema: `component_decl` / `procedure_decl` / `function_decl` / `param` / `procedure_call` (Phase 19). Byte-idem 6-failure gap closed by `FindArchitectureBegin` walker + `SkipString` in scope walkers + `EntityRe` `\k<name>` backreference. `--roundtrip` gap closed by `NeedsParensForBinop` (mixed and/or preservation) + `JsonSerializerOptions.MaxDepth = 512` (33-arm case JSON depth crash). See `Documentacion/HANDOFF_block_editor_1to1_2026-07-19.md`.
> - **2026-07-19 KmilaTooltip widget-palette width follow-up (Phase 3.5b, v=31)** — Palette chips still didn't fill their column after v=30's `display: block` fix. Root cause was subtler: `<button>` elements have a quirk where `display: flex; width: auto` doesn't fill parent the way `<div>` does, so once the chip became a grandchild of `.visual-page__palette-group-body` (via my wrapper), the block wrapper stretched but the button inside stayed content-sized. Real fix: wrapper is now `display: contents` — the wrapper generates no box, so the button becomes a **direct** flex-item of the palette-group-body again and inherits `align-items: stretch` exactly as before wrapping. Follow-through: hover selectors switched to `:has(:hover)` / `:has(:focus-within)` (a display:contents wrapper has no box to hover), JS anchor uses `firstElementChild` instead of the wrapper (getBoundingClientRect on display:contents returns zeros). DOM structure and Playwright suite unchanged. `pages.css?v=30→v=31`, `kmila-shared-head.js?v=6→v=7`.
> - **2026-07-19 KmilaTooltip visual fixes (Phase 3.5)** — Two bugs closed the same session: (1) tooltip rendering behind cards (Save button on Visual editor was the reproducer) — root cause was `position: absolute` on the bubble getting trapped by both ancestor stacking contexts (canvas card owned one) and ancestor `overflow: hidden` (the toolbar's `overflow-x: auto` implicitly clips y too). (2) Widget palette chips shrinking to content width — root cause was wrapper `display: inline-flex` not stretching under the palette-column's `align-items: stretch`. Fix: bubble + arrow rewritten to `position: fixed` with viewport coordinates driven by CSS custom properties (`--kt-l/--kt-t/…`) that `kmila-shared-head.js` refreshes on every mouseover + focusin delegated at document; wrapper switched to `display: block`. z-index cranked to `2147483000` so tooltips always win over modals. RTL arrow-direction bug closed alongside. `pages.css?v=29→v=30`, `kmila-shared-head.js?v=5→v=6` in both host pages. Zero `.razor` changes — every one of the 180 wrapped buttons picks up the new behavior transparently.
> - **2026-07-19 Universal tooltips + hardcoded-text audit (Phase 1 + 2 + 3)** — Complete tooltip unification pass: (1) i18n audit routed ~20 residual hardcoded strings through Traductor with 17 new common/format keys × 7 languages. (2) Introduced `<KmilaTooltip>` — a new shared wrapper with CSS-only hover/focus reveal, RTL-aware placements, offscreen `role="tooltip"` sibling for a11y, and self-subscription to `Traductor.StaticOnLangChanged` so bubbles retranslate live. Phase 1 + 2 wrapped 60 gap-buttons across 19 files with 59 new behavioral `*_TIP` keys × 7 languages. **Phase 3 (this session)**: migrated every remaining pre-existing `title="@Traductor.T(...)"` on a button to `<KmilaTooltip>` — ~120 more wraps across 27 files (WaveformViewer · SchematicViewer · RunBar · FlowDiagramViewer · ExecutionPlayer · RunsPanel · FsmAnimator · GateAnimator · StepReplayPanel · BlockEditor · EditorTabStrip · EditorDock · OutputPanel · PortMomentInput · ConfigurationsPill · StatusBar · VisualPanel · WidgetPalette · NavMenu · ConfigurationModal · CreateFileModal · GitHubLoginModal · MarkdownModal · Editor · Logs · ProjectsView · Settings · FilesCard). Also removed the bespoke `.kmila-tip` + `data-tip=` custom-tooltip mechanism from VisualPanel's right-cluster view controls, so the toolbar now uses the unified KmilaTooltip everywhere. All 7 dictionaries: **1534 keys, perfect parity**. New Playwright suite `Tests/Playwright/tests/10-tooltips/kmila-tooltip.spec.ts` covers wrapper structure, language-flip retranslation, and the "no duplicate browser tooltip" invariant. Cache-busted `pages.css?v=29` in both host pages. See `CHANGELOG_universal_tooltips_2026-07-19.md`.
> - **2026-07-19 Visual editor + Editor i18n fix batch (session 2)** — 6 sub-fixes shipped in one pass. Widget palette now grouped into 4 collapsible categories (Inputs / LEDs / Displays / Actuators) with per-category state persisted to `localStorage`; canvas grows AND shrinks with hysteresis instead of grow-only, so far widgets stop locking on mobile; pan-clamp now takes a per-instance `minVisible` (Visual passes `24`, schematics/waveforms keep the default `80`); widget drag is scale-aware under CSS `transform: scale()` so it no longer drifts at non-1× zoom; props card gained a delete button beside its close × so widgets can be removed without hunting for the toolbar trash; `Editor.razor` now subscribes to `Traductor.StaticOnLangChanged`, fixing the 4 view tabs (Code / Blocks / Step replay / Visual) plus ~15 sibling labels that were frozen at the initial language. Cache-busted `pages.css?v=28` + `app.js?v=20260719a` in both host pages.
> - `CHANGELOG_waveform_overhaul_2026-05-22.md` — backlog #8 / #9 / #10 closed: per-signal hide via row-click, hover time cursor, pan-zoom detached from waveform (Schematic + Flow keep it), fit-to-width Reset, zoom range extended to `[200, 2 400 000] px`, the "triple scrollbar" UX issue resolved.
> - `CHANGELOG_v1.19.md` — nested IEEE calls (`to_integer(unsigned(addr))`) now flow end-to-end through parser → synth → runtime (#29).
> - `CHANGELOG_concepts_module_2026-05-17.md` — `/concepts` end-to-end (lessons + block-based exercises + ExecutionPlayer) and the Editor's Replay dock tab. **Note (2026-05-28):** Blockly was replaced by our own `kmila-blocks.js` DOM engine (backlog #17); references to Blockly in older sections describe the pre-migration state.

## 1. Overview

Kmila-9s is a multiplatform desktop application, running in a local environment, aimed at debugging VHDL (VHSIC Hardware Description Language) code. Its objective is to facilitate the analysis of programs through simulation and interactive visualization of digital signals, clock cycles, and port states. 

The project aims to support the academic learning of digital design for FPGAs (Field Programmable Gate Arrays), offering a free and open-source tool that strengthens educational practices and allows for a practical understanding of the logic of digital systems without requiring physical hardware.

## 2. The Problem

The teaching of digital systems design and its implementation on FPGAs faces significant barriers:

*   **Economic:** The cost of physical hardware (FPGA boards can cost hundreds of dollars) is a significant financial obstacle for students and institutions.
*   **Pedagogical:** Existing free tools often have a fragmented and unintuitive workflow. For example, GHDL is a powerful command-line simulator but requires integration with GTKWave for signal visualization, which is not ideal for beginners.
*   **Proprietary Limitations:** Commercial tools like ModelSim are robust but have restrictive educational licenses. Free versions of professional environments like Quartus Prime (Intel) and Vivado (AMD/Xilinx) have significant technical limitations.

## 3. Our Solution

Kmila-9s is a free, open-source, multiplatform academic platform focused on the logical and functional debugging of VHDL. Unlike traditional simulators, it offers an integrated experience with an intuitive graphical interface and real-time debugging, all without the need for physical hardware.

### Key Features

*   **Dynamic Variable Visualization:** Observe the states of signals, ports, and internal variables at any time in the editor's timeline (waves) and, for one signal, in the inspector or the signal card (value at the cursor, type, the processes that read it).
*   **Visual Runtime Mode (canvas-driven interactive sim):** A fourth editor view alongside **Code · Blocks · Circuit (Advanced)**. Drop LEDs, Buttons, Switches, LED arrays, Steppers, and 7-segment displays onto a virtual breadboard and wire each pin to a design port (with optional bit-slice syntax like `count[3]` or `bus[7:4]`). Hit Run — the canvas runs infinite-time alongside the simulator, with the shared transport (Pause/Continue, step, scrub over the frame ring), speed, custom ms/tick override and tick breakpoints; the widget's wiring and settings live in the Visual inspector. Optional contact-bounce simulation on Buttons + wire-visualization overlay. Designs persist as a `.kviz` JSON sidecar next to the `.vhd`. See `Documentacion/VISUAL_MODE.md` for the widget contract + `HANDOFF_visual_runtime_2026-06-24.md` for design history.
*   **VHDL IDE with Monaco intelligence:** Hover for rich documentation on keywords/types/IEEE functions, Ctrl+click to jump to signal / port / entity declarations in the current file, Shift+F12 for references, auto-complete covering the full VHDL keyword set + user declarations + ten ready-to-insert snippets (entity, clocked process, counter, shift register…). Minimap with smart auto-hide on narrow viewports. All keyword docs translate with the UI language.
*   **Single-surface workbench («B · Estudio», UI1):** One bar (views, simulation chip, Simulate F5, the ⋯ menu), the design tree at the start, the canvas with four views (Code · Blocks · Circuit in Advanced · Visual), the inspector at the end (Advanced) and the timeline underneath (waves; in Advanced also problems, output, saved runs and the step-by-step transport). **Simple** keeps what a student needs; **Advanced** shows the whole studio. Side panels become drawers on small screens.
*   **Workbench testbench mode (VHDL stimulus):** The inspector's Stimuli section (Advanced) offers a per-run choice of stimulus source — the classic **port-moment timeline** (auto-clock + per-port value events) or a **VHDL testbench**. Testbench mode picks a `*_tb.vhd` file, elaborates it over the design (reusing the interpreter's `SourceElaborator`/headless path), drives the design from the testbench's own clock/reset, and surfaces `report` output in the timeline's Output tab. Both modes coexist; the selection persists per project.
*   **Per-project source control (GitHub-backed):** The **Version control** drawer (editor ⋯ menu) links each project to a GitHub repository and provides a VSCode-like flow — changes list (added/modified/deleted vs. a local snapshot), per-file unified diffs, commit → push, pull (fast-forward), history, and an opt-in per-project auto-commit-on-save. Built as our own version-control logic in pure C# over GitHub's Git Data API (no native git / no external libs); the token stays inside `GitHubAuth`. Requested OAuth scope is configurable (`public_repo` → `repo` for private repos) from Settings. Works on the MAUI and Blazor-Server heads; hidden in the WASM demo (GitHub is CORS-blocked there).
*   **Circuit view (Advanced):** Renders the synthesised netlist of the selected entity (`SchematicViewer.razor`, backed by `Interpreter.Synthesis.Synthesizer` and the `LayeredLayout` placement pass) or its control flow (`FlowDiagramViewer.razor`). Lets students cross-reference behavioural VHDL against its inferred structural form.
*   **Saved runs:** The timeline's runs picker (Advanced) lists past simulation runs persisted via `SimulationSnapshotStore`, so students can reopen or compare results between code edits without re-running every time.
*   **Lesson mode:** Two pages — `Learn.razor` (catalog) and `LessonView.razor` (per-lesson reader) — render the bundled lessons sourced from `LessonCatalog`, with progress saved by `LessonProgressStore`. The catalog has a **grouping toggle** — "By difficulty" (Beginner → Expert tracks) or **"By asignatura"** (the ESCOM ISC-2020 subjects — Matemáticas Discretas · Fundamentos de Diseño Digital · Diseño de Sistemas Digitales · Arquitectura de Computadoras · Sistemas en Chip — each split into *Unidad* sub-tracks via the `Curriculum` service); the difficulty filter + level chips hide in asignatura mode.
*   **Data Sources (citations / bibliography):** Every lesson cites where its content comes from. A per-lesson **"Fuentes"** block (`SourcesList` component) at the foot of `LessonView` lists that lesson's sources, and a global **`/sources`** page (`Sources.razor`) renders the whole app bibliography (the in-app analogue of the thesis's *Referencias*). Sources live in `wwwroot/Data/sources.json` and are resolved by `SourceCatalogService`; lessons reference them by citation key (`Lesson.Sources`, mirroring `\cite{}`). Books/standards link to **Google Books**, online sources to their canonical URL, and ESCOM-syllabus "preferred" reading is badged. Reachable from the **Fuentes** sidebar entry.
*   **Concepts track:** An interactive concepts curriculum (`Concepts.razor` catalog, `ConceptView.razor` reader, `ConceptExerciseView.razor` block-exercise runner) sourced from `ConceptCatalog` and the `wwwroot/Concepts/` bundle (7-language content + block exercises), with progress in `ConceptProgressStore`. Lessons embed interactive **anatomy figures** (`wwwroot/anatomia/`, iframes) that follow the lesson's `ExecutionPlayer` step by step. Block exercises run through an **interpreter** (`wwwroot/js/kmila-exec-sim.js`): any arrangement of blocks executes in the exercise's world and is replayed in the `ExecutionPlayer` with a verdict, 0–3 stars, progressive hints and the generated VHDL beside the blocks.
*   **Practice mode (auto-graded exercises):** `Practice.razor` (catalog) + `PracticeView.razor` (workspace) present exercises in three modalities — **m1 from-zero**, **m2 fix-a-bug**, **m3 fill-a-gap** — sourced from `PracticeCatalog` and the `wwwroot/Practice/` bundle. The in-process grader (`Services/Practice/PracticeEvaluator`) builds the candidate VHDL, runs it against reference test cases, and returns a verdict (BuildError > RuntimeError > WrongAnswer > Solved); attempts persist through `PracticeAttemptStore` and a whole session can be exported (`PracticeSessionExportService`). Note the sibling `PracticeValidator` tool is a *separate* offline authoring/validation utility — the shipping grader is in-process.
*   **Block Editor with VHDL round-trip:** `BlockEditor.razor` (backed by the in-house `wwwroot/js/kmila-blocks.js` DOM engine, not Blockly) offers a Blocks view-tab in the editor. `VhdlBlockBuilder` parses VHDL → blocks and `VhdlBlockEmitter` emits blocks → VHDL, so students can move between text and blocks losslessly.
*   **Step-by-step replay & runs:** After each run, `ReplayBuilder` converts `WaveformData` into an `ExecutionTimeline`; the timeline's transport (`ReplayTransport`) steps through it while the code (executing line), the schematic and the waveform cursor follow. `RunsPanel.razor` lists past runs saved by `SimulationSnapshotStore` for reopen / compare / replay.
*   **Schematic, Flow & Waveform viewers + exporters:** `SchematicViewer.razor` (synthesised netlist, via `Interpreter.Synthesis`), `FlowDiagramViewer.razor` (control-flow, via `PlantUmlFlowEmitter`), and `WaveformViewer.razor`, each with matching exporters — `SchematicExporter`, `WaveformExporter` — surfaced through `ExportSchematicModal` / `ExportWaveformModal`. `FsmAnimator` / `GateAnimator` animate FSM and gate-level behaviour.
*   **Local headless-simulation API (`/api/v1`) + Swagger:** A local HTTP surface (`Services/Api/`, endpoints `/health`, `/projects`, `/projects/{id}/files`, `/simulate`) lets external tooling drive builds + simulations without the UI. On Web it's mapped in `Kmila.Web/Program.cs` (Minimal API + .NET 10 `AddOpenApi`); on MAUI native heads it's served by an in-process `System.Net.HttpListener` host (`Kmila/Services/EmbeddedApiHost.cs`) sharing the same handler bodies (`SimulationApiHandlers.cs`). A vendored Swagger UI lives under `wwwroot/api-docs/` reading the committed `wwwroot/openapi/v1.json`; `/api-docs` redirects to it.
*   **FPGA Resource Validation:** Pick a target device from the simulation chip (Simple), the inspector (Advanced) or Settings (`FpgaPicker`, searchable across 34 devices — AMD/Xilinx Spartan-6 and Artix-7, Intel/Altera Cyclone IV E, and Lattice iCE40 HX / iCE40 UltraPlus / ECP5; full JSON catalogue under `App/Kmila/Kmila.Shared/wwwroot/Devices/`, each with its `fabric` block). The design tree's foot (Advanced) shows how much of the device the built top uses.
*   **Configurations on the fly:** Save / load named simulation setups (FPGA + time + port moments) from the inspector's Simulation section (Advanced) — round-trip through SQLite, no file management needed.
*   **Examples gallery + your own samples:** «Open an example» on Inicio and Proyectos opens a drawer of pre-wired built-ins — **Demo Board** (every visual widget at once), **Contador 0–9** and **Contador 0–9999** (real counters with clock dividers + 7-seg multiplexing, raw `.kviz` pin wiring, each shipping a ready testbench), **Counter Clock** (00 → 99), **Traffic Light FSM**, **8-bit Shift Register**, and more. One click creates the project + drops you onto the Visual tab already wired. You can also **import a project as a sample**: importing a `.kmila` bundle offers "raw import" vs. "save as sample" (title/icon/description), and saved user samples appear in the same gallery (stored in the `UserSample` table).
*   **Feedback links (no telemetry):** A "Report to Kmila servers" button (Settings + per-error rows in Logs) opens the website bug-report form (`kmila.com.mx/bug-report`) pre-filled with diagnostics, and an occasional satisfaction prompt links to `/satisfaction`. Both are browser hand-offs — the app never POSTs anything itself, preserving the offline stance (the existing GitHub-issue path stays too).
*   **In-app Logs viewer:** Every `ILogger<T>` write in the app lands in the `/logs` page with filtering, auto-scroll, pause, and level gating. Useful on mobile / MAUI where there's no console to watch.
*   **Hints that teach in place (onboarding):** Inicio teaches three first steps, empty states say what is missing and what to do, and short hints (`KHint`) sit where they matter (Learn, a lesson, Práctica, a concept exercise, the editor's shortcuts on touch). A dismissed hint stays dismissed on that device; **Settings › Hints › Show again** brings them back. The route tours (`TourCatalog`, `kmila-tutorial.js`) were retired in UI1.
*   **Cross-Platform:** Built with .NET 10 and MAUI. Installs on **Windows, macOS, Android, iOS, and iPadOS**. A Blazor Server web version covers **Linux**.
*   **Multilingual Support:** Full i18n across 7 languages — English, Spanish, French, German, Chinese, Japanese, Arabic (with RTL flipping of layouts, borders and chevrons). VHDL keyword docs translate too (EN + ES currently full; FR / DE / CH / JP / AR fall back to English until translated). Preferences persist via SQLite + `localStorage`.
*   **Standalone and Offline:** The application runs locally without requiring a web service or internet connection.
*   **"Pre-Laboratory" Function:** Students can do preparatory work ahead of physical lab sessions.
*   **Accessibility:** Practice and study from any computer or mobile device. Per-datatype validation on port inputs (`std_logic_vector(7 downto 0)` enforces exactly 8 bits from the 9-value IEEE set) stops invalid stimulus from reaching the simulation.
*   **Rapid Prototyping:** Validate ideas in minutes that would take a traditional flow hours.

## 4. Technology Stack

### Core Technologies
- **Framework**: .NET 10 (C#)
- **UI Frameworks**: 
  - .NET MAUI (Desktop/Mobile)
  - Blazor (Web)
  - BlazorBootstrap Components
- **Code Editor**: Monaco Editor
- **Database**: SQLite with SQLite-net-pcl
- **Version Control**: GitHub

### External Dependencies

The compile-time `ProjectReference`s in `Kmila.Shared/Kmila.Shared.csproj` are **Debugger**, **Interpreter**, and **LibraryCompiler**. **Parser** and **TimeMachine** come in transitively (Debugger → Parser; Interpreter → TimeMachine). **Interpreter.Synthesis** — the schematic / netlist synthesis backend — ships inside the Interpreter project and is used directly by the schematic viewer + exporter.

- **VHDL Parser**: `Parser` (custom tokenizer + Entity/Architecture/Package parsers); reached via Debugger and LibraryCompiler
- **VHDL Debugger**: `Debugger` — structural façade + lint layer over the Parser
- **VHDL Interpreter**: `Interpreter` module (`DeltaCycleEngine` + schedulers + `SignalHistory`) with `ProgressReporter` for real-time build status updates
- **Netlist Synthesis**: `Interpreter.Synthesis` — synthesizes a structural `Netlist` from behavioural VHDL; drives `SchematicViewer`, `SchematicExporter`, and the gate/FSM animators
- **Library Compiler**: `LibraryCompiler` — resolves + compiles IEEE and user VHDL libraries with a hash-keyed cache (`LibraryCompilerFactory` wires it into the app)
- **Simulation Timer**: `TimeMachine` (`Timer`) — step-by-step interactive playback path; comes transitively via Interpreter
- **UI Components**: BlazorBootstrap Grid, Modal, Button, Icon, Progress, Spinner, Alert components; Monaco (`BlazorMonaco`); Markdown (`Markdig`); persistence (`sqlite-net-pcl`)

## 5. Project Goals

The main objective is to develop an academic platform for the interactive debugging of VHDL code in a local environment, allowing students to simulate and debug digital designs without depending on physical hardware or expensive licenses.

The scope includes:
*   Implementation of a local service capable of running VHDL simulations.
*   Integration of a unified graphical interface for interactive debugging.
*   Validation of the tool as a pedagogical support in subjects related to digital design and reconfigurable systems.

## 6. Technical Documentation

The Kmila-9s simulation engine is composed of several core modules that work together to parse, interpret, and debug VHDL code.

### 6.1 Core Modules

#### a. VHDL Parser Module
*   **What it does:** This module reads raw VHDL source code (.vhdl files) and transforms it into a structured, in-memory representation (an Abstract Syntax Tree or AST). It performs lexical and syntactic analysis to understand the code's structure, including its entities, architectures, signals, and processes.
*   **Why it's required:** The simulation engine cannot work with raw text. The parser provides the foundational, validated structure of the code that the other modules need to understand and execute the design's logic.

**Core Responsibilities:**
*   Lexical Analysis: Breaking down the raw VHDL code into a stream of individual tokens
*   Syntactic Analysis: Validating the sequence of tokens against the VHDL grammar rules
*   Abstract Syntax Tree (AST) Generation: Building a tree-like structure of C# objects
*   Scope Management: Tracking all declared identifiers and their valid scopes

#### b. VHDL Interpreter Module
*   **What it does:** This module acts as the execution engine. It takes the structured data from the Parser and simulates the VHDL code's behavior over time. It processes sequential statements, evaluates expressions, and updates the state of signals and variables to mimic the functionality of the described digital circuit.
*   **Why it's required:** This is the core of the simulation. It brings the static, parsed code to life by executing the logic described, mimicking how a real digital circuit would behave.

**Core Responsibilities:**
*   Expression Evaluation: Calculating the results of operations using the Shunting-yard algorithm
*   Statement Execution: Processing sequential statements within VHDL processes
*   Control Flow Management: Implementing conditional execution logic
*   State Simulation: Managing the state of all declared signals, variables, and ports
*   Event Handling: Simulating how changes in signals trigger different processes

#### c. Debugger Module
*   **What it does:** This module acts as the central orchestrator. It integrates the Parser and Interpreter modules to create a cohesive simulation environment. It is responsible for managing the overall process, from loading VHDL files to controlling the simulation flow and providing the hooks for interactive debugging features like state inspection.
*   **Why it's required:** It ties all the components together into a single, user-facing application. It provides the main entry point and control logic for a user to load, run, and debug their VHDL code.

#### d. TimeMachine Module
*   **What it does:** This module is responsible for capturing and managing the state of the simulation at different points in time. It saves the values of all signals and variables at each simulation step or clock cycle.
*   **Why it's required:** The TimeMachine is the key to powerful, interactive debugging. By storing the simulation's history, it enables features like stepping backward through the code, inspecting past states to see how a value changed, and understanding the cause-and-effect flow of the digital logic.

#### e. Temporal Input Manager Module
*   **What it does:** This module manages time-based input values for VHDL ports during simulation. It allows users to define different input values at specific time points, creating dynamic test scenarios.
*   **Why it's required:** Real digital circuits respond to changing inputs over time. This module enables comprehensive testing by allowing users to simulate realistic input sequences and verify timing-dependent behavior.

**Key Features:**
*   Define multiple input moments for each port with specific time/value pairs
*   Support for different time scales (nanoseconds to hours)
*   Automatic clock signal generation for system clocks
*   Conflict resolution for overlapping time moments
*   Integration with TimeMachine for synchronized playback

#### f. JSON File Reader Module
*   **What it does:** This module is responsible for reading and parsing JSON files that contain FPGA device specifications. It deserializes the JSON data into `FPGA` objects, making device information available to the application.
*   **Why it's required:** To provide the application with a list of available FPGA devices for simulation, allowing users to select a target device and use its specifications in their projects.

### 6.2 High-Level Data Flow

```mermaid
graph TD
    A["VHDL Files (.vhdl)"] --> B["Debugger.Repositories.Parser"];
    B -->|Identifies entities & architectures| C{"Interpreter Models (Entity, Architecture)"};
    C --> D["Interpreter Engine"];
    E["JSON Files (FPGA Specs)"] --> F["JSON File Reader"];
    F --> |Provides FPGA data| C;

    style B fill:#ccf,stroke:#333,stroke-width:2px
    style D fill:#bbf,stroke:#333,stroke-width:2px
    style F fill:#cfc,stroke:#333,stroke-width:2px
```

## 7. System Architecture

### 7.1 Platform-Specific Architecture

#### Multiplatform Deployment Strategy

```mermaid
graph TB
    subgraph "Shared Core (.NET 10)"
        SharedLib["Kmila.Shared<br/>- Business Logic<br/>- VHDL Parser<br/>- Interpreter<br/>- TimeMachine"]
    end

    subgraph "Platform Targets"
        MAUI["MAUI App<br/>(Windows/macOS/iOS/Android)"]
        Blazor["Blazor Server/WASM<br/>(Linux/Web)"]
    end

    subgraph "Platform-Specific Features"
        WinFS["Windows<br/>- File System Access<br/>- Native Dialogs"]
        MacFS["macOS<br/>- File System Access<br/>- Native Dialogs"]
        MobileStorage["iOS/Android<br/>- Secure Storage<br/>- Document Picker"]
        WebStorage["Web/Linux<br/>- IndexedDB<br/>- File API"]
    end

    SharedLib --> MAUI
    SharedLib --> Blazor
    
    MAUI --> WinFS
    MAUI --> MacFS
    MAUI --> MobileStorage
    
    Blazor --> WebStorage
```

### 7.2 Component Architecture

```mermaid
graph TD
    subgraph "User Interface (MAUI/Blazor)"
        UI_Editor["Code Editor (Monaco)"]
        UI_Viz["Simulation Visualizer"]
        UI_Controls["UI Controls (Buttons, Menus)"]
    end

    subgraph "Core Logic"
        Debugger["Debugger Module"]
        Parser["Parser Module"]
        Interpreter["Interpreter Module"]
        TimeMachine["TimeMachine Module"]
        JSONFileReader["JSON File Reader"]
    end

    subgraph "Data Layer"
        DB["SQLite Database"]
        FS["File System"]
        JSONFiles["JSON Files (FPGA Specs)"]
    end

    UI_Controls --> Debugger
    UI_Editor --> Parser
    Debugger --> Parser
    Debugger --> Interpreter
    Debugger --> TimeMachine
    Interpreter --> TimeMachine
    Parser --> Interpreter
    JSONFileReader --> JSONFiles

    Debugger -- "Reads/Writes Project Info" --> DB
    Parser -- "Reads VHDL Files" --> FS
```

### 7.3 HDL front-end (`Kmila.Frontend`, v3.0.2+)

Every design load — editor build, Workbench testbench, Visual run, `/api/v1`,
CLI (`sim`/`check`/`synth`/`flow`/`fit`), practice grading and the tests — goes
through one language-neutral front-end. It replaced ~9 hand-copied
"scan → elaborate → parse → pick top" pipelines that had drifted apart.

| Type | Responsibility |
|---|---|
| `HdlLanguage` / `HdlLanguages` | Registry of supported languages (id, extensions, comment prefix, Monaco id, identifier case rule). The **only** place that answers "is this an HDL source / which language". VHDL is the only registered language today. |
| `IHdlFrontend` / `HdlFrontendBase` | Shared workflow: one `DesignLoad` per load (opaque since v3.3.0: the language's registries — VHDL's `DesignContext` — and its scan notices; loads run concurrently, v3.2.7 C7); a parse is read through `DesignUnit` (`Units`, `TopUnit`, `PickTop(units)`, `DesignUnit.Design`) and the libraries travel as `PreparedLibraries` (v3.3.0 B), source discovery, parse-target and top-entity selection, elaboration fallback, per-file analysis. `Flatten(design, top)` flattens in the design's own load (v3.2.7); `DesignResult.CheckErrors` is what a check rejects (v3.2.7 M6). A language implements only `ScanCore`, `ParseCore`, `ParseValue` and `ResolvePort` (its literal and port-path syntax, v3.2.5/v3.2.6) and the optional `ElaborateSource` / `PrepareLibrariesAsync` / `DeclaredLibraryUnits` / `LibraryUnitText`. |
| `VhdlFrontend`, `VhdlLibraryPreparer` | VHDL over the existing engine (`Debugger.Repositories.Parser.FromSource`, `SourceElaborator`, `library`/`use` resolution through `LibraryCompiler`). |
| `Frontends` | Resolves the front-end for a language, a path, or a set of sources (mixed languages → `NotSupportedException`, HTTP 422). A façade over the immutable `HdlRegistry.Default` (v3.2.7 C7; a test builds its own with the internal `HdlRegistry.Default.With(language, frontend)`). |
| `HdlVariants<T>` | Per-language variants of one content item (practice exercise, template file set, lesson sample), resolved against the registry; `Preferred` = first supported language with a variant, `MissingFrom` = what a new language still lacks. |

Rules: designs are parsed **in memory** (no temp files, nothing written into the
user's project); every load starts from clean, scanned registries; UI file
presentation comes from `Services/FileTypes` (one extension → icon / variant /
Monaco table); bundled content (Practice, Templates, Learn) is
`ContentSchema` v2 — one variant per HDL language, keyed by language id — and
loaders reject other versions. Adding a language = register an `HdlLanguage` + implement an
`HdlFrontendBase` (+ the content variants below). Plan and status: `Documentacion/handoffs/HANDOFF_multi_hdl_2026-11-15.md`.

Since v3.3.2 a load never drops what it could not elaborate in silence: `DesignResult.IsElaborationNotice` marks the notices
`ELAB-FALLBACK` (the elaboration failed and the design runs without it), `ELAB-INSTANCE-LEFT` (an instance left unflattened)
and `GHDL-UNBOUND` (a component no loaded unit declares, as GHDL's `-Wbinding`); `HeadlessSimulator` and `kmila check` show
them. An inferred entry that names no unit elaborates the top `PickTop` chooses, with `ENTRY-NOT-FOUND` naming it when there
are several files. Identifiers compare with the language's rule (`HdlLanguage.Names`, an `IrNames`; G45), and the CLI's
`CheckService`/`SynthService`/`FitService` return data that `Kmila.Mcp` reuses (engine queue M13).

### 7.4 Test kit (`Kmila.TestKit`, v3.0.7+)

Not referenced by any app head; used by `SimulatorBench`, `PracticeValidator` and
`Tests/Unit/Kmila.Shared.Tests`. Multi-variant cases (`Cases/`: `CaseSpec`,
`CaseVariant`, `CaseLoader`, `VariantVerdict` — a missing variant fails —,
`KnownGaps` ratchet, `CaseSimulation`), reference simulators per language
(`ReferenceSimulators` → `GhdlReferenceSimulator`), Kmila runners
(`InProcessKmilaRunner` over `HeadlessSimulator`, `HttpKmilaRunner`), the practice
oracle (`IHarnessGenerator` → `VhdlHarnessGenerator`, `PracticeOracle`),
`GoldenHashes`. The one VCD reader and
comparer (`VcdReader`, `VcdDocument`, `WaveformComparer`) live in
`Kmila.Shared/Services/Vcd` because the CLI uses them too. A new HDL registers its
reference simulator and harness generator; no `if (language == …)` anywhere.

## 8. Application Diagrams

### 8.1 Use Case Diagram

```mermaid
graph TB
    Student([Student])
    
    UC1[Manage Projects]
    UC2[Manage VHDL Files]
    UC3[Write VHDL Code]
    UC4[Configure Simulation]
    UC5[Run Simulation]
    UC6[Debug Interactively]
    UC7[Visualize Waveforms]
    
    Student --> UC1
    Student --> UC2
    Student --> UC3
    Student --> UC4
    Student --> UC5
    Student --> UC6
    Student --> UC7
    
    UC6 -.extends.-> UC5
    UC7 -.extends.-> UC5
```

### 8.2 Context Diagram

```mermaid
graph TD
    User((User))
    FS[["File System"]]
    OS[["Operating System"]]

    subgraph "Kmila-9s System"
        System["Kmila-9s Core"]
    end

    User -->|"Writes & Debugs VHDL via GUI"| System
    System -->|"Displays Simulation Results & UI"| User
    System <-->|"Reads VHDL Files & Writes Project Data"| FS
    System -->|"Runs On"| OS
    OS -->|"Provides System Resources"| System
```

### 8.3 Deployment Diagram

```mermaid
graph TD
    subgraph "Windows/macOS Desktop"
        A["Kmila-9s Native App (.NET MAUI)"]
    end

    subgraph "Linux Desktop"
        B["Web Browser"] --> C{"Kmila-9s Web App (ASP.NET Blazor)"}
    end

    subgraph "Android/iOS Device"
        D["Kmila-9s Native App (.NET MAUI)"]
    end

    subgraph "Application Components (within each deployment)"
        direction LR
        UI["UI Layer"]
        Core["Core Logic (Parser, Interpreter, etc.)"]
        DB["SQLite Database"]
        UI -- interacts with --> Core
        Core -- uses --> DB
    end

    A --> Core
    C --> Core
    D --> Core
```

### 8.4 Base app diagram

> **Note:** This diagram is CodeViz-generated. Node labels were originally stamped with the
> absolute path of the machine that generated them (`…`); they
> have been normalized to **repo-relative paths** so they are portable across checkouts.

```mermaid
graph TD

    user["Student/User<br>[External]"]
    file_system["File System<br>[External]"]
    operating_system["Operating System<br>[External]"]
    monaco_editor["Monaco Editor<br>/https://microsoft.github.io/monaco-editor/"]
    sqlite_db["SQLite Database<br>/https://www.sqlite.org/"]
    blazor_bootstrap["BlazorBootstrap Components<br>/https://blazorbootstrap.com/"]
    subgraph kmila_system_boundary["Kmila-9s System<br>App/Kmila"]
        subgraph kmila_maui_app["Kmila (MAUI App)<br>App/Kmila/Kmila"]
            maui_main_page["MainPage<br>App/Kmila/Kmila/MainPage.xaml.cs"]
            maui_form_factor_service["FormFactor Service<br>App/Kmila/Kmila/Services/FormFactor.cs"]
            %% Edges at this level (grouped by source)
            maui_main_page["MainPage<br>App/Kmila/Kmila/MainPage.xaml.cs"] -->|"Uses"| maui_form_factor_service["FormFactor Service<br>App/Kmila/Kmila/Services/FormFactor.cs"]
        end
        subgraph kmila_web_app["Kmila.Web (Blazor App)<br>App/Kmila/Kmila.Web"]
            web_app_root["App.razor<br>App/Kmila/Kmila.Web/Components/App.razor"]
            web_form_factor_service["FormFactor Service<br>App/Kmila/Kmila.Web/Services/FormFactor.cs"]
            %% Edges at this level (grouped by source)
            web_app_root["App.razor<br>App/Kmila/Kmila.Web/Components/App.razor"] -->|"Uses"| web_form_factor_service["FormFactor Service<br>App/Kmila/Kmila.Web/Services/FormFactor.cs"]
        end
        subgraph kmila_shared_lib["Kmila.Shared (Shared Core)<br>App/Kmila/Kmila.Shared"]
            vhdl_parser["VHDL Parser Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            vhdl_interpreter["VHDL Interpreter Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            debugger_module["Debugger Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            time_machine_module["TimeMachine Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            temporal_input_manager["Temporal Input Manager Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            program_builder_service["ProgramBuilder Service<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            projects_repo["Projects Repository<br>App/Kmila/Kmila.Shared/Repositories/Projects.cs"]
            project_files_repo["ProjectFiles Repository<br>App/Kmila/Kmila.Shared/Repositories/ProjectFiles.cs"]
            application_db_context["ApplicationDbContext<br>App/Kmila/Kmila.Shared/Data/ApplicationDbContext.cs"]
            models["Data Models<br>App/Kmila/Kmila.Shared/Models"]
            editor_page["Editor Page<br>App/Kmila/Kmila.Shared/Pages/Editor.razor"]
            projects_view_page["Projects View Page<br>App/Kmila/Kmila.Shared/Pages/ProjectsView.razor"]
            home_page["Home Page<br>App/Kmila/Kmila.Shared/Pages/Home.razor"]
            create_file_modal["Create File Modal<br>App/Kmila/Kmila.Shared/Modals/CreateFileModal.razor"]
            new_project_gallery["New Project Gallery<br>App/Kmila/Kmila.Shared/Components/NewProjectGallery.razor"]
            app_rail["AppRail<br>App/Kmila/Kmila.Shared/Layout/AppRail.razor"]
            app_shell["AppShell<br>App/Kmila/Kmila.Shared/Layout/AppShell.razor"]
            %% Edges at this level (grouped by source)
            editor_page["Editor Page<br>App/Kmila/Kmila.Shared/Pages/Editor.razor"] -->|"Uses"| program_builder_service["ProgramBuilder Service<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            editor_page["Editor Page<br>App/Kmila/Kmila.Shared/Pages/Editor.razor"] -->|"Uses"| projects_repo["Projects Repository<br>App/Kmila/Kmila.Shared/Repositories/Projects.cs"]
            editor_page["Editor Page<br>App/Kmila/Kmila.Shared/Pages/Editor.razor"] -->|"Uses"| project_files_repo["ProjectFiles Repository<br>App/Kmila/Kmila.Shared/Repositories/ProjectFiles.cs"]
            editor_page["Editor Page<br>App/Kmila/Kmila.Shared/Pages/Editor.razor"] -->|"Opens"| create_file_modal["Create File Modal<br>App/Kmila/Kmila.Shared/Modals/CreateFileModal.razor"]
            projects_view_page["Projects View Page<br>App/Kmila/Kmila.Shared/Pages/ProjectsView.razor"] -->|"Uses"| projects_repo["Projects Repository<br>App/Kmila/Kmila.Shared/Repositories/Projects.cs"]
            projects_view_page["Projects View Page<br>App/Kmila/Kmila.Shared/Pages/ProjectsView.razor"] -->|"Opens"| new_project_gallery["New Project Gallery<br>App/Kmila/Kmila.Shared/Components/NewProjectGallery.razor"]
            program_builder_service["ProgramBuilder Service<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"] -->|"Uses"| vhdl_parser["VHDL Parser Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            program_builder_service["ProgramBuilder Service<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"] -->|"Uses"| vhdl_interpreter["VHDL Interpreter Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            program_builder_service["ProgramBuilder Service<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"] -->|"Uses"| debugger_module["Debugger Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            program_builder_service["ProgramBuilder Service<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"] -->|"Uses"| time_machine_module["TimeMachine Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            program_builder_service["ProgramBuilder Service<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"] -->|"Uses"| temporal_input_manager["Temporal Input Manager Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            vhdl_interpreter["VHDL Interpreter Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"] -->|"Updates"| time_machine_module["TimeMachine Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            debugger_module["Debugger Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"] -->|"Uses"| vhdl_parser["VHDL Parser Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            debugger_module["Debugger Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"] -->|"Uses"| vhdl_interpreter["VHDL Interpreter Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            debugger_module["Debugger Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"] -->|"Uses"| time_machine_module["TimeMachine Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"]
            projects_repo["Projects Repository<br>App/Kmila/Kmila.Shared/Repositories/Projects.cs"] -->|"Uses"| application_db_context["ApplicationDbContext<br>App/Kmila/Kmila.Shared/Data/ApplicationDbContext.cs"]
            project_files_repo["ProjectFiles Repository<br>App/Kmila/Kmila.Shared/Repositories/ProjectFiles.cs"] -->|"Uses"| application_db_context["ApplicationDbContext<br>App/Kmila/Kmila.Shared/Data/ApplicationDbContext.cs"]
            application_db_context["ApplicationDbContext<br>App/Kmila/Kmila.Shared/Data/ApplicationDbContext.cs"] -->|"Manages"| models["Data Models<br>App/Kmila/Kmila.Shared/Models"]
        end
        %% Edges at this level (grouped by source)
        maui_main_page["MainPage<br>App/Kmila/Kmila/MainPage.xaml.cs"] -->|"Hosts"| editor_page["Editor Page<br>App/Kmila/Kmila.Shared/Pages/Editor.razor"]
        maui_main_page["MainPage<br>App/Kmila/Kmila/MainPage.xaml.cs"] -->|"Hosts"| projects_view_page["Projects View Page<br>App/Kmila/Kmila.Shared/Pages/ProjectsView.razor"]
        maui_main_page["MainPage<br>App/Kmila/Kmila/MainPage.xaml.cs"] -->|"Hosts"| home_page["Home Page<br>App/Kmila/Kmila.Shared/Pages/Home.razor"]
        maui_main_page["MainPage<br>App/Kmila/Kmila/MainPage.xaml.cs"] -->|"Hosts"| app_rail["AppRail<br>App/Kmila/Kmila.Shared/Layout/AppRail.razor"]
        maui_main_page["MainPage<br>App/Kmila/Kmila/MainPage.xaml.cs"] -->|"Hosts"| app_shell["AppShell<br>App/Kmila/Kmila.Shared/Layout/AppShell.razor"]
        web_app_root["App.razor<br>App/Kmila/Kmila.Web/Components/App.razor"] -->|"Hosts"| editor_page["Editor Page<br>App/Kmila/Kmila.Shared/Pages/Editor.razor"]
        web_app_root["App.razor<br>App/Kmila/Kmila.Web/Components/App.razor"] -->|"Hosts"| projects_view_page["Projects View Page<br>App/Kmila/Kmila.Shared/Pages/ProjectsView.razor"]
        web_app_root["App.razor<br>App/Kmila/Kmila.Web/Components/App.razor"] -->|"Hosts"| home_page["Home Page<br>App/Kmila/Kmila.Shared/Pages/Home.razor"]
        web_app_root["App.razor<br>App/Kmila/Kmila.Web/Components/App.razor"] -->|"Hosts"| app_rail["AppRail<br>App/Kmila/Kmila.Shared/Layout/AppRail.razor"]
        web_app_root["App.razor<br>App/Kmila/Kmila.Web/Components/App.razor"] -->|"Hosts"| app_shell["AppShell<br>App/Kmila/Kmila.Shared/Layout/AppShell.razor"]
    end
    %% Edges at this level (grouped by source)
    user["Student/User<br>[External]"] -->|"Interacts with"| maui_main_page["MainPage<br>App/Kmila/Kmila/MainPage.xaml.cs"]
    user["Student/User<br>[External]"] -->|"Interacts with"| web_app_root["App.razor<br>App/Kmila/Kmila.Web/Components/App.razor"]
    editor_page["Editor Page<br>App/Kmila/Kmila.Shared/Pages/Editor.razor"] -->|"Embeds | JavaScript Interop"| monaco_editor["Monaco Editor<br>/https://microsoft.github.io/monaco-editor/"]
    editor_page["Editor Page<br>App/Kmila/Kmila.Shared/Pages/Editor.razor"] -->|"Uses"| blazor_bootstrap["BlazorBootstrap Components<br>/https://blazorbootstrap.com/"]
    projects_view_page["Projects View Page<br>App/Kmila/Kmila.Shared/Pages/ProjectsView.razor"] -->|"Uses"| blazor_bootstrap["BlazorBootstrap Components<br>/https://blazorbootstrap.com/"]
    vhdl_parser["VHDL Parser Module<br>App/Kmila/Kmila.Shared/Services/ProgramBuilder.cs"] -->|"Reads | VHDL Files"| file_system["File System<br>[External]"]
    application_db_context["ApplicationDbContext<br>App/Kmila/Kmila.Shared/Data/ApplicationDbContext.cs"] -->|"Connects to"| sqlite_db["SQLite Database<br>/https://www.sqlite.org/"]
    kmila_maui_app["Kmila (MAUI App)<br>App/Kmila/Kmila"] -->|"Runs On"| operating_system["Operating System<br>[External]"]
    kmila_maui_app["Kmila (MAUI App)<br>App/Kmila/Kmila"] -->|"Accesses"| file_system["File System<br>[External]"]
    kmila_web_app["Kmila.Web (Blazor App)<br>App/Kmila/Kmila.Web"] -->|"Runs On"| operating_system["Operating System<br>[External]"]
    kmila_web_app["Kmila.Web (Blazor App)<br>App/Kmila/Kmila.Web"] -->|"Accesses"| file_system["File System<br>[External]"]

```
---
*Generated by [CodeViz.ai](https://codeviz.ai) on 11/6/2025, 4:00:52 PM*


## 9. Database Schema

```mermaid
erDiagram
    PROJECTS {
        int Id PK "AutoIncrement"
        string Name "Required"
        string Description
        string BasePath
        datetime CreationTime
    }

    PROJECT_FILES {
        int Id PK "AutoIncrement"
        string FileName "Required"
        string Content
        int ProjectId FK
    }

    APP_SETTINGS {
        int Id PK "AutoIncrement"
        string Key "Unique"
        string Value
        datetime LastModified
    }

    USER_SAMPLES {
        int Id PK "AutoIncrement"
        string Title
        string Icon
        string Description
        string BundleJson "exported .kmila bundle"
        datetime CreatedAt
    }

    VC_PROJECT_LINK {
        int Id PK "AutoIncrement"
        int ProjectId "Unique"
        string Owner
        string Repo
        string Branch
        string LastSyncedCommitSha
        bool AutoCommit
        datetime UpdatedAt
    }

    VC_SNAPSHOT_FILE {
        int Id PK "AutoIncrement"
        int ProjectId "Indexed"
        string RelativePath
        string BlobSha
        string Content
        datetime UpdatedAt
    }

    PROJECTS ||--o{ PROJECT_FILES : contains
    PROJECTS ||--o| VC_PROJECT_LINK : "linked repo"
    PROJECTS ||--o{ VC_SNAPSHOT_FILE : "last-synced mirror"
```
**Version control tables (2026-09-23):** `VC_PROJECT_LINK` holds each project's GitHub remote coordinates + last-synced head + the per-project auto-commit flag; `VC_SNAPSHOT_FILE` is the local mirror of the last push/pull (path → content + git blob sha) that lets status/diff run offline and lets a push upload only changed blobs. `USER_SAMPLES` stores imported `.kmila` bundles promoted to gallery samples. (Alongside these, `SIMULATION_SNAPSHOT` + the Practice tables also exist — see §10.)
**Note:** The following entities from the original documentation are NOT currently implemented:
- SIMULATION_CONFIGS (simulation parameters are passed at runtime, not persisted)
- PORT_CONFIGURATIONS (managed in-memory during simulation)
- PORT_MOMENTS (handled by PortMoment model but not persisted to DB)
- SIMULATION_RESULTS (not implemented)
- BREAKPOINTS (not implemented)

## 10. Shared Project Structure

The `Kmila.Shared` project contains the core logic, UI components, and data models for the Kmila-9s application.

### 10.1 Views and UI Components

> **Note — UI1 «B · Estudio» (December 2026).** The UI was rebuilt around one rail, one bar per page and a global **Simple / Advanced** mode (`UiModeState`). The editor is a single bar (`EditorTopBar`), a design tree at the start, the canvas with four views (Code · Blocks · Circuit in Advanced · Visual), an inspector at the end (Advanced) and a timeline band underneath (waves; in Advanced also problems, output and saved runs). Side panels are `KDrawer`s that become plain columns on wide screens. Removed with UI1: `MainLayout`, `NavMenu`, `TopBar`, `Breadcrumbs`, `ConfigurationsPill`, `StatusBar`, `ProfileMenu`, `RunBar`, `EditorDock`, `StepReplayPanel`, `EntityView`, `EntityResourceUsage`, `ResourceMetricBox`, `ConfigurationModal`, `ProjectDetailsModal`, `TemplateGalleryModal`, `VisualWiringModal`, the route tours (`TourCatalog`, `kmila-tutorial.js`) and the `<details>` theme/language pickers. Plan and change log: `Documentacion/handoffs/planes/PLAN_2026-12-04_ui1_migracion_b_estudio.md`.

All sizes are fluid (rem / % / `clamp` / container queries; a guard, `Tests/ui/fixed_sizes.mjs`, fails if px grow), every screen works at 390, 768, 1024 and 1440 wide and in landscape, and touch targets are at least 44 px on coarse pointers. The markup uses no `<article>`: `blazor.bootstrap.css` pads every `<article>` with `!important`.

#### Pages
*   **Home.razor** — Inicio. First use teaches three steps and the ways in; afterwards Simple shows «Continue» (the last project with its last run in miniature, `WavePreview`, and the last lesson, `LearnContinue`) plus recent projects, and Advanced a keyboard launcher (`kmilaUi.listbox`) with a ports preview. «Open an example» opens `ExamplesGallery` in a drawer.
*   **ProjectsView.razor** — Proyectos. One list, the last opened first (`ProjectOrder`), with relative dates (`RelativeDate`), live search, and per-row ⋯ menu (Open · Details · Export · Remove). The bar offers Import (`ProjectBundleImport`), «Open an example» and «New project» (`NewProjectGallery` in a drawer; `/projects/create` opens it).
*   **Editor.razor** — The workbench: `EditorTopBar`, `DesignTree` (with `FilesCard`), the canvas (Monaco panes with `EditorTabStrip`, `BlockEditor`, `CircuitView`, `VisualPanel`), `EditorInspector` (Advanced) and `EditorTimeline`, laid out by `Workbench` (UI2-A: in Advanced from 64em a VS Code-like arrangement the user shapes; Simple and narrower windows keep the UI1 drawers). Marshals `ProgramBuilder` events into `SimulationParameters`, `BuildLog` and `ProblemsList`; the session (open tabs, view, selection) lives in `EditorUiState` / `EditorSelection`. Drawers: FPGA (`FpgaPicker`), project details (`ProjectDetails`), import, keyboard shortcuts (`ShortcutsList`), version control.
*   **Visual.razor** — Thin route wrapper for `/visual/{ProjectId}` (share links, tests): `VisualPanel` with its own bar.
*   **Learn.razor** — Aprender. A step map built from the manifest's `requires` (advice, never a lock), the asignatura view (ESCOM subjects, `Curriculum`), the concept tracks (`#pistas`), search across lessons, progress (`ProgressMeter`) and «Continue» (`LearnContinue`). `/concepts` redirects here.
*   **LessonView.razor** / **ConceptView.razor** — One lesson or concept inside `LessonFrame` (bar, reading mode, index, footer with «Mark as done», previous / next). Lessons with a sample add «Try it» (`LessonTryPanel`) beside the text.
*   **ConceptExerciseView.razor** — Block exercise runner: the block editor, Run through the interpreter (`kmilaExecSim.run`), verdict, stars, the next hint and the timeline in `ExecutionPlayer`.
*   **Practice.razor** / **PracticeView.razor** — Práctica: the catalog (search, difficulty and modality filters, progress) and the exercise (statement, Monaco, Submit to `PracticeEvaluator`, verdict and history, session export).
*   **Settings.razor** — Ajustes in cards: appearance (theme, language, text size, wave style, reading mode, hints), mode, editor, simulation (target FPGA), packages (export / import), privacy, logs and about.
*   **Logs.razor** — Live viewer over `AppLogStore`: search, level, follow, pause, clear.
*   **Privacy.razor**, **Sources.razor** — Privacy policy; the bibliography (`SourcesList`) with the preferred-only filter.

#### Layout
*   **AppShell.razor** — The frame of every page: `AppRail` plus the page (`main.app-shell__main`, the one scroller). Keeps `dir`/`lang` for Arabic, waits for the translations before rendering children, hosts the toasts and the satisfaction prompt, and removes retired preferences at start (`UserPreferences.RemoveRetiredAsync`).
*   **AppRail.razor** — The one navigation: Inicio, Proyectos, Aprender, Práctica, then Ajustes and the account. Below 48em it becomes the bottom bar; it shows a run indicator while a simulation runs or is paused.
*   **AccountMenu.razor** — The avatar's menu: GitHub sign-in / sign-out, language, theme and «About Kmila».

#### Primitives (`Components/Ui/`, styles in `wwwroot/css/ui.css`)
*   **KPageBar** — The bar at the top of every page outside the editor: back link, title, actions.
*   **KDrawer** — Side drawer or bottom sheet with scrim, trapped focus, Esc and Android Back; with `InlineFrom` the same element is a column from that width up. Stays mounted while closed (`visibility: hidden`); «open» is `.is-open`. `Side="center"` (UI2-A7) is a dialog: a centered card from 40em, a bottom sheet below (the one modal layer; no `KDialog`).
*   **KPopover** / **KMenu** / **KMenuItem** / **KMenuSeparator** — The one popover (placed by `kmilaUi.place`, closed through the single layer stack `kmilaUi.overlays`) and the menu built on it. Since UI2-I1 the panel is `popover="manual"`, so it opens in the browser's top layer and no panel, `overflow` or `container` clips it; where the Popover API is missing (iOS < 17) it falls back to the old fixed placement and logs why.
*   **KSegmented**, **KSwitch**, **KChip** — Mutually exclusive choices (tabs or radios), on/off switches, and the compact chip that opens a setting. `KSegmented IconsOnly` (UI2-I7) shows only the icons; the label stays for screen readers and in the `title`.
*   **KEmptyState** — What is missing, why, and what to do.
*   **KHint** — An inline hint that stays dismissed on the device (`kmila-hint.<id>`); Ajustes › Sugerencias shows them again.
*   **FpgaPicker**, **LanguageMenuItems** — The target-FPGA list (search, manufacturer filter; `FpgaChoice`) and the language items (`LanguageChoice`).

#### Editor parts (`Components/EditorParts/`)
*   **EditorTopBar** — Tree drawer button (phones), Projects › name, saved state (a button while there are changes), the views (UI2-I7: **Editor · Visual · Circuit** (Advanced) **· Board** (with an `IBoardHost`); «Editor» stands for Code or Blocks and reopens the last one used; «Beside» still lists Code and Blocks on their own), the simulation chip (Simple) or inspector toggle (Advanced), Simulate / Stop (F5) and the ⋯ menu (new file, save, check, split, export image / VCD / project, import, details, version control, shortcuts).
*   **DesignTree** — Files; in Advanced also the design outline (entities with ports, signals, processes; the entity scope) and the resources the built top uses of the target FPGA.
*   **EditorInspector** — What is selected: the simulation (`SimSettings`, `SavedConfigurations`), the stimuli (`PortsPanel` / `PortMomentInput`), step-by-step settings (`BreakpointsPanel`); a signal (`SignalSummary`); a problem (what, where, how to fix).
*   **EditorTimeline** — Idle line, run progress with pause/resume, or the replay transport (`ReplayTransport` → `TransportBar`); waves (`WaveformViewer`); in Advanced also problems (`ProblemsList`), output (`OutputPanel`) and the saved-runs picker (`RunsPanel`).
*   **CircuitView** — Schematic (`SchematicViewer`) or control flow (`FlowDiagramViewer`) of the current scope, in an `ErrorBoundary`.
*   **EditorViewSwitch** (UI2-I7) — The Code | Blocks switch (icons only, `view-code` / `view-blocks`, the «HDL only» reason and the pending-sync badge), placed at the start of the tab row (`EditorTabStrip.Lead`) of the focused pane; Blocks has that tab row too, moved there rather than copied.
*   **SignalCard** (Simple) — The signal tapped in the code or the waves, beside it (a bottom sheet on phones).
*   **ProjectDetails**, **ShortcutsList** — Drawer bodies.

#### Workbench (`Components/Workbench/`, UI2-A)
*   **Workbench** — The editor's grid in Advanced from 64em: zones (left, right, bottom) of stacks of tabbed panels, split zones, floating panels, a maximized panel and one or two views of the canvas (`WbCanvasPlaces`). Each panel is drawn once and only its box moves, so Monaco, the blocks, the waves and the Visual keep their state. Dividers are `role="separator"` (arrows move them); panels are dragged by their tab (`kmilaUi.workbench`), with a preview of where they land. Below 64em or in Simple it renders the UI1 drawers. Tells once why a saved arrangement was not used.
*   **WorkbenchStackHead** — A stack's tabs (`KSegmented`) and its ⋯: move to a zone, split beside or below, float / dock, maximize, hide in this view, back into its home (sections).
*   **WbSectionGrip**, **WbSectionHead** — The sections of the tree and the inspector (Files, Resources, Signal, Problem, Simulation, Stimuli, Step by step): drawn inside their home unless the arrangement places them; the grip takes one out (press) or drags it.
*   **WorkbenchViewPanel** (⋯ › Vista) — Per-view switches for every panel and section, ready-made arrangements, the user's named arrangements, and the saved one: whose it is (global or the project's `.kmila-layout.json`), «Guardar acomodo…», «Volver al guardado» (drops the draft) and «Usar el acomodo global».
*   **WorkbenchSaveDialog** — «Guardar acomodo»: the only place that asks «¿Para todos los proyectos o solo para este?»; opened by `WorkbenchState.RequestSave` (the view's button, ⌘/Ctrl+⇧+S).
*   **WorkbenchTexts** — The one formatter of the workbench's failures (where a saved arrangement breaks, why it was not used, which save step failed).

#### Other components
*   **ExamplesGallery** (built-in `ExampleCatalog` and saved examples) and **NewProjectGallery** (templates, `ProjectTemplateService`, `ProjectCreation` with the reason and the files not written).
*   **ProjectBundleImport** — Import a `.kmila` package (as a project or a sample), shared by Settings, Proyectos and the editor.
*   **LearnCard**, **LearnContinue**, **ProgressMeter**, **LessonFrame**, **LessonIndex** (the lesson index in a `KDrawer`; I opens it), **LessonTryPanel**, **ReadingModeSwitch** — The Learn and lesson pieces.
*   **WaveformViewer** — Inline-SVG waveforms (geometry in `WaveTraceGeometry`, shared with the exporter and `WavePreview`), Kmila or Classic style (`WaveStylePicker` / `WaveStyleState`), zoom, hover cursor, hidden rows, compare mode.
*   **WavePreview** — A small strip of one or more signals over a window (`Signals`, `Window`), with an optional cursor line (`CursorFs`) and a click that returns the instant (`OnPick`, measured by `kmilaUi.fractionX`). Home uses it for the last run; since UI2-I5 the signal inspector (`SignalSummary`, `signal-wave`) shows the chosen signal over the whole run, and a click moves the cursor there and opens the waves.
*   **BlockEditor**, **ExecutionPlayer**, **FsmAnimator**, **GateAnimator**, **QuizletPanel**, **SourcesList**, **KmilaTooltip**, **KmilaToastHost**, **KmilaThemeSwitcher**, **KmilaTextSizeSwitcher**, **LanguageChanger**, **SatisfactionPrompt** — Unchanged in role; the switchers are `KSegmented` / `KMenu` now.

#### Components — Visual Runtime (`Components/VisualRun/`)
*   **VisualPanel** — The visual-runtime canvas (in the editor's Visual view and on `/visual/{id}`): palette (`WidgetPalette`, with search; a column from 75em, a drawer below), canvas (`VisualCanvas`), inspector (`VisualInspector` with `WidgetWiring` and `WidgetSettings`; a column from 64em), the transport (`TransportBar`) and autosave with a visible state and Retry. The widget types live in one place, `KvizWidgetKinds`.
*   **Widgets** — Button, Switch, MultiSwitch, Keypad, Led, LedArray, LedMatrix, RgbMatrix, DotMatrixDisplay, SevenSegment, SevenSegmentBank, Lcd, Buzzer and Stepper, each bound to design ports through the same slice-aware wiring.

#### Modals (BlazorBootstrap)
*   **CreateFileModal**, **FileDetailsModal**, **MarkdownModal**, **ImportModeModal** (import a package as a project or a sample, shown in place), **ExportSchematicModal**, **ExportWaveformModal**, **ExportPracticeSessionModal**, **GitHubLoginModal**.

```mermaid
classDiagram
    class Project {
        +int Id
        +string Name
        +string Description
        +string BasePath
        +DateTime CreationTime
    }

    class ProjectFile {
        +int Id
        +string FileName
        +string Content
        +int ProjectId
        +Project Project
    }

    class PortMoment {
        +Variable Variable
        +int TimeInput
        +bool IsClock
        +string Value
        +TimeScale TimeScale
    }

    class TimeScale {
        <<enumeration>>
        US
        MS
        NS
        S
        M
        H
    }

    class SelectedFPGA {
        +FPGA FPGA
        +string Path
        +Action OnFPGAChange
        +SetFPGA(FPGA fpga, string path)
    }

    class FPGA {
        +string Model
        +string Family
        +string Manufacturer
        +FPGAResources Resources
        +FPGAClocking Clocking
        +FPGAPower Power
        +FPGAsIO IO
        +List~string~ PackageOptions
    }

    class FPGAResources {
        +int LogicUnits
        +string LogicUnitsType
        +int RegistersFlipFlops
        +int MemoryBlocks
        +string MemoryBlockType
        +int MemoryTotalKbits
        +int DspSlices
        +string DspSliceType
    }

    class FPGAClocking {
        +int PllCount
        +int DcmMmcmCount
        +int MaxPllOutputMhz
    }

    class FPGAPower {
        +double CoreVoltageVccintV
    }

    class FPGAsIO {
        +int MaxUserIO
        +int IoBanksCount
        +List~string~ SupportedIoStandards
    }

    Project "1" --> "*" ProjectFile : contains
    PortMoment --> TimeScale : uses
    SelectedFPGA --> FPGA : contains
    FPGA --> FPGAResources : has
    FPGA --> FPGAClocking : has
    FPGA --> FPGAPower : has
    FPGA --> FPGAsIO : has
```

### 10.2 Backend and Logic

#### Services
*   **ProgramBuilder.cs** — Builds + simulates VHDL using Debugger / TimeMachine / Interpreter. Accepts both `.vhd` and `.vhdl`. Exposes `OnSimulationCompleted`, `OnSimulationEnded`, `OnProgressAdvanced`, `OnBuildError` events that the Editor page marshals to UI state.
*   **ConfigurationService.cs** — Save / load / delete of named simulation configs (.k-config semantics, stored in SQLite). Fires `OnConfigurationsChanged` so the `ConfigurationsPill` auto-refreshes its list.
*   **Traductor.cs** — i18n service with 7 languages. Reactive reload on `AppSettings.KEY_LANGUAGE` change via `ApplicationDbContext.StaticOnValueChanged`. Supports optional `ILogger<Traductor>` injection.
*   **IFormFactor.cs** — Interface for device form factor / platform detection.
*   **EditorSessionStore.cs** — Persists per-project editor session state (open file, scroll/cursor position, dock layout) so reopening a project restores the workbench exactly where the student left it.
*   **RecentProjectsTracker.cs** — Bounded MRU of recently opened projects, surfaced on Home and ProjectsView. Trims when the cap is reached.
*   **ProjectBundleService.cs** — Export/import of full project bundles (project + files + active configuration) for sharing assignments between students or handing in homework.
*   **UserAssetStore.cs** — Filesystem abstraction for user-supplied assets (custom VHDL packages, lesson attachments, exported waveforms). Centralises path resolution across MAUI / Web hosts.
*   **WaveformExporter.cs** — Static helper that renders a `WaveformData` to a standalone SVG string (`BuildSvg`) and paginates a long time range into fixed-span pages (`PaginateRange`) for multi-page exports. **VCD** output is built directly inside `WaveformViewer.BuildVcd` (closer to the per-signal hide filter); **PNG** is the SVG rasterised through the shared `kmilaSvgToPngBase64` canvas helper. All three honour the per-signal hide set ([`CHANGELOG_waveform_overhaul_2026-05-22.md`](../../../Documentacion/CHANGELOG_waveform_overhaul_2026-05-22.md) §1).
*   **SimulationSnapshotStore.cs** — Persists past simulation runs (signals, ports, time bounds) so the timeline's runs picker can show history and the Compare action can diff them.
*   **StimulusBuilder.cs** — Translates the editor's port-moments timeline into the `List<StimulusEvent>` shape that `Interpreter.Engine.Models.SimulationConfig` expects, including expansion of clock-mode ports into auto-toggling `ClockConfig`s.
*   **SignalCursorBus.cs** — Cross-component event bus for "selected signal" + "cursor at time T" so `WaveformViewer`, `SchematicViewer`, and `PortsPanel` stay synchronised on hover/click without component-to-component wiring.
*   **MarkdownRenderer.cs** — Markdown → HTML rendering for `LessonView` and `MarkdownModal`. Sanitised; respects the active language so code-fence labels translate.
*   **LessonCatalog.cs** — In-memory catalog of bundled lessons. Read on app start; consumed by `Learn.razor`.
*   **LessonProgressStore.cs** — Per-user lesson progress flags persisted in SQLite. Used by Learn / LessonView for badges and the "Continue where you left off" CTA on Home.
*   **SourceCatalogService.cs** — Loads the app-wide bibliography from `wwwroot/Data/sources.json` (cached, same stream-delegate pattern as `LessonCatalog`), and resolves a lesson's citation keys to `SourceEntry` records (`ResolveAsync`). Consumed by `LessonView`'s "Fuentes" block and the `Sources` page. Registered as a singleton in all three heads (`Kmila.Web`/`Kmila.Wasm`/`MauiProgram`).
*   **Curriculum.cs** — Static ESCOM ISC-2020 metadata for the Learn catalog's "By asignatura" grouping: the fixed asignatura order, the `Traductor` label keys, and the colour variants. Keeps `Learn.razor` and `LessonView.razor` consistent; the per-module `asignatura`/`bimestre` values live in `Learn/manifest.json`.
*   **AutoErrorReporter.cs** — Hooks into `AppDomain.CurrentDomain.UnhandledException` and Blazor circuit error events; routes serialised reports through `FeedbackHelper`.
*   **FeedbackHelper.cs** — Glue for the user-feedback flow: opens GitHub issue templates pre-filled with environment + recent log lines from `AppLogStore`.
*   **GitHubAuth.cs** — Optional sign-in helper for the feedback path; used to attach an authenticated identity to issue submissions when the user opts in.
*   **ConsoleToLoggerWriter.cs** — Redirects raw `Console.Out` writes (used by older parser/interpreter paths) into `ILogger<T>` so they end up in the Logs page alongside structured logs.
*   **ReplayBuilder.cs / ReplayState.cs** — `ReplayBuilder` converts a completed `WaveformData` into an `ExecutionTimeline` (≤200 frames, cursor-cached evaluation) for the timeline's step-by-step transport, one step per distinct instant in fs (`TimelineStep.TFs`; UI2-B4b). `ReplayState` (scoped) holds the current timeline, the line-breakpoint set, and the live `DeltaCycleEngine` attach/detach + per-delta active-line bookkeeping that drives live step-through in the schematic + editor gutter.
*   **SimulationCoordinator.cs / TimelineRunner.cs** — `SimulationCoordinator` centralises build+run orchestration shared across surfaces (editor, practice grader); `TimelineRunner` advances a design over a timeline of stimulus for the animation/replay paths.
*   **SchematicExporter.cs / SchematicSimplifier.cs** — `SchematicExporter` renders the synthesised `Netlist` to standalone SVG/PNG (used by `ExportSchematicModal`). `SchematicSimplifier` collapses/cleans the netlist (`Interpreter.Synthesis`) before layout so the schematic reads clearly.
*   **PlantUmlFlowEmitter.cs** — Emits a control-flow diagram description for `FlowDiagramViewer`.
*   **ConceptCatalog.cs / ConceptProgressStore.cs** — In-memory catalog of bundled concepts (read from `wwwroot/Concepts/`, 7 languages) + per-user completion flags (SQLite via prefixed `AppSettings` keys). Consumed by `Concepts` / `ConceptView` / `ConceptExerciseView`.
*   **VhdlBlockBuilder.cs / VhdlBlockEmitter.cs / BlockProgram.cs** — The block-editor round-trip: `VhdlBlockBuilder` parses VHDL into the block model, `VhdlBlockEmitter` emits VHDL back from blocks, `BlockProgram` fingerprints a workspace and matches it against the pre-baked exercise catalogs (byte-equivalent to the old Blockly workspace JSON) — since 2026-11-15 only the fallback path; exercises with a `world` run through `wwwroot/js/kmila-exec-sim.js`.
*   **ProjectTemplateService.cs** — Backs `NewProjectGallery` («New project»); scaffolds a new project from a `wwwroot/Templates/` template (academic · counter · empty · fsm · library) and returns a `ProjectCreation` (the project, or why not; the files not written; a library not registered).
*   **GitHubAuth.cs** — GitHub sign-in helper (device/OAuth flow) backing `GitHubLoginModal`, `AccountMenu`, and the feedback path.
*   **LibraryCompilerFactory.cs** — Constructs + configures the `LibraryCompiler` (IEEE + user libraries, hash-keyed cache) for the current host, resolving user-library paths through `UserAssetStore`.
*   **FileSystemBlobStore.cs** — Filesystem blob storage abstraction (compiled-library cache, exported artifacts) shared across MAUI / Web hosts.
*   **KmilaToastService.cs** — Transient toast notifications surfaced through `KmilaToastHost`.

**Practice grading services (`Services/Practice/`):**
*   **PracticeCatalog.cs** — Loads practice exercises from the `wwwroot/Practice/` bundle (`manifest.json` + the `m1-from-zero` / `m2-fix-bug` / `m3-fill-gap` folders), exposing them to `Practice` / `PracticeView`.
*   **PracticeEvaluator.cs** — The **in-process** auto-grader. For fill-gap it splices candidate code into the starter, builds the candidate VHDL (ephemeral `ProgramBuilder`), runs it against reference test cases (reference outputs built once from the solution and cached), compares selected output ports at sampled times, and returns a ranked verdict (BuildError > RuntimeError > WrongAnswer > Solved). *(Distinct from the sibling offline `PracticeValidator` authoring tool.)*
*   **PracticeAttemptStore.cs** — Persists per-exercise attempt verdicts (SQLite via prefixed `AppSettings` keys) for status badges + history.
*   **PracticeSessionExportService.cs** — Serialises a graded session for export via `ExportPracticeSessionModal`.
*   **LineDiff.cs** — Line-level diff helper used by the fix-a-bug / fill-gap modalities and mismatch reporting.

**Local simulation API services (`Services/Api/`):**
*   **SimulationApiEndpoints.cs / SimulationApiHandlers.cs / SimulationApiModels.cs** — The shared `/api/v1` surface (`/health`, `/projects`, `/projects/{id}/files`, `/simulate`). `Endpoints` maps routes for the Web Minimal-API host; `Handlers` holds the host-agnostic bodies called from both Web and the MAUI `HttpListener` host; `Models` are the request/response DTOs.
*   **HeadlessSimulator.cs** — Runs a build+simulate entirely off-UI for API callers (used by the SimulatorBench harness).
*   **SandboxProjectStore.cs / SandboxJanitor.cs** — Ephemeral per-request project sandboxes for the API + a background janitor that reaps stale ones.
*   **LocalApiTokenProvider.cs / ILocalApiHost.cs** — Bearer-token issuance/validation for the local API and the host abstraction implemented by `Kmila.Web` (Kestrel) and `Kmila/Services/EmbeddedApiHost.cs` (`HttpListener` on native heads).

**Export services (`Services/Export/`):**
*   **IFileExportService.cs** — Host-agnostic file-save abstraction (browser download vs native save dialog) used by the schematic / waveform / practice-session exporters.

**Visual Runtime services (`Services/VisualRun/`):**
*   **VisualRunCoordinator.cs** — Drives `DeltaCycleEngine` one frame (10 ns, `FrameStepFs`) at a time on its own loop task; no engine fork. Each frame advances the engine's time and drains `InputStateMap` into the bound design input ports through `engine.Deposit` (an event the attributes and sensitive processes see); widgets read with `engine.Read` (v3.2.3, by `IrSignal`). **Owns**: auto-clock (8-tick half-period default, skips ports listed in the `userDrivenPorts` ctor arg) · `CustomTickDelayMs` override · `TickBreakpoints` HashSet + `OnBreakpointHit` event + `_lastBreakTick` sentinel · `LatestSlicedValue(binding)` slice-aware port read · `EnqueueBounce(port, values)` chatter FIFO (drained one entry per tick) · async `WaitForStopAsync` for clean Stop-render. Read the seam paragraph in `Documentacion/VISUAL_MODE.md` before changing anything here — `DeltaCycleEngine` is intentionally untouched.
*   **InputStateMap.cs** — Thread-safe `port-name → value` dictionary. Buttons / switches / steppers write through it; coordinator reads from it once per tick.
*   **FrameRing.cs** — Bounded ring buffer of past tick snapshots (`KMILA_VISUAL_RING_BUFFER` setting, default 2000). Powers the scrub slider via `Nearest(tick)` / `TryGetByTick(tick)`. While paused, the page writes the scrub-frame's `PortValues` directly into `port.Value` so widgets re-read (Resume's first tick overwrites).
*   **KvizDoc.cs / KvizSerializer.cs** — Schema v1 JSON sidecar (`*.kviz`) sitting next to the matching `.vhd`. Holds the widget list (id · type · position · port bindings · config). The Projects gallery seeds these for the 4 catalog examples.
*   **VisualSpeed.cs** — Speed enum (Half / Normal / Fast / Free) + `FromSliderIndex(int)` / `ToSliderIndex()` mapping. `CustomTickDelayMs` on the coordinator overrides this when non-null.
*   **SliceHelper.cs** — Binding-string parser. `Parse("bus[7:0]") → (portName: "bus", BitSlice(7, 0))`. `Extract(fullValue, slice)` returns the substring of a `std_logic_vector` after MSB-first indexing. Used everywhere a widget reads a multi-bit port.
*   **KvizWidgetCatalog.cs** — Metadata for every placeable widget type (pin set, default config, palette group). The `WidgetPalette` + `WidgetWiring` read it to know each widget's pins and direction constraints.

**UI state services (shared across components — avoid component → component wiring):**
*   **`Services/Workbench/` (UI2-A)** — The arrangement as data, with no UI: `WorkbenchLayout` (zones, splits, stacks, floats, the canvas with an optional view beside, hidden panels per view; versioned JSON through `WorkbenchLayoutJson`, which reports broken files with line and position), `WorkbenchOps` (the only code that changes a layout: move, split, float, resize, hide, send home, beside; `Normalize`), `WorkbenchGeometry` (boxes, dividers and cells as CSS lengths, no px), `WorkbenchPanelRegistry` (panels and sections declared once; OCP), `WorkbenchPresets`, `WorkbenchState` (the saved arrangement and the draft, the open project's own file over the global one, `SaveAsync(WbSaveScope)`, `UseGlobalAsync`), `ProjectLayoutStore` (`.kmila-layout.json` at the project's root, a project file that travels in the `.kmila`) and `WorkbenchNamedLayouts` (the user's named arrangements; an unreadable one is named and kept). `VisualSession` links the Visual panel with its palette and inspector drawn as workbench panels.
*   **`Services/Ui/` (UI1)** — The interface services, registered the same way in the three hosts (`UiServiceCollectionExtensions`): `UserPreferences` (typed keys `PrefKey`, retired keys removed at start, hints), `ThemeState`, `UiModeState` (Simple / Advanced), `WaveStyleState`, `ReadingModeState`, `LanguageChoice`, `FpgaChoice`, `EditorUiState` (view, tree / inspector open, timeline tab and fold), `EditorSelection`, `ProblemsList` (the last build's problems, written as `kmila check` and GHDL write them), `SimulationControl` (the one place that builds, starts, pauses and stops a run), `SimulationConfigurations`, plus the helpers `ProjectOrder` and `RelativeDate`.
*   **SimulationParameters.cs** — The simulation's settings and state machine in service form. Fields: `Time`, `Scale`, `State` (`SimState` enum: Idle / Building / BuiltOk / BuildError / Running / Paused / Complete), `Progress`, `PortMoments`, `LoadedName`, `IsDirty`. Any mutation of time / scale / port moments flips `IsDirty` so the loaded configuration shows as modified. `GetPortMomentsForRun()` returns port moments minus empty-value rows (kept in-buffer for the UI but dropped before being handed to `ProgramBuilder`).
*   **BuildLog.cs** — Bounded in-memory log for the timeline's **Output** tab. Entries carry a `BuildLogLevel` (Info / Success / Warn / Error) — named distinctly from `Microsoft.Extensions.Logging.LogLevel` to avoid clashing with the broader in-app logger below.
*   **AppLogStore.cs** — Thread-safe ring buffer of `AppLogEntry` (timestamp + `LogLevel` + category + message + exception). Backs the `/logs` page. Max 2000 entries, trims oldest when full.
*   **InMemoryLoggerProvider.cs** — Registers as an `ILoggerProvider` in both Web and MAUI startup. Every `ILogger<T>` write anywhere in the app fans out to Console + `AppLogStore` so diagnostics show up in the in-app Logs viewer without requiring a terminal (critical for mobile builds).

#### Repositories
*   **Projects.cs** — CRUD on projects. Fires `OnListChanged` after every successful Create / Remove / Update so Inicio and Proyectos stay in sync without polling.
*   **ProjectFiles.cs** — CRUD on files. Implements real `RemoveAsync` (deletes DB row + disk file) and `RenameAsync` (disk rename + DB update, duplicate-name refused).
*   **JSONFileReader.cs** — Reads FPGA device specs from JSON. Two constructors — one for ASP.NET Core (IWebHostEnvironment), one for MAUI (package-open delegate). Optional `ILogger<JSONFileReader>` injection.

#### Models
*   **Project.cs**: Represents a project in the application
*   **ProjectFile.cs**: Represents a file in a project
*   **PortMoment.cs**: Represents a moment when a port changes value
*   **TimeScale.cs**: Enumeration defining simulation time scales
*   **ToastMessages.cs**: Utility class for creating toast messages
*   **SelectedFPGA.cs**: State management for selected FPGA device with change notifications
*   **FPGA.cs**: Main FPGA device model containing all device specifications
*   **FPGAResources.cs**: FPGA resource specifications (Logic Units, Registers, Memory, DSP)
*   **FPGAClocking.cs**: FPGA clocking specifications (PLL, DCM/MMCM)
*   **FPGAPower.cs**: FPGA power specifications (Core voltage)
*   **FPGAsIO.cs**: FPGA I/O specifications (User I/O, Banks, Standards)
*   **AppSettings.cs**: Key-value pairs for application settings stored in SQLite (language preferences, theme, etc.)
*   **KmilaConfiguration.cs**: Simulation configuration model for .k-config files (FPGA settings, time configuration, port moments)
*   **WaveformData.cs**: Serialisable waveform (per-signal traces + time bounds) produced by `WaveformData.FromSignalHistory`; the payload persisted inside a `SimulationSnapshot` and rendered by `WaveformViewer`
*   **SimulationSnapshot.cs**: A persisted past run (project · entity · port count · duration · inline `WaveformData` JSON) backing the Runs tab + Compare
*   **ExecutionTimeline.cs**: Frame-based timeline (`ExecutionTimelineDoc`) that `ReplayBuilder` emits and `ExecutionPlayer` / `StepReplayPanel` animate
*   **Concept.cs / ConceptExercise.cs**: Concepts-track content model + its block-based exercise definition (`ExercisePayload.World` / `Goal` / `Hints`, `ExerciseSimResult` = the interpreter's `{ok, stars, verdict, timeline, plan}`)
*   **Lesson.cs**: Learn-track lesson model (Markdown body, optional `inlinePlayer` timeline, sample VHDL). `Lesson` carries `Sources` (citation keys → `sources.json`); `LessonModule` carries `Asignatura` + `Bimestre` (ESCOM grouping, see `Curriculum`)
*   **Source.cs**: Bibliography model for the Data Sources feature — `SourceEntry` (key · type · title · author · url · year · edition · `preferred`), `SourceCatalog` (root of `wwwroot/Data/sources.json`), and the `SourceType` enum (book / online / standard / article / paper / report). Keys mirror the TT thesis `references.bib`
*   **FsmAnimation.cs / GateAnimation.cs**: Animation models driving `FsmAnimator` / `GateAnimator`
*   **EditorSession.cs / EditorPaneState.cs**: Persisted per-project editor session + split-pane layout (backing `EditorSessionStore`)
*   **Schematic/GateDocumentation.cs**: Per-gate documentation metadata for the schematic viewer (glyphs in `Components/Schematic/GateGlyphs.cs`)
*   **SchematicColourPalette.cs / SchematicExportRequest.cs / WaveformExportRequest.cs**: Schematic colour theming + the export-request DTOs for the schematic / waveform export modals. `SchematicColourPalette.Generate(netlist, random)` (UI2-I4) is the one palette of the viewer and the exporter; each cell's `Label` and `OnStroke` are picked by `ColorContrast`, and group tints come from `BlockSkins.GroupHues`.
*   **ColorContrast.cs** (`Services/`, UI2-I4): WCAG 2 contrast — `Ratio`, `TextOn(colour)` (the slate pair `#0f172a`/`#f8fafc`, or `#000`/`#fff` when neither reaches `MinimumText` = 4.5), parsing hex, `rgb()` and `hsl()`; an unparseable colour is an `ArgumentException` that names it.
*   **Practice/** — `PracticeModels.cs` (exercise · test case · verdict · modality enum), `PracticeDbEntities.cs` (persisted attempt rows), `PracticeSessionExportRequest.cs` (session-export DTO)
```mermaid
graph TD
    subgraph "UI Layer"
        AppShell[AppShell.razor]
        AppRail[AppRail.razor]
        Home[Home.razor]
        ProjectsView[ProjectsView.razor]
        Editor[Editor.razor]
        Settings[Settings.razor]
        Logs[Logs.razor]
        TopBarE[EditorTopBar]
        Tree[DesignTree]
        Inspector[EditorInspector]
        Timeline[EditorTimeline]
    end

    subgraph "UI State Services"
        SimState[SimulationParameters]
        SimControl[SimulationControl]
        UiState[EditorUiState]
        Mode[UiModeState]
        Problems[ProblemsList]
        Prefs[UserPreferences]
        BuildLog[BuildLog]
        AppLog[AppLogStore]
    end

    subgraph "Business Services"
        ProgramBuilder[ProgramBuilder]
        ConfigService[SimulationConfigurations]
        Traductor[Traductor i18n]
    end

    subgraph "Repository Layer"
        ProjectsRepo[Projects]
        ProjectFilesRepo[ProjectFiles]
        JSONFileReader[JSONFileReader]
    end

    subgraph "Data Layer"
        AppDbContext[ApplicationDbContext]
        SQLite[(SQLite)]
        JSONFiles[(JSON device specs)]
    end

    subgraph "External"
        Interpreter[Interpreter]
        InMemLog[InMemoryLoggerProvider]
    end

    AppShell --> AppRail
    AppShell --> Mode
    AppRail  --> SimControl

    Editor --> TopBarE
    Editor --> Tree
    Editor --> Inspector
    Editor --> Timeline
    Editor --> UiState
    TopBarE   --> SimControl
    Inspector --> SimState
    Inspector --> ConfigService
    Timeline  --> Problems
    Timeline  --> BuildLog
    SimControl --> ProgramBuilder
    SimControl --> SimState

    ProgramBuilder --> Interpreter

    Mode  --> Prefs
    ProjectsView  --> ProjectsRepo
    ProjectsRepo  --> AppDbContext
    ProjectFilesRepo --> AppDbContext
    ConfigService --> AppDbContext
    Traductor     --> JSONFiles
    JSONFileReader --> JSONFiles
    AppDbContext  --> SQLite

    InMemLog -.->|captures ILogger writes| AppLog
    Logs     --> AppLog
```
### 10.2.bis Version control, samples & feedback (2026-09-23)

New files added in the v1.27.0 batch (all in `Kmila.Shared` unless noted):

*   **Components/VersionControl/SourceControlPanel.razor** — the **Source Control** dock-tab UI: link/create repo, changes list (A/M/D vs. the local snapshot), per-file unified diff, commit → push, pull, history, and the per-project auto-commit toggle. Gated on GitHub sign-in and hidden in the WASM demo.
*   **Services/VersionControl/IProjectVersionControl.cs + ProjectVersionControl.cs** — the home-grown VC engine: status/diff (offline, vs. `VcSnapshotFile`), `CommitAndPushAsync` (uploads only changed blobs; full working set defines the tree), `PullAsync` (fast-forward; conflict-guarded), history, link/unlink, `TryAutoCommitAsync`.
*   **Services/VersionControl/GitHubRemote.cs** — thin GitHub Git Data API layer (blobs → trees → commits → refs, list-commits, create/list repos), all calls routed through `GitHubAuth.SendApiAsync` so the token never leaves `GitHubAuth`.
*   **Models/VersionControl/{VcProjectLink, VcSnapshotFile, VcTypes}.cs** — the two SQLite tables (see §9) + the shared result/status/commit records.
*   **GitHubAuth.cs** (extended) — `internal SendApiAsync` authed-request seam + dynamic OAuth scope (`GetPrivateScopeAsync`/`SetPrivateScopeAsync`, `public_repo` ↔ `repo`).
*   **Services/UserSampleService.cs + Models/UserSample.cs + Modals/ImportModeModal.razor + Models/ImportModeResult.cs** — import-as-sample: the mode chooser (raw project vs. gallery sample) and the writable user-sample store surfaced in the Examples gallery (`ProjectsView`).
*   **Pages/ProjectsView.Counters.cs** — the two built-in counter samples (`contador_9`, `contador_9999`): VHDL + raw `.kviz` wiring + testbench, injected via `ExampleDef.ExtraFiles`.
*   **Components/SatisfactionPrompt.razor** — the occasional survey invite (mounted in `AppShell`); links out to `/satisfaction`; flags persisted in `AppSettings`.
*   **FeedbackHelper.cs** (extended) — `BuildKmilaReportUrl` (real `kmila.com.mx/bug-report` contract), `SatisfactionUrl`, `DownloadUrl` (all language-aware).
*   **ProgramBuilder.cs** (extended) — `RunTestbenchAsync` + `OnReport` for Workbench mode (reuses `SourceElaborator`/`HeadlessSimulator`; the port-moment path is unchanged).

### 10.3 Component Interactions

The core Build → Run loop since UI1. `EditorTopBar` (Simulate, F5) and the rail's run indicator only ask; `Editor` decides what runs (the Visual view, the testbench or the design with its port moments); `SimulationControl` is the one place that builds, starts, pauses and stops, and `SimulationParameters`, `ProblemsList`, `BuildLog` and `EditorUiState` are the shared state every part re-renders from.

```mermaid
sequenceDiagram
    participant User
    participant Bar as EditorTopBar
    participant Editor
    participant Ctl as SimulationControl
    participant Sim as SimulationParameters
    participant PL as ProblemsList
    participant UI as EditorUiState
    participant PB as ProgramBuilder

    User->>Bar: Simulate (F5)
    Bar->>Editor: OnRun
    alt no target FPGA
        Editor->>User: toast «needs an FPGA» + opens the FPGA drawer
    else
        Editor->>Ctl: PrepareRunAsync(project, files)
        Editor->>Ctl: NeedsBuild(target)?
        opt needs a build
            Editor->>Ctl: BuildAsync(target)
            Ctl->>Sim: SetState(Building)
            Ctl->>PB: BuildAsync(target)
            Ctl->>PL: Refresh()
            alt build OK
                Ctl->>Sim: SetState(BuiltOk)
            else build failed
                Ctl->>Sim: SetState(BuildError)
                Note over PL,UI: The timeline's problems chip and the Problems tab<br/>show each error with file:line:col (Advanced).
            end
        end
        Editor->>UI: ShowTab(Waves)
        Editor->>Ctl: StartAsync(projectId, basePath)
        Ctl->>Sim: SetState(Running)
        loop while running
            PB-->>Sim: progress
        end
        PB-->>Editor: completed (waveform)
        Ctl->>Sim: SetState(Complete)
    end

    Note over Bar,Sim: The bar re-renders off Sim.State: Simulate → Building… → Stop → Simulate.
```

Pause, resume and stop go through the same service from the timeline's header or the rail:

```mermaid
sequenceDiagram
    participant User
    participant TL as EditorTimeline / AppRail
    participant Ctl as SimulationControl
    participant Sim as SimulationParameters

    User->>TL: Pause
    TL->>Ctl: Pause()
    Ctl->>Sim: SetState(Paused)
    User->>TL: Resume
    TL->>Ctl: Resume()
    Ctl->>Sim: SetState(Running)
    User->>TL: Stop (or the bar's Stop)
    TL->>Ctl: Stop()
    Ctl->>Sim: SetState(Complete)
```

## 11. Implementation Details

### 11.1 File System Abstraction

The application implements platform-specific file handling through an abstraction layer:

```csharp
public interface IFileSystem
{
    Task<string> ReadFileAsync(string path);
    Task WriteFileAsync(string path, string content);
    Task<IEnumerable<string>> GetFilesAsync(string directory);
    bool FileExists(string path);
}
```

*   **Desktop (Windows/macOS)**: Direct file system access
*   **Mobile (iOS/Android)**: Secure storage and document picker
*   **Web (Linux/Browser)**: IndexedDB via JavaScript interop

### 11.2 Performance Optimization

#### Memory Management
*   Token pooling to reduce GC pressure
*   Lazy AST node creation
*   String interning for identifiers
*   Expression result caching
*   Delta compression for state storage

#### Platform-Specific Optimizations
*   **Desktop**: Parallel processing for multiple VHDL processes
*   **Mobile**: Memory-efficient single-threaded execution with UI yielding
*   **Web**: Web Workers via JavaScript interop for background processing

### 11.3 Simulation Time (important note)

> **Since v3.2.3 there is no simulation tick.** Time is exact in
> **femtoseconds**: the engine's time key is `SimTime` (instant in fs, delta),
> a run lasts `SimulationConfig.DurationFs`, clocks toggle every
> `ClockConfig.HalfPeriodFs` and stimuli land at `StimulusEvent.AtFs`. Every
> delay — static or read at run time — lands on its exact instant; a
> `wait for` of 0 resumes on the next delta. The runner is event-driven (it
> jumps to the next event), so a run costs its events, not its length. The
> waveform viewer draws in whole ns (`WaveformData.NsAt`); the VCD/API/CLI
> output is exact (`1ps`, or `1fs` when an instant is not a whole ps).

The old **Settings → Simulation → Tick resolution** preference (v3.2.0–v3.2.2:
a tick narrowed to the design's delays) is gone. For compatibility the API's
`tickResNs`, the CLI's `--tick-res-ns` and `kmila.json`'s `tickResNs` are still
accepted, ignored, and answered with an obsolete warning; the API and the CLI's
JSON report `durationFs`.

Saved runs from before keep loading: `WaveformData` JSON with `TotalTicks` +
`TickFs` (v3.2.0–v3.2.2) or `TotalTicks` + `TimescaleNs` (before v3.2.0) is
converted to `TotalFs` when read.

Visual Run keeps its own frame step: each frame advances the engine 10 ns
(`VisualRunCoordinator.FrameStepFs`); the auto clock toggles every 8 frames.

## 12. Testing Strategy

### Test Coverage Areas

*   **Unit Tests**: Tokenizer, Parser, Interpreter, Expression Evaluator
*   **Integration Tests**: Parser-Interpreter, TimeMachine, Input Manager integration
*   **E2E Tests**: Full simulation workflows, UI workflows, platform-specific features
*   **Performance Tests**: Load testing, memory profiling, benchmarks

## 13. Security Considerations

*   **Input Validation**: All VHDL input is sanitized and validated before parsing
*   **Sandboxed Execution**: Simulation runs in isolated context
*   **File System Access**: Limited to project directories
*   **Memory Limits**: Configurable memory caps for simulation states
*   **Cross-Platform Security**:
    *   Desktop: OS-level file permissions
    *   Mobile: App sandboxing and secure storage
    *   Web: Browser sandbox and CORS policies

## 14. Deployment

### CI/CD Pipeline

The application uses GitHub Actions for continuous integration and deployment:

*   **Source Control**: GitHub Repository
*   **CI Pipeline**: .NET Build → Run Tests → Code Analysis
*   **Platform Builds**:
    *   Windows MSI
    *   macOS DMG
    *   Android APK/AAB
    *   iOS IPA
    *   Blazor WASM
*   **Distribution**:
    *   Microsoft Store (Windows)
    *   Apple App Store (macOS/iOS)
    *   Google Play Store (Android)
    *   Web Hosting (Linux/Browser)
    *   GitHub Releases (Direct downloads)

### Build & Self-Host (Web)

The web version is `App/Kmila/Kmila.Web` (Blazor Server, .NET 10). Kmila's code is split across **6 git
repos** — `Kmila`, `Interpreter`, `Parser`, `Debugger`, `LibraryCompiler`, `TimeMachine` — so a single
clone can't be built; they must sit side-by-side in one workspace (see [Manual](#option-b--manual)).
You can build **the easy way** ([scripts](#option-a--one-command-scripts)) or **by hand**
([manual](#option-b--manual)); both are below, plus a [config reference](#configuration--data) and
[troubleshooting](#troubleshooting).

Two build methods everywhere: **native** (`dotnet publish` → run with the .NET runtime) or **Docker**
(a container image). Pick native if you have/ want .NET on the host; Docker if you'd rather not.

#### Prerequisites

| For | Install |
|---|---|
| **git** (always) | `apt install git` · `dnf install git` · `brew install git` · [git-scm.com](https://git-scm.com) |
| **Native build** | **.NET 10 SDK** — [dotnet.microsoft.com/download](https://dotnet.microsoft.com/download) · macOS `brew install dotnet-sdk` · Linux `curl -fsSL https://dot.net/v1/dotnet-install.sh \| bash -s -- --channel 10.0` (needs `libicu`) |
| **Docker build** | **Docker + Compose** — [docs.docker.com/get-docker](https://docs.docker.com/get-docker/) · Linux `curl -fsSL https://get.docker.com \| sh` |

**Repo source.** The default clone base is `https://github.com/Kmila9s/<repo>.git`. While those mirrors
are private, point the tooling at another source with the `KMILA_REPO_BASE` env var — e.g. an SSH base
`ssh://git@host:port/kmila-9s` (it's joined with `/<Repo>.git`).

#### Option A — one-command scripts

The scripts (in this directory) clone all 6 repos into a self-contained workspace
(default `~/Downloads/kmila-build`), force `net10.0`, and build. Nothing else on your machine is touched.

```bash
# macOS / Linux / Windows (Git Bash or WSL)
./build.sh                 # native: dotnet publish  (needs the .NET 10 SDK)
./build.sh --docker        # build the Docker image   (needs Docker)
./build.sh --native --run  # build, then start on http://localhost:8080
# options: --workdir <dir>  --port <n>  --branch <b>   (env: KMILA_REPO_BASE)
```
```powershell
# Windows (native PowerShell)
./build.ps1                 # -Mode native (default) | -Mode docker ; -Run ; -WorkDir ; -Port
```

**Linux install as a service.** `install.sh` (run with `sudo`) detects the distro, installs the .NET 10
SDK (or Docker for `--docker`), builds, and registers a **systemd** service on `:8080`:

```bash
sudo ./install.sh                # native + systemd service (default)
sudo ./install.sh --docker       # Docker container instead
sudo ./install.sh --no-service   # install deps + build only
# → http://<host>:8080 ; manage with: systemctl {status|restart|stop} kmila
```

#### Option B — manual

If you'd rather not use the scripts, here is exactly what they do.

**1. Get the code — into the required layout.** Every project must sit at the workspace root, and the
`Kmila` repo specifically at `App/Kmila` (its projects reference the siblings via `../../../<name>`):

```bash
mkdir kmila-build && cd kmila-build
for r in Interpreter Parser Debugger LibraryCompiler TimeMachine; do
  git clone https://github.com/Kmila9s/$r.git "$r"
done
git clone https://github.com/Kmila9s/Kmila.git App/Kmila
```
Resulting layout: `kmila-build/{Interpreter, Parser, Debugger, LibraryCompiler, TimeMachine, App/Kmila}`.

**2a. Build & run — native.** The libraries multi-target the MAUI heads
(`net10.0;net10.0-android;net10.0-ios;net10.0-maccatalyst`); forcing `net10.0` skips them so **no MAUI
workload is required** (and `ios`/`maccatalyst` can't build off macOS anyway). Publish the **`.csproj`**,
never a `.sln` (the sln pulls in the MAUI app head):

```bash
dotnet publish App/Kmila/Kmila.Web/Kmila.Web.csproj \
  -c Release -f net10.0 -p:TargetFrameworks=net10.0 -o publish
ASPNETCORE_URLS=http://+:8080 dotnet publish/Kmila.Web.dll   # → http://localhost:8080
```

**2b. Build & run — Docker.** The build context must be the workspace root (it holds `App/Kmila` + the
siblings). Stage the recipe from `deploy/`, then build & run:

```bash
cp App/Kmila/deploy/Dockerfile App/Kmila/deploy/.dockerignore App/Kmila/deploy/docker-compose.yml .
docker build -t kmila-web .
docker compose up -d          # → http://localhost:8080  (logs: docker compose logs -f)
docker compose down           # stop (data kept) ;  down -v to also wipe the volume
```

**3. Run as a systemd service (Linux, manual).** This is what `install.sh` automates after the native
publish above:

```bash
sudo useradd --system --home-dir /var/lib/kmila --create-home --shell /usr/sbin/nologin kmila
sudo mkdir -p /opt/kmila /var/lib/kmila/.config
sudo cp -a publish/. /opt/kmila/
sudo chown -R kmila:kmila /opt/kmila /var/lib/kmila
sudo sed "s#__DOTNET__#$(command -v dotnet)#" App/Kmila/deploy/kmila.service \
  | sudo tee /etc/systemd/system/kmila.service >/dev/null
sudo systemctl daemon-reload && sudo systemctl enable --now kmila
# logs: journalctl -u kmila -f
```

#### Configuration & data

- **Port / binding:** `ASPNETCORE_URLS` (e.g. `http://+:8080`). Docker maps it via the compose `ports:`.
- **Where data lives** (SQLite DB, imported FPGA/dictionary/library packs, compiled-library cache):
  - **native:** under `SpecialFolder.ApplicationData/KmilaData` — Linux `~/.config/KmilaData`,
    macOS `~/Library/Application Support/KmilaData`, Windows `%APPDATA%\KmilaData`; plus the API sandbox
    at `~/.kmila`. Relocate by setting `HOME` / `XDG_CONFIG_HOME` (the systemd unit points them at
    `/var/lib/kmila`).
  - **Docker:** everything under the named **`kmila-data`** volume at `/data`. Survives restarts /
    rebuilds / `down`; wipe with `docker compose down -v`.
- **Behind HTTPS.** Blazor Server needs a persistent WebSocket (SignalR) connection, so any reverse
  proxy **must allow WebSocket upgrades**. Terminate TLS at the proxy (a commented Caddy service is in
  `deploy/docker-compose.yml`), set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`, and drop the public
  `8080:8080` mapping so only the proxy is exposed.
- **Container internals:** `App/Kmila/deploy/` holds the multi-stage `Dockerfile`
  (`dotnet/sdk:10.0` → `dotnet/aspnet:10.0`), `docker-compose.yml`, `.dockerignore`, and `kmila.service`.

#### Troubleshooting

- **`NETSDK1147 … workloads must be installed: android` (or ios/maccatalyst)** — you didn't force a
  single framework. Add `-f net10.0 -p:TargetFrameworks=net10.0` to `dotnet publish` (the scripts +
  Dockerfile already do). Never publish the `.sln`.
- **Docker: `Access to the path '/app/KmilaData' is denied`** — `GetFolderPath(ApplicationData)`
  returns empty until its dir exists; the `deploy/Dockerfile` entrypoint pre-creates `$XDG_CONFIG_HOME`.
  Only relevant if you hand-roll your own image.
- **Clone fails / asks for credentials** — the GitHub mirrors are private until published; use
  `KMILA_REPO_BASE` to point at a source you can reach, or add credentials.
- **Port already in use** — change `ASPNETCORE_URLS` / `--port` (native) or the compose `ports:` mapping.
- **Blank page / disconnects behind a proxy** — the proxy is dropping WebSockets; enable WS upgrades and
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`.

> Verified 2026-09-21: `build.sh --native` (clone → publish → HTTP 200) and `--docker` (image build) on
> macOS/arm64; `install.sh --native` end-to-end on a clean `ubuntu:24.04` container (apt + .NET 10 SDK via
> `dotnet-install.sh` + publish). Docker image ≈ 571 MB.

## 15. Project Structure
```markdown

### Kmila.Shared
├── Components/
│   ├── BlockEditor.razor
│   ├── EditorTabStrip.razor
│   ├── ExamplesGallery.razor
│   ├── ExecutionPlayer.razor
│   ├── FilesCard.razor
│   ├── FlowDiagramViewer.razor
│   ├── FsmAnimator.razor
│   ├── GateAnimator.razor
│   ├── KmilaTextSizeSwitcher.razor
│   ├── KmilaThemeSwitcher.razor
│   ├── KmilaToastHost.razor
│   ├── KmilaTooltip.razor
│   ├── LanguageChanger.razor
│   ├── LearnCard.razor
│   ├── LearnContinue.razor
│   ├── LessonFrame.razor
│   ├── LessonIndex.razor
│   ├── LessonTryPanel.razor
│   ├── NewProjectGallery.razor
│   ├── OutputPanel.razor
│   ├── PortMomentInput.razor
│   ├── PortsPanel.razor
│   ├── ProgressMeter.razor
│   ├── ProjectBundleImport.razor
│   ├── QuizletPanel.razor
│   ├── ReadingModeSwitch.razor
│   ├── RunsPanel.razor
│   ├── SatisfactionPrompt.razor
│   ├── SchematicViewer.razor
│   ├── SourcesList.razor         (+ SourcesList.razor.css)
│   ├── WavePreview.razor
│   ├── WaveStylePicker.razor
│   ├── WaveformViewer.razor
│   ├── EditorParts/
│   │   ├── BreakpointsPanel.razor        CircuitView.razor
│   │   ├── DesignTree.razor              EditorInspector.razor
│   │   ├── EditorTimeline.razor          EditorTopBar.razor
│   │   ├── ProjectDetails.razor          ReplayTransport.razor
│   │   ├── SavedConfigurations.razor     ShortcutsList.razor
│   │   ├── SignalCard.razor              SignalSummary.razor
│   │   ├── SimSettings.razor             TransportBar.razor
│   ├── Schematic/
│   │   ├── AnnotationSkins.cs            BlockSkins.cs
│   │   ├── GateGlyphs.cs                 SchematicCellSizing.cs
│   ├── Ui/
│   │   ├── FpgaPicker.razor              KChip.razor
│   │   ├── KDrawer.razor                 KEmptyState.razor
│   │   ├── KHint.razor                   KMenu.razor
│   │   ├── KMenuItem.razor               KMenuSeparator.razor
│   │   ├── KOption.cs                    KPageBar.razor
│   │   ├── KPopover.razor                KSegVariant.cs
│   │   ├── KSegmented.razor              KSwitch.razor
│   │   ├── LanguageMenuItems.razor
│   └── VisualRun/
│       ├── ButtonWidget.razor            BuzzerWidget.razor
│       ├── DotMatrixDisplayWidget.razor  KeypadWidget.razor
│       ├── LcdWidget.razor               LedArrayWidget.razor
│       ├── LedMatrixWidget.razor         LedWidget.razor
│       ├── MultiSwitchWidget.razor       RgbMatrixWidget.razor
│       ├── SevenSegmentBankWidget.razor  SevenSegmentWidget.razor
│       ├── StepperWidget.razor           SwitchWidget.razor
│       ├── VisualCanvas.razor            VisualInspector.razor
│       ├── VisualPanel.razor             WidgetPalette.razor
│       ├── WidgetSettings.razor          WidgetWiring.razor
├── Data/
│   └── ApplicationDbContext.cs
├── Interfaces/
│   ├── IRepository.cs
│   └── IJsonFileReader.cs
├── Layout/
│   ├── AccountMenu.razor
│   ├── AppRail.razor
│   └── AppShell.razor
├── Models/
│   ├── AppSettings.cs
│   ├── Concept.cs
│   ├── ConceptExercise.cs
│   ├── EditorPaneState.cs
│   ├── EditorSession.cs
│   ├── ExecutionTimeline.cs
│   ├── FPGA.cs  FPGAResources.cs  FPGAClocking.cs  FPGAPower.cs  FPGAsIO.cs
│   ├── FsmAnimation.cs
│   ├── GateAnimation.cs
│   ├── KmilaConfiguration.cs
│   ├── Lesson.cs
│   ├── PortMoment.cs
│   ├── Project.cs
│   ├── ProjectFile.cs
│   ├── SchematicColourPalette.cs
│   ├── SchematicExportRequest.cs
│   ├── SelectedFPGA.cs
│   ├── SimulationSnapshot.cs
│   ├── Source.cs
│   ├── TimeScale.cs
│   ├── ToastMessages.cs
│   ├── WaveformData.cs
│   ├── WaveformExportRequest.cs
│   ├── Practice/
│   │   ├── PracticeModels.cs
│   │   ├── PracticeDbEntities.cs
│   │   └── PracticeSessionExportRequest.cs
│   └── Schematic/
│       └── GateDocumentation.cs
├── Pages/
│   ├── Concepts.razor
│   ├── ConceptView.razor
│   ├── ConceptExerciseView.razor
│   ├── Editor.razor  (+ Editor.razor.css)
│   ├── Home.razor
│   ├── Learn.razor
│   ├── LessonView.razor
│   ├── Logs.razor
│   ├── Practice.razor
│   ├── PracticeView.razor
│   ├── Privacy.razor
│   ├── ProjectsView.razor
│   ├── Settings.razor
│   ├── Sources.razor
│   ├── Visual.razor
│   └── Visual.razor
├── Repositories/
│   ├── Projects.cs
│   ├── ProjectFiles.cs
│   └── JSONFileReader.cs
├── Services/
│   ├── AppLogStore.cs
│   ├── AutoErrorReporter.cs
│   ├── BlockProgram.cs
│   ├── BuildLog.cs
│   ├── ConceptCatalog.cs
│   ├── ConceptProgressStore.cs
│   ├── ConfigurationService.cs
│   ├── ConsoleToLoggerWriter.cs
│   ├── Curriculum.cs
│   ├── EditorSessionStore.cs
│   ├── FeedbackHelper.cs
│   ├── FileSystemBlobStore.cs
│   ├── GitHubAuth.cs
│   ├── IFormFactor.cs
│   ├── InMemoryLoggerProvider.cs
│   ├── ISimEndNotifier.cs        (WebSimEndNotifier.cs)
│   ├── KmilaToastService.cs
│   ├── LessonCatalog.cs
│   ├── LessonProgressStore.cs
│   ├── LibraryCompilerFactory.cs
│   ├── MarkdownRenderer.cs
│   ├── PlantUmlFlowEmitter.cs
│   ├── ProgramBuilder.cs
│   ├── ProjectBundleService.cs
│   ├── ProjectTemplateService.cs
│   ├── RecentProjectsTracker.cs
│   ├── ReplayBuilder.cs          ReplayState.cs
│   ├── SchematicExporter.cs      SchematicSimplifier.cs
│   ├── SignalCursorBus.cs
│   ├── SimulationCoordinator.cs
│   ├── SimulationParameters.cs
│   ├── SimulationSnapshotStore.cs
│   ├── SourceCatalogService.cs
│   ├── StimulusBuilder.cs
│   ├── TimelineRunner.cs
│   ├── TourCatalog.cs
│   ├── Traductor.cs
│   ├── UserAssetStore.cs
│   ├── VhdlBlockBuilder.cs       VhdlBlockEmitter.cs
│   ├── WaveformExporter.cs
│   ├── Api/                      (headless /api/v1 surface)
│   │   ├── HeadlessSimulator.cs
│   │   ├── ILocalApiHost.cs
│   │   ├── LocalApiTokenProvider.cs
│   │   ├── SandboxJanitor.cs     SandboxProjectStore.cs
│   │   ├── SimulationApiEndpoints.cs
│   │   ├── SimulationApiHandlers.cs
│   │   └── SimulationApiModels.cs
│   ├── Export/
│   │   └── IFileExportService.cs
│   ├── Practice/                 (in-process auto-grader)
│   │   ├── PracticeCatalog.cs
│   │   ├── PracticeEvaluator.cs
│   │   ├── PracticeAttemptStore.cs
│   │   ├── PracticeSessionExportService.cs
│   │   └── LineDiff.cs
│   ├── Ui/                       (UI1 interface services)
│   │   ├── EditorSelection.cs
│   │   ├── EditorUiState.cs
│   │   ├── FpgaChoice.cs
│   │   ├── LanguageChoice.cs
│   │   ├── ProblemsList.cs
│   │   ├── ProjectOrder.cs
│   │   ├── ReadingModeState.cs
│   │   ├── RelativeDate.cs
│   │   ├── SimulationConfigurations.cs
│   │   ├── SimulationControl.cs
│   │   ├── ThemeState.cs
│   │   ├── UiModeState.cs
│   │   ├── UiServiceCollectionExtensions.cs
│   │   ├── UserPreferences.cs
│   │   └── WaveStyleState.cs
│   └── VisualRun/
│       ├── VisualRunCoordinator.cs
│       ├── InputStateMap.cs
│       ├── FrameRing.cs
│       ├── KvizDoc.cs
│       ├── KvizWidgetCatalog.cs
│       ├── SliceHelper.cs
│       └── VisualSpeed.cs
├── Modals/
│   ├── CreateFileModal.razor
│   ├── ExportPracticeSessionModal.razor
│   ├── ExportSchematicModal.razor
│   ├── ExportWaveformModal.razor
│   ├── FileDetailsModal.razor
│   ├── GitHubLoginModal.razor
│   ├── ImportModeModal.razor
│   └── MarkdownModal.razor
├── Assets/
│   └── CapstoneCalc/*.vhd        (embedded example, loaded via manifest resource)
└── wwwroot/
    ├── api-docs/index.html       (vendored Swagger UI shim)
    ├── openapi/v1.json           (committed /api/v1 OpenAPI snapshot)
    ├── css/
    │   ├── tokens.css            (design tokens: palette, spacing, typography)
    │   └── pages.css             (non-scoped page + component styles)
    ├── js/
    │   ├── vhdl.js               (Monaco Monarch tokenizer + 6 providers)
    │   ├── kmila-blocks.js       (in-house block-editor DOM engine)
    │   ├── kmila-blocks-vhdl.js  (VHDL block definitions)
    │   ├── kmila-exec-sim.js     (Concepts block-exercise interpreter + block-label i18n hook)
    │   └── vhdl-data/            (per-language keyword/IEEE docs, 7 files)
    ├── Concepts/                 (concept content: en/es/fr/de/ch/jp/ar + exercises + manifest.json)
    ├── anatomia/                 (interactive isometric figures embedded in /concepts lessons via iframe)
    ├── Learn/                    (lesson content per language + manifest.json)
    ├── Data/                     (sources.json — Data Sources / bibliography)
    ├── Practice/                 (m1-from-zero / m2-fix-bug / m3-fill-gap + manifest.json)
    ├── Templates/                (academic · counter · empty · fsm · library + manifest.json)
    ├── Devices/                  (34 FPGA device JSON specs)
    └── Dictionaries/
        ├── en.json (English)   es.json (Spanish)   fr.json (French)
        ├── de.json (German)    ch.json (Chinese)   jp.json (Japanese)
        └── ar.json (Arabic)
```

## 16. Documentation Status

### Overview

The Kmila-9s codebase maintains comprehensive XML documentation for all public APIs. As of the latest review (April 2026), **100% of files have complete XML documentation** covering all public methods, properties, and classes.

### Fully Documented Components

All areas of the codebase now have complete XML documentation:

#### Components
*   **Layout** — `AppShell`, `AppRail`, `AccountMenu`.
*   **Primitives (`Components/Ui/`)** — `KPageBar`, `KDrawer`, `KPopover`, `KMenu`, `KMenuItem`, `KMenuSeparator`, `KSegmented`, `KSwitch`, `KChip`, `KEmptyState`, `KHint`, `FpgaPicker`, `LanguageMenuItems`.
*   **Editor parts (`Components/EditorParts/`)** — `EditorTopBar`, `DesignTree`, `EditorInspector`, `EditorTimeline`, `CircuitView`, `SimSettings`, `SavedConfigurations`, `BreakpointsPanel`, `ReplayTransport`, `TransportBar`, `SignalSummary`, `SignalCard`, `ProjectDetails`, `ShortcutsList`.
*   **FilesCard.razor** - Project-files tree with rename/delete kebab menu.
*   **OutputPanel.razor** - The timeline's Output tab; ARIA live region over `BuildLog`.
*   **PortMomentInput.razor** / **PortsPanel.razor** - Per-IN-port timeline editor and the inspector's Stimuli section.
*   **RunsPanel.razor** - Saved runs in the timeline's runs picker.
*   **WaveformViewer.razor** - Inline-SVG waveform renderer; geometry in `WaveTraceGeometry`, Kmila or Classic style. See [`Documentacion/CHANGELOG_waveform_overhaul_2026-05-22.md`](../../../Documentacion/CHANGELOG_waveform_overhaul_2026-05-22.md).
*   **ExamplesGallery**, **NewProjectGallery**, **ProjectBundleImport**, **LearnCard**, **LearnContinue**, **LessonFrame**, **LessonIndex**, **LessonTryPanel**, **ProgressMeter**, **ReadingModeSwitch**, **WavePreview**, **WaveStylePicker** - see §10.1.

#### Pages
*   **Editor.razor** - Workbench page; see §10.1.
*   **Home.razor** - Inicio: first use, «Continue», recent projects, launcher (Advanced).
*   **Logs.razor** - Live viewer over `AppLogStore` with search / level filter / follow.
*   **ProjectsView.razor** - Project list, last opened first, ⋯ menu per row.
*   **Settings.razor** - Preference cards (appearance, mode, editor, simulation, packages, privacy, logs, about).

#### Modals
*   **CreateFileModal.razor** - File creation modal.
*   **MarkdownModal.razor** - Markdown file viewer triggered on Build against `.md`.
*   **ImportModeModal.razor** - Import a package as a project or as a sample.

#### Models
*   **Project.cs** - Project entity
*   **ProjectFile.cs** - Project file entity
*   **PortMoment.cs** - Simulation port timing model
*   **TimeScale.cs** - Simulation time scale enum
*   **ToastMessages.cs** - Toast notification utilities
*   **SelectedFPGA.cs** - FPGA selection state management
*   **FPGA.cs** - Main FPGA device model with comprehensive specifications
*   **FPGAResources.cs** - FPGA resource specifications (Logic Units, Memory, DSP, Registers)
*   **FPGAClocking.cs** - FPGA clocking specifications (PLL, DCM/MMCM)
*   **FPGAPower.cs** - FPGA power specifications (Core voltage)
*   **FPGAsIO.cs** - FPGA I/O specifications (User I/O, Banks, Standards)
*   **KmilaConfiguration.cs** - Simulation configuration model with FPGAConfiguration, TimeConfiguration, PortMomentConfiguration

#### Services & Repositories
*   **ProgramBuilder.cs** - Orchestrates VHDL simulation lifecycle; accepts both `.vhd` and `.vhdl`.
*   **ConfigurationService.cs** - Named-config save/load/delete with `OnConfigurationsChanged` event.
*   **Traductor.cs** - 7-language i18n service with optional `ILogger<Traductor>` injection.
*   **IFormFactor.cs** - Form factor abstraction interface.
*   **SimulationParameters.cs** - Simulation state machine (`SimState` enum · time · scale · port moments · `IsDirty`).
*   **Services/Ui/** - UI1 interface services (`UserPreferences`, `ThemeState`, `UiModeState`, `EditorUiState`, `SimulationControl`, …; see §10.2).
*   **BuildLog.cs** - Bounded in-memory build/run log for the timeline's Output tab.
*   **AppLogStore.cs** - Thread-safe ring buffer of `ILogger` writes (backs `/logs`).
*   **InMemoryLoggerProvider.cs** - `ILoggerProvider` wiring `ILogger<T>` calls to `AppLogStore`.
*   **Projects.cs** - Project CRUD; fires `OnListChanged` on create/remove/update.
*   **ProjectFiles.cs** - File CRUD with `RemoveAsync` + `RenameAsync`.
*   **JSONFileReader.cs** - FPGA device JSON reader with optional `ILogger<JSONFileReader>`.

#### Data Layer & Interfaces
*   **ApplicationDbContext.cs** - SQLite database context
*   **IRepository.cs** - Generic repository interface
*   **IJsonFileReader.cs** - JSON file reader interface

#### Layout Components
*   **AppShell.razor** - The frame of every page (rail + page, `main.app-shell__main` scrolls)
*   **AppRail.razor** - The app's one navigation (bottom bar below 48em)
*   **AccountMenu.razor** - Account, language, theme and «About Kmila»

### Code Quality Notes

*   **Traductor.cs** (Kmila.Shared/Services/) - Fully implemented internationalization service supporting 7 languages with reactive event-driven architecture (subscribes to ApplicationDbContext.StaticOnValueChanged), automatic translation reload, and RTL support for Arabic
*   **ProjectFiles.GetByAsync()** and **ProjectFiles.RemoveAsync()** - Currently throw NotImplementedException; documented as such, to be implemented in future releases
*   **IJsonFileReader** - Interface defined with documentation; JSONFileReader provides a more specific implementation

### Documentation Guidelines

When adding new components or modifying existing ones, please follow these guidelines:

1. **Use XML Documentation Comments**: All public classes, methods, properties, and parameters should have `///` comments
2. **Describe Purpose**: Explain what the component does and why it exists
3. **Document Parameters**: Use `<param>` tags for all method parameters
4. **Document Return Values**: Use `<returns>` tags for methods that return values
5. **Add Remarks**: Use `<remarks>` tags to provide additional context and usage notes
6. **Add Examples**: Use `<example>` tags for complex methods where appropriate
7. **Keep it Current**: Update documentation when code changes

### Example Documentation Format

```csharp
/// <summary>
/// Represents a complete FPGA (Field Programmable Gate Array) device specification.
/// This model is deserialized from JSON files containing device specifications
/// from various manufacturers (Xilinx, Altera/Intel, Lattice, etc.).
/// </summary>
/// <remarks>
/// FPGA specifications are loaded from JSON files in the wwwroot/Devices folder
/// and used to validate design resource requirements during simulation.
/// </remarks>
public class FPGA
{
    /// <summary>
    /// Gets or sets the FPGA model identifier.
    /// </summary>
    /// <example>XC6SLX9, EP4CE6, iCE40HX1K, LFE5U-25</example>
    public string Model { get; set; }

    /// <summary>
    /// Gets or sets the FPGA family name.
    /// </summary>
    /// <example>Spartan-6, Cyclone IV E, iCE40, ECP5</example>
    public string Family { get; set; }
}
```

## 17. Contributing

We welcome contributions to Kmila-9s! Please check our GitHub repository for contribution guidelines and open issues.

## 18. License

Kmila-9s is released as free and open-source software. Please refer to the LICENSE file in the repository for specific licensing terms.

## 19. Changelog

### Versions 3.0.1 – 3.0.4 (2026-11-15 → 2026-11-16) — multi-HDL Phase 0

Prepares Kmila for N hardware description languages (VHDL remains the only
one). Every stage was verified against a golden master: SimulatorBench 149/149
with **byte-identical** Kmila VCDs, CLI outputs identical, PracticeValidator
135/135.

*   **v3.0.1 — dead code.** Removed unused members, components
    (`FPGASimpleView`, `EnhancedRangeSlider`, `ResourceProgressBar` + its CSS),
    JS functions and the `NoopSimEndNotifier`; engine repos dropped ~4.9k LOC
    of the never-used `ParseV2` parser stack.
*   **v3.0.2 — `Kmila.Frontend`** (see §7.3). `HeadlessSimulator.RunProjectAsync`
    is now shared by the HTTP API and the CLI; `ProgramBuilder.Parser` became
    `ProgramBuilder.Design` (`DesignResult`) and a testbench run no longer
    replaces it; library/`use` resolution moved to `VhdlLibraryPreparer`;
    `ProjectFiles.GetDiskPath` is public. Fixed: `kmila check` losing lint
    diagnostics on a hard failure, leaked `kmila_tb_*` / `kmila_visual_*` temp
    files, a stale `_elaborated_*` file being picked as entry, and testbench
    runs overwriting the editor's design.
*   **v3.0.3 — registry everywhere.** `FileTypes` replaces four diverging
    extension maps; Editor, CreateFileModal (VHDL's preferred extension is
    `.vhdl`), Settings, UserAssetStore, TUI and `kmila practice` use
    `HdlLanguages`; `/api/v1/simulate` accepts an optional `language`
    (unknown → 422).
*   **v3.0.4 — engine gaps closed** (Parser/Interpreter): underscores in
    bit-string literals (`x"3243_1DAC"`), elaboration of entities closed with
    `end entity;` / `end;` and components declared without `is`. No app-side
    code change.
*   **v3.0.5 — content schema v2.** Practice, Templates and Learn manifests
    carry per-HDL-language `variants` (`HdlVariants<T>`, `ContentSchema`);
    `PracticeExercise.Variants` replaces `SolutionVhdl`/`StarterVhdl` and
    `PracticeEvaluator.GradeAsync` takes the attempt's language; template
    libraries are listed in `libraryFiles` (no more `pkg.vhd` name sniffing);
    package-name detection/slicing moved to `IHdlFrontend`. Session exports
    name attempts with the language's primary extension (`.vhdl`).
*   **v3.0.6 — lint without false positives** (Debugger GAP-LINT-001):
    `kmila check` and the editor's markers no longer warn on multi-line
    statements or nested `end if`/`end process`. `VhdlLibraryPreparer`,
    `VhdlBlockBuilder` and the replay services strip comments through
    `Parser.Models.VhdlText` (a `--` inside a string is no longer a comment).
*   **v3.1.2 — records** (Fase 1, G13/G16): record ports get one stimulus input
    per field (`ci.en`, `ci.mode`, …; enumerations pick a literal) and the
    stimulus builder drives that part of the port (`--stimulus p.lo@0=1`,
    API `portMoments` by field name); the waveform shows one row per record
    field, enumeration values by literal, unconstrained integers as 32 bits.
*   **v3.1.3 — strict parser** (Fase 1, G25–G33): statements GHDL rejects
    (`count <= count + 1; by one`, undeclared procedures, misplaced reserved
    words) are errors with their line in the editor, `kmila check` and the
    API instead of being skipped; labels, exit/next, concurrent assert and
    procedure calls, VHDL-2008 conditional assignments in processes run like
    GHDL; `std.env.stop/finish` end the run early, `severity failure` fails
    it, and textio `writeline(output, …)` lines appear in the output log.
*   **v3.1.4 — elaboration** (Fase 1, G18–G24 + G55–G57): the design is
    analysed like GHDL's work library — the last analysed architecture by
    default, `(arch)`, configuration specifications and declarations (also as the
    top), `component`/`configuration` instances, entity and architecture in
    different files (also in the editor and `kmila check`), and a deterministic
    analysis order (`DiscoverSources`, the API's file order, the CLI's argument
    order). An explicit `--entity`/`entryPoint` that does not exist is an error
    (`cannot find entity or configuration`); an inferred one falls back with a
    warning. Instances inside generates get one copy per iteration; aggregate
    targets `(a, b) <= …` simulate; report/textio text keeps its blanks and
    punctuation. The CLI rejects two sources with the same file name.
*   **v3.1.5 — LRM values** (Fase 1, G39–G42, G46–G49, G58): IEEE 1164
    nine-valued logic (`'X' and '1'` = `X`, `U` propagates, `rising_edge` needs
    `0→1`), numeric_std metavalues (`X` results, GHDL's warnings), VHDL-2008
    `?=`/`??`/reduction/`std_match`, `mod`/`rem`/`abs`, `string`/`character`;
    division by zero and a run-time index out of range stop the run with the
    line. Objects without `:=` start at `T'left` (`'U'`, `integer'left`, the
    first enum literal); port defaults and `open` inputs work. The didactic
    start at 0 is an option: Settings → «Valores iniciales didácticos»,
    `kmila sim --didactic`, API `initialValues`. No synthetic `_clk`: the API
    and CLI declare clocks (`clocks`, `--clock clk:20ns`) and port initial
    values (`portInitials`, `--initial clk=0`); the editor and the practices
    keep proposing the clock-named port. VCDs keep U/X/Z/W/L/H/- and hold one
    settled value per instant.
*   **v3.1.6 — drivers, numbers and time** (Fase 1, G43–G45, G53, G54, G59,
    G62–G81): every process owns a driver per signal (per bit), resolved with
    the IEEE 1164 table (two buffers fighting give `X`, `Z` yields), and two
    drivers on an unresolved type are an error; `transport`, inertial and
    `reject` waveforms with several `after` elements. `inout`/`buffer` ports
    work through instances and as top ports (the stimulus is one more driver;
    the waveform shows the resolved value). Concurrent statements are
    sensitive only to the signals named in their text (not inside called
    functions, like GHDL); `process (all)`. `time` and `now` are real
    (femtoseconds), `wait … until … for`. Vector arithmetic at any width with
    numeric_std widths and sign (`signed`, `resize`, `shift_right`, `abs`),
    `std_logic_signed`/`unsigned` per unit, integer subtype range errors
    (`bound check failure`) with the line. Identifiers are case-insensitive
    everywhere; constants initialised by functions, conditional/selected
    variable assignments, nested aggregate targets, binding with maps,
    `if…elsif…else`/`case` generates, textio input and `T'image` in `report`
    simulate. The waveform cursor shows `Z`/`U` of a scalar `std_logic`.
*   **v3.0.7 — test kit** (Fase 0, 5a): one VCD reader and one waveform
    comparator in `Kmila.Shared/Services/Vcd` (`VcdReader`, `VcdDocument`,
    `WaveformComparer` with the strict bench mode and the `kmila diff` mode)
    replace the CLI's reader and the bench's parser and differ. New
    `Kmila.TestKit` (bench, practice validator, unit tests): GHDL as
    `IReferenceSimulator`, Kmila runners in process and over HTTP
    (`IKmilaRunner`), stimulus from a golden dump, testbench initial values,
    golden hashes. `SharedContentPaths` is the one locator of the bundled
    content. `kmila diff` now matches GHDL's `y[3:0]` with Kmila's `y`, treats
    `q`/`Q` as one signal and fails on a `--signals` name present in neither
    file.
*   **v3.0.8–v3.0.12 — multi-HDL test suites** (Fase 0, 5b–6): multi-variant
    case model and known-gaps ratchet in `Kmila.TestKit`; `SimulatorBench` runs
    the reference sources verbatim (138/149, the rest catalogued);
    `HeadlessRunResult.Config` exposes the executed stimulus configuration and
    the practice oracle replays it in GHDL (`PracticeExercise.GradedInstantsNs`
    is the one rule for graded instants); `ProjectTemplateService.RenderFilesAsync`
    renders a template's files once for project creation and the content tests;
    `SignalDiff.Describe` is the one diff line. CI builds GHDL 6 per job (cached).
    Kmila's VCD output is unchanged.
*   **v3.1.0 — engine errors are visible** (Fase 1, G34–G38): an engine abort
    sets `HeadlessRunResult.EngineError` / `SimulateResponse.error`, makes
    `kmila sim` exit 1 (the partial waveform is still written), is logged in
    red and toasted in the editor (Output tab focused, no "completed" toast),
    and fails the practice grade. `kmila check` and the editor's markers keep
    the real line/column of analysis errors (`Diagnostic.FromAnyException`).

### Version 1.27.0 (2026-09-23)

Additive feature batch. **No simulation-core files changed** — the interpreter, runners, `SourceElaborator`, and parser are untouched; the `FastRunnerEquivalence` guard + **172/172** unit tests stay green.

#### Samples & import
*   **Import-as-sample + user-sample store.** Importing a `.kmila` bundle now opens a mode chooser (`Modals/ImportModeModal.razor`): "raw import" (a new project) or "save as sample" (title/icon/description). Saved samples persist in the new `UserSample` table (`Services/UserSampleService.cs`) and appear in the Examples gallery alongside the built-ins.
*   **Bundle schema v2.** `ProjectBundleService` now serializes/restores `ProjectFile.DirectoryPath`, so a project's subfolder layout survives an export/import round-trip. v1 bundles still import.
*   **Two built-in counter samples** — `contador_9` (single 7-seg) and `contador_9999` (4-digit multiplexed bank), with raw `.kviz` pin wiring, frequency dividers, and pre-loaded testbenches (`Pages/ProjectsView.Counters.cs`; `CLK_FREQ=50` sim-scaled so runs advance at seconds scale).

#### Workbench (VHDL testbench) mode
*   The Ports dock tab gained a per-run **stimulus source** selector — the classic **port-moment timeline** or a **VHDL testbench**. Testbench mode elaborates a `*_tb.vhd` over the design (reusing the interpreter's existing `SourceElaborator`/`HeadlessSimulator` path) and surfaces `report` output in the Output tab. `ProgramBuilder.RunTestbenchAsync` + `OnReport`; selection persists per project (`KMILA_PROJECT_TESTBENCH_{id}`). The port-moment path is byte-for-byte unchanged.

#### Per-project source control (GitHub-backed)
*   New **Source Control** dock tab (`EditorTab.SourceControl`, `Components/VersionControl/SourceControlPanel.razor`): link/create a repo, changes list, per-file unified diff, commit → push, pull (fast-forward), history, and opt-in per-project auto-commit-on-save. Our own VC logic in pure C# over GitHub's **Git Data API** (`Services/VersionControl/*`, `Models/VersionControl/*`) — no native git, no external libs; the token stays inside `GitHubAuth` (new `SendApiAsync` seam). OAuth scope is configurable from Settings (`public_repo` ↔ `repo`). Works on MAUI + Blazor-Server heads; hidden in the WASM demo (CORS). Merge/branches are a deferred future phase.

#### Feedback links (no telemetry)
*   "Report to Kmila servers" (Settings + per-error rows in Logs) opens `kmila.com.mx/bug-report` pre-filled (title/message/category/version/platform/timestamp); an occasional `SatisfactionPrompt` links to `/satisfaction`. Both are browser hand-offs — the app POSTs nothing. `Privacy.razor` updated.

#### WASM demo
*   A **simulation-busy overlay** (`Editor.razor`, gated on `OperatingSystem.IsBrowser()`) explains that the single-threaded browser demo pauses until a run finishes, and links to the desktop app (`/download`). The CSS spinner keeps animating on the compositor thread during the freeze.

#### Misc
*   **Website** button on Home → `https://kmila.com.mx`.

Header stamped **1.27.0 / September 24, 2026**.

---

### Version 1.26.1 (2026-09-21)

#### One-command build & install scripts (new)

*   **`App/Kmila/build.sh`** (macOS/Linux, + Windows Git Bash/WSL) and **`App/Kmila/build.ps1`** (native Windows) clone the 6 repos (`Kmila`, `Interpreter`, `Parser`, `Debugger`, `LibraryCompiler`, `TimeMachine`) into a self-contained workspace (default `~/Downloads/kmila-build`), force `net9.0` across the multi-targeted graph (`-p:TargetFrameworks=net9.0 -f net9.0`, so **no MAUI workload**), and build either `--native` (`dotnet publish`) or `--docker` (image). `--run` starts it on `:8080`. Clone source is `https://github.com/Kmila9s/<repo>.git`, overridable via `KMILA_REPO_BASE`.
*   **`App/Kmila/install.sh`** (Linux, `sudo`) detects the package manager (apt/dnf/pacman/zypper), installs prerequisites — the **.NET 9 SDK** via `dotnet-install.sh` (+ `libicu`) for native, or Docker via `get.docker.com` for `--docker` — runs `build.sh`, and installs a **systemd** unit (`kmila.service`) running as a dedicated `kmila` user on `:8080` (`--no-service` to skip).
*   Container assets consolidated into **`App/Kmila/deploy/`** (`Dockerfile`, `docker-compose.yml`, `.dockerignore`, `kmila.service`) — the single source of truth the scripts stage from.
*   Verified: `build.sh --native` (clone → publish → HTTP 200) and `--docker` on macOS/arm64; `install.sh --native` end-to-end on a clean `ubuntu:24.04` container. Header stamped **1.26.1 / September 21, 2026**.

---

### Version 1.26.0 (2026-09-17)

#### Docker web self-hosting (new)

*   New `Dockerfile`, `docker-compose.yml` and `.dockerignore` at the repo root containerize the Blazor Server web head (`App/Kmila/Kmila.Web`). Multi-stage `dotnet/sdk:9.0` → `dotnet/aspnet:9.0`, publishing the `.csproj` (not the `.sln`), listening on `:8080`.
*   **No MAUI workload:** `Kmila.Shared` + the transitive libs multi-target `net9.0-android/ios/maccatalyst`; the build forces the global MSBuild properties `-p:TargetFrameworks=net9.0 -f net9.0` so only `net9.0` is restored/built (the `ios`/`maccatalyst` TFMs can't even be restored on Linux).
*   **Persistence:** runs as a non-root user with `HOME=/data`; the SQLite DB, user-asset packs, library cache and data-protection keys all live in the named `kmila-data` volume at `/data`. The `ENTRYPOINT` pre-creates `$XDG_CONFIG_HOME` because `Environment.GetFolderPath(ApplicationData)` verifies existence and would otherwise return `""` on a fresh volume (sending the DB to a read-only relative path).
*   Healthcheck (`curl /`) + `restart: unless-stopped`; a commented Caddy reverse-proxy snippet documents the WebSocket/TLS requirement for Blazor Server. See §14.

#### Logic-schematic redesign (display-only)

*   **Group-aware swimlane layout** (`Interpreter/Synthesis/Layout/LayeredLayout.cs`, `groupAware` param + `BandGap`): cells sharing a `Cell.SourceLine` are kept in one contiguous horizontal band, so the viewer's translucent group tints stop overlapping (`Contador_9999`: 51 → **0** overlapping box pairs). Fixes every mode, Naive included.
*   **`SchematicSimplifier.SimplifyNetlist`** (pre-layout, produces a *display* netlist — `Synthesizer.Synthesize` output is untouched): passthrough-BUF elision + constant propagation (literals render as small wire **chips**), then `CollapseCaseCascades` fuses a common-selector `case`'s `EQ` column + `MUX` chain into **one** `ROM_LOOKUP` (all-constant branches — the BCD→7-seg decoder + `anodos`) or an N-way `MUX` (signal branches — the digit select). Counter `if/elsif` logic is left intact. `Contador_9999` clean view: **104 → 34 cells**.
*   **Glyphs** (`Components/Schematic/GateGlyphs.cs`): MUX drawn as the textbook trapezoid (incl. the N-way one), `ROM_LOOKUP` as a memory block with an address divider.
*   **Naive stays byte-for-byte literal** and **simulation output is unchanged** — the schematic netlist is display-only (the Simulator has zero references to `Interpreter.Synthesis`).

#### Mac Catalyst export fix

*   Schematic/report exports were written to the invisible per-app sandbox container. Root cause: `Platforms/MacCatalyst/Entitlements.plist` (declaring `app-sandbox=false`) was never applied. Fix: added `<CodesignEntitlements>` in a maccatalyst `PropertyGroup` in `App/Kmila/Kmila/Kmila.csproj`, and hardened `MauiFileExportService.ResolveDocumentsRoot()` to target `/Users/<UserName>` and reject `/Library/Containers/` paths. Verified the signed `.app` now embeds `app-sandbox=false`. Fixes every export feature (all share `IFileExportService`).
*   Header stamped **1.26.0 / September 17, 2026**.

---

### Version 1.25.0 (2026-08-03)

#### Documentation sync with the v1.25.0 codebase

Documentation-only pass — no source changes. The README had drifted from the shipping code (last structurally stamped v1.19.0). This revision brings the structural sections back into agreement with the `v1.25.0` branch of `Kmila.Shared`. No feature history is fabricated for the intermediate versions; the subsystems below were verified against source and are now documented:

*   **§4 External Dependencies** rewritten to match the real `Kmila.Shared.csproj` `ProjectReference`s — **Debugger · Interpreter · LibraryCompiler** (with **Parser** + **TimeMachine** transitive) — and to add **Interpreter.Synthesis** (schematic/netlist backend) and **LibraryCompiler**.
*   **§3 Key Features** gained bullets for the Concepts track, Practice auto-grading, the Block Editor VHDL round-trip, Step Replay & Runs, the Schematic/Flow/Waveform viewers + exporters, and the local `/api/v1` headless-simulation API + Swagger.
*   **§10.1** now documents the shipping Pages (Learn · LessonView · Concepts · ConceptView · ConceptExerciseView · Practice · PracticeView · Visual · Privacy), Components (BlockEditor · ExecutionPlayer · StepReplayPanel · RunsPanel · FlowDiagramViewer · FsmAnimator · GateAnimator · QuizletPanel · KmilaTooltip/Toast/TextSize · ProfileMenu · the full `Components/VisualRun/` widget set), and all 11 Modals (export modals · TemplateGalleryModal · GitHubLoginModal · VisualWiringModal · FileDetailsModal · …).
*   **§10.2** now documents the missing Services and their subfolders — `Services/Practice/` (PracticeCatalog · PracticeEvaluator · PracticeAttemptStore · PracticeSessionExportService · LineDiff), `Services/Api/` (the `/api/v1` surface + `HeadlessSimulator` + sandbox store/janitor), `Services/Export/`, `Services/VisualRun/` (KvizWidgetCatalog) — plus ReplayBuilder/ReplayState · SimulationCoordinator · TimelineRunner · SchematicExporter/Simplifier · PlantUmlFlowEmitter · ConceptCatalog/ConceptProgressStore · VhdlBlockBuilder/VhdlBlockEmitter/BlockProgram · ProjectTemplateService · TourCatalog · GitHubAuth · LibraryCompilerFactory · FileSystemBlobStore · KmilaToastService. Models gained Concept · ConceptExercise · ExecutionTimeline · SimulationSnapshot · WaveformData · Lesson · Fsm/GateAnimation · EditorSession/PaneState · the `Schematic*` set and `Models/Practice/*`.
*   **§15 Project Structure** tree fully refreshed against the current directory listing.
*   Note: `PracticeValidator` is a **separate** sibling authoring/validation tool; the shipping grader is the in-process `Services/Practice/PracticeEvaluator`.
*   Header stamped **1.25.0 / August 3, 2026**.

---

### Version 1.14.1 (2026-05-01)

#### Documentation Re-alignment

*   **§3 Key Features**: Corrected the dock-tab count (5 → **7**) and listed the actual tabs (Entities · Schematic · Ports · Waveforms · Runs · Files · Output). Added bullets for the new **Schematic** tab (backed by `Interpreter.Synthesis.Synthesizer` + `LayeredLayout`), the **Runs** history tab (backed by `SimulationSnapshotStore`), and the **Lesson mode** pages (`Learn.razor` + `LessonView.razor`).
*   **§3 FPGA Resource Validation**: Fixed the device count from "36" to **34** to match the actual JSON catalogue (`App/Kmila/Kmila.Shared/wwwroot/Devices/`; the stale top-level `App/Kmila/Devices/` copy was removed in v3.2.7) (AMD/Xilinx Spartan-6 + Artix-7, Intel/Altera Cyclone IV E, Lattice iCE40 HX / iCE40 UltraPlus / ECP5).
*   **§10.1 Pages**: Added `Learn.razor` and `LessonView.razor` (lesson mode entry points). Updated the `Editor.razor` description to call out 7 dock tabs.
*   **§10.1 Components**: Added `EditorTabStrip`, `EnhancedRangeSlider`, `RunsPanel`, and `SchematicViewer` (+ `Schematic/` sub-components). Updated the `EditorDock` description to match the current 7-tab layout, the new persisted dock-height, and the `Runs` count pill.
*   **§10.2 Services**: Documented the previously-missing services that landed during the v1.14 cycle — `EditorSessionStore`, `RecentProjectsTracker`, `ProjectBundleService`, `UserAssetStore`, `WaveformExporter`, `SimulationSnapshotStore`, `StimulusBuilder`, `SignalCursorBus`, `MarkdownRenderer`, `LessonCatalog`, `LessonProgressStore`, `AutoErrorReporter`, `FeedbackHelper`, `GitHubAuth`, `ConsoleToLoggerWriter`.
*   **Header**: Bumped version to 1.14.1 and stamped 2026-05-01.
*   No source changes ship with this revision; behaviour is identical to 1.14.0. The doc gap was a backlog of items that landed without companion README updates.

---

### Version 1.14.0 (2026-04-20)

#### UX redesign — tokens, dark mode, workbench editor

*   **Design system.** New `wwwroot/css/tokens.css` defines the full palette (mandatory brand colors preserved: `#475569`, `#64748b`, `#334155`, `#3C82F6`), spacing, typography, shadows, motion; dark-mode resolved via `[data-bs-theme="dark"]`. Blazor-scoped CSS dropped in favor of a single non-scoped `pages.css` so `:has()` ancestor selectors work.
*   **Custom sidebar + topbar.** Replaced BlazorBootstrap `Sidebar2` and the ad-hoc header with a custom `NavMenu.razor` (collapsible rail on desktop, off-canvas drawer on mobile via `SidebarState`) and a `TopBar.razor` with breadcrumbs + FPGA picker + Configurations pill + language + theme popovers.
*   **Workbench editor.** `Editor.razor` is now a single surface — Monaco on top, `RunBar` with a Build → Build OK → Run → Pause → Resume → Complete state machine, `EditorDock` with five tabs (Entities · Ports · Waveforms · Files · Output) + collapse, and a `StatusBar` (file info · build status · resource % · sim state). The `SimulationParametersModal` / `FPGATabContent` / `ConfigTabContent` / `RunTabContent` / `ButtonCollapse` / `BuildProgressDisplay` / `PortMomentExtraInputs` components were removed; their responsibilities moved into the new components + shared state services (`SimulationParameters`, `EditorDockState`, `BuildLog`).
*   **Monaco intelligence.** Rewrote `wwwroot/js/vhdl.js` with six providers — hover, completion, go-to-definition, references, doc symbols, signature help — covering the VHDL keyword set, IEEE packages, and user declarations. Docs translate with the UI language (EN + ES full; other 5 languages stub back to English) via `wwwroot/js/vhdl-data/{lang}.json`.
*   **Pages.** New `Home.razor` (hero + bento grid + closing CTA), `ProjectsView.razor` (responsive card grid + live search + "Try a sample" button creating a ready-to-run 4-bit counter project *and* a matching config), `Settings.razor` (four placeholder cards), `Logs.razor` (live viewer over `AppLogStore` with search / level filter / auto-scroll / pause).
*   **In-app logging.** Every `ILogger<T>` write in the app fans into `AppLogStore` via the new `InMemoryLoggerProvider`, so `/logs` shows real log traffic (critical on mobile / MAUI where there's no console). Migrated remaining `Console.WriteLine` call sites in `Traductor` lambdas (Web + MAUI) to resolved `ILogger` instances at `LogDebug` level.
*   **Data & repositories.** `Projects.cs` now fires `OnListChanged` on every Create / Remove / Update; the sidebar & Projects page subscribe so their lists refresh without polling. `ProjectFiles.cs` got real `RemoveAsync` (disk + DB) and `RenameAsync` (duplicate-name refusal).
*   **Builder.** `ProgramBuilder.cs` now accepts both `.vhd` and `.vhdl` files (prior version strictly required `.vhdl`).
*   **Fixes.** Editor route now fills the viewport via `MainLayout` computing `IsEditorRoute` + a `LocationChanged` subscription toggling `.content--wide` (replaces an unreliable `:has(.editor-page)` trick). Port-moment reactive loop that wiped just-added empty rows resolved by emitting all rows including empties and pre-setting `_appliedInitial` before emit. Sidebar collapse no longer truncates section labels.
*   **Removed files.** `ButtonCollapse.razor(.css)`, `SimulationParametersModal.razor`, `FPGATabContent.razor`, `ConfigTabContent.razor`, `RunTabContent.razor`, `BuildProgressDisplay.razor`, `PortMomentExtraInputs.razor`, `EnhancedRangeSlider.razor`.

### Version 0.15.1 (2026-02-21)

#### Comprehensive Code Documentation

*   **Kmila.Shared Models**: Added XML documentation to all 16 model files (PortMoment, Project, ProjectFile, TimeScale, ToastMessages, FPGA, FPGAResources, FPGAClocking, FPGAPower, FPGAsIO, SelectedFPGA, AppSettings, KmilaConfiguration, WaveformData)
*   **Kmila.Shared Interfaces**: Added XML documentation to IRepository, IJsonFileReader, IFormFactor
*   **Kmila.Shared Services**: Added XML documentation to Traductor, ConfigurationService, StimulusBuilder, ProgramBuilder
*   **Kmila.Shared Repositories**: Added XML documentation to ProjectFiles, Projects, JSONFileReader
*   **Kmila.Shared Data**: Added XML documentation to ApplicationDbContext
*   **Kmila MAUI**: Added XML documentation to App.xaml.cs, MainPage.xaml.cs, MauiProgram.cs, FormFactor.cs, and all platform-specific files
*   **Kmila.Web**: Added XML documentation to Program.cs, FormFactor.cs

---

### Version 0.15.0 (2026-01-17)

#### Configuration Save/Load System (.k-config)

*   **KmilaConfiguration.cs**: New model for simulation configurations:
    *   `KmilaConfiguration` - Main configuration class with version, name, description, timestamps
    *   `FPGAConfiguration` - FPGA settings (model, family, manufacturer, path)
    *   `TimeConfiguration` - Simulation time settings (value, scale)
    *   `PortMomentConfiguration` / `PortMomentValue` - Port input time-value pairs
    *   JSON serialization/deserialization with `ToJson()` and `FromJson()` methods

*   **ConfigurationService.cs**: New service for configuration management:
    *   `SaveConfigurationAsync()` - Save configuration to SQLite database
    *   `LoadConfigurationAsync()` - Load configuration by name
    *   `GetConfigurationNamesAsync()` - List all saved configurations
    *   `DeleteConfigurationAsync()` - Remove configuration from storage
    *   `ExportConfiguration()` - Export to .k-config file (JSON format)
    *   `ImportConfiguration()` - Import from .k-config file content
    *   `GetLastConfigurationAsync()` - Retrieve most recently used configuration

*   **ConfigurationModal.razor**: New UI component for configuration management:
    *   Save current simulation state with name and description
    *   Load previously saved configurations
    *   Export configurations to .k-config files for sharing
    *   Import configurations from .k-config files

#### FPGA Selector Enhancements

*   **SimulationParametersModal.razor**: Added FPGA fallback selector:
    *   Warning card with dropdown when no FPGA is selected in TopBar
    *   Quick "Change" dropdown in FPGA Details card header for easy switching
    *   Integration with ConfigurationModal in the Config tab (collapsible panel)
    *   Methods: `OnFPGASelected()`, `ApplySelectedFPGAAsync()`, `QuickChangeFPGAAsync()`
    *   `OnConfigurationLoadedAsync()` - Applies loaded configuration settings

#### Bug Fixes

*   **TopBar.razor**: Fixed FPGA dropdown not working:
    *   Used local variable capture (`var fpgaItem = fpga;`) for correct closure binding
    *   Used explicit `System.IO.Path.GetFileNameWithoutExtension()` to avoid ambiguity

*   **Editor.razor**: Fixed dark mode issues:
    *   Editor card header: Changed hardcoded gradient to `var(--bs-tertiary-bg)`
    *   Added `FindMainFile()` method to auto-load main.vhd or first .vhd file when project opens

*   **EntityView.razor**: Fixed dark mode for resources tag:
    *   Added `.resource-box` class with CSS variables for proper dark mode support

*   **MarkdownModal.razor**: Fixed dark mode text color:
    *   Changed `bg-light` to `bg-body-tertiary`
    *   Changed heading colors to `var(--bs-heading-color, var(--bs-body-color))`

#### Editor Enhancements

*   **Editor.razor**: Added markdown split view:
    *   `IsMarkdownFile` property detects .md/.markdown files
    *   Split view with Monaco editor on left, live preview on right
    *   Uses `split-editor-container` CSS for 50/50 layout
    *   Real-time markdown rendering as content changes

#### Service Registration

*   **Program.cs (Web)**: Added `ConfigurationService` with scoped lifetime
*   **MauiProgram.cs (MAUI)**: Added `ConfigurationService` with singleton lifetime
*   **_Imports.razor**: Added `@inject ConfigurationService ConfigService`

---

### Version 0.14.2 (2026-01-17)

#### Reactive Language Switching Architecture

*   **ApplicationDbContext.cs**: Added reactive settings event system:
    *   New `StaticOnValueChanged` event fires after `SetSettingAsync` completes
    *   Enables decoupled, event-driven architecture for settings changes
    *   Components can subscribe to react to configuration changes without tight coupling

*   **Traductor.cs**: Implemented reactive language switching:
    *   Subscribes to `ApplicationDbContext.StaticOnValueChanged` in constructor
    *   Automatically reloads translations when language setting changes via storage event
    *   Added `_settingsReader` callback for reading settings from storage during reload
    *   Added `CancellationTokenSource` for proper async operation cancellation
    *   `InitializeAsync` now accepts optional `settingsReader` parameter for reactive updates
    *   Unsubscribes from events and cancels operations in `Dispose()`

*   **LanguageChanger.razor**: Simplified to use reactive architecture:
    *   Removed direct Traductor service calls - now only saves to DB
    *   Removed `IDisposable` implementation and event subscriptions (no longer needed)
    *   UI uses simple Blazor Bootstrap Dropdown with translate icon
    *   Language change flow: Save to DB -> Event fires -> Traductor reloads -> UI refreshes

*   **MainLayout.razor**: Updated to pass settings reader to Traductor:
    *   `Traductor.InitializeAsync` now receives `DbContext.GetSettingAsync` callback
    *   Enables Traductor to read new language value when storage event fires

#### UI Improvements

*   **SimulationParametersModal.razor**: Reorganized into mobile-friendly tab layout:
    *   **FPGA Tab**: FPGA details and resource utilization
    *   **Config Tab**: Time configuration and input port variables
    *   **Run Tab**: Simulation controls and progress display
    *   Uses Blazor Bootstrap `Tabs` with `NavStyle.Pills` for touch-friendly mobile UI
    *   Responsive padding and grid adjustments for all screen sizes
    *   Button labels show icons only on mobile, full text on larger screens

#### Code Quality

*   Added comprehensive XML documentation to all new reactive architecture components
*   Added Razor component documentation comments to LanguageChanger.razor explaining the reactive flow

---

### Version 0.14.1 (2025-12-15)

#### Bug Fixes

*   **MainLayout.razor**: Fixed translation initialization race condition:
    *   Added `_isLoading` state to prevent child components from rendering before translations are loaded
    *   Shows loading spinner while `Traductor.InitializeAsync()` completes
    *   Ensures `Traductor.T()` calls always return actual translations instead of raw keys like `HOME_FEATURE_PROTOTYPING`
    *   Resolves issue where components would display translation keys during initial render

*   **TopBar.razor**: Improved mobile responsiveness:
    *   Replaced invalid `float-begin` class with proper flexbox layout using `d-flex justify-content-between`
    *   Added responsive CSS with breakpoints for small screens (< 576px) and very small screens (< 400px)
    *   FPGA selector button text truncates with ellipsis to prevent overflow on mobile
    *   "Select FPGA:" label hides on very small screens (< 576px), showing only the device name
    *   Dropdown menu constrained to 90vw max-width for mobile viewports
    *   Reduced padding and font sizes on small devices for better fit
    *   Added `GetFPGADisplayName()` helper method with "---" fallback for empty selection
    *   Added translation support using `Traductor.T("TOPBAR_SELECT_FPGA")`

#### Code Quality

*   Added inline `<style>` block in TopBar.razor with scoped CSS for mobile responsiveness
*   Improved code organization with clearer separation of FPGA selector and settings controls

---

### Version 0.14.0 (2025-12-14)

#### Internationalization (i18n) System

*   **Traductor.cs**: Full implementation of the translation service:
    *   Support for 7 languages: English, Spanish, French, German, Chinese, Japanese, Arabic
    *   Event-driven language switching with `OnLangChanged` event
    *   RTL (Right-to-Left) support for Arabic
    *   JSON-based translation dictionaries
    *   Platform-agnostic file loading via dependency injection

*   **LanguageChanger.razor**: New component for language selection:
    *   Dropdown with flag indicators for each language
    *   Active language highlighting
    *   Persists language preference to SQLite database
    *   Proper IDisposable implementation for event cleanup

*   **AppSettings.cs**: New SQLite model for application settings:
    *   Key-value pair storage for settings
    *   Used for language preference persistence
    *   Helper methods in ApplicationDbContext: `GetSettingAsync()`, `SetSettingAsync()`

*   **Translation Dictionaries**: 7 JSON files in `wwwroot/Dictionaries/`:
    *   `en.json` - English (default)
    *   `es.json` - Spanish
    *   `fr.json` - French
    *   `de.json` - German
    *   `ch.json` - Chinese (Simplified)
    *   `jp.json` - Japanese
    *   `ar.json` - Arabic (RTL)

#### UI Components Updated with i18n

*   **MainLayout.razor**: RTL support via `dir` attribute, loads saved language on startup
*   **TopBar.razor**: Added LanguageChanger component next to theme switcher
*   **NavMenu.razor**: Navigation items now use translation keys
*   **Home.razor**: All text content translated
*   **ProjectsView.razor**: Grid headers, buttons, and dialogs translated
*   **ButtonCollapse.razor**: Editor action buttons translated
*   **FilesCard.razor**: File management UI translated
*   **ProjectDetailsModal.razor**: Project creation form translated
*   **CreateFileModal.razor**: File creation form translated

#### Database Schema Updates

*   Added `APP_SETTINGS` table for storing application settings
*   `ApplicationDbContext.InitDBAsync()` now creates the AppSettings table

#### Bug Fixes

*   **Editor.razor**: Fixed BlazorMonaco ambiguous reference error (`Global` now fully qualified as `BlazorMonaco.Editor.Global`)
*   **Editor.razor**: Fixed `OnDidChangeModelContent` event handler (changed from method call to component parameter)

---

### Version 0.13.2 (2025-12-13)

#### UI Branding & Theming

*   **app.css**: Added Kmila color palette CSS variables:
    *   `--kmila-primary`: #475569 (dark slate blue from logo)
    *   `--kmila-primary-light`: #64748b
    *   `--kmila-primary-dark`: #334155
    *   `--kmila-accent`: #3C82F6

*   **Sidebar2 Customization**: Override Blazor Bootstrap default colors:
    *   `.bb-sidebar2-top-row` - Brand header area
    *   `.bb-sidebar2` - Navigation area background
    *   Nav item hover/active states
    *   Badge styling

#### Android App Icon & Splash Screen

*   **appicon.svg**: Updated background color from .NET purple (#512BD4) to Kmila brand blue (#475569)
*   **appiconfg.png**: Added Kmila logo (wolf + waveform) as icon foreground
*   **Splash screen**: Updated to use brand colors

#### MAUI Resource Loading

*   **JSONFileReader.cs**: Rewrote for proper MAUI support:
    *   Added `Func<string, Task<Stream>>` constructor parameter
    *   Uses `FileSystem.OpenAppPackageFileAsync` for bundled FPGA device files
    *   Includes static list of 37 known FPGA devices
    *   Maintains backward compatibility with file system fallback

*   **MauiProgram.cs**: Updated JSONFileReader registration:
    ```csharp
    builder.Services.AddSingleton<JSONFileReader>(provider =>
        new JSONFileReader(path => FileSystem.OpenAppPackageFileAsync(path)));
    ```

---

### Version 0.13.1 (2025-12-13)

#### Android Deployment Fixes

*   **Editor.razor**: Fixed build error `CS4008: Cannot await 'void'` where `ReleaseBuild()` method was incorrectly awaited. This was blocking Android target builds.

*   **MauiProgram.cs**: Added missing service injections for MAUI/Android platform to achieve feature parity with Web deployment:
    *   `IFormFactor` - Device form factor detection (Phone/Tablet/Desktop)
    *   `JSONFileReader` - Reads JSON configuration files for FPGA definitions
    *   `ProgramBuilder` - VHDL program compilation and building service
    *   `SelectedFPGA` - Tracks the currently selected FPGA device state

#### Platform Parity

The following services are now consistently registered across both Web and MAUI platforms:

| Service | Web | MAUI/Android |
|---------|-----|--------------|
| `IFormFactor` | Singleton | Singleton |
| `ApplicationDbContext` | Scoped | Singleton |
| `Projects` | Scoped | Singleton |
| `ProjectFiles` | Scoped | Singleton |
| `JSONFileReader` | Singleton | Singleton |
| `ProgramBuilder` | Singleton | Singleton |
| `SelectedFPGA` | Singleton | Singleton |

---

### Version 0.13.0 (2025-12-13)

#### Documentation Improvements

*   **Traductor.cs**: Added comprehensive XML documentation explaining:
    *   The service's role as a placeholder for future internationalization (i18n) support
    *   Planned features including multi-language support, language detection, and RTL support
    *   Implementation notes for future development
    *   Usage examples for the planned API

*   **README.md**: Added version information, author details, last updated date, and this changelog section

#### Code Quality Notes

The following items remain documented as placeholders or incomplete implementations for future work:

| Item | Status | Notes |
|------|--------|-------|
| `Traductor.cs` | Fully Implemented | Internationalization with 7 languages (see v0.14.0) |
| `ProjectFiles.GetByAsync()` | Not Implemented | Throws `NotImplementedException` |
| `ProjectFiles.RemoveAsync()` | Not Implemented | Throws `NotImplementedException` |
| `IFileSystem` interface | Referenced but not found | Mentioned in docs but implementation details not in shared code |

---

### Version 1.14.0 (2026-04-19)

Large batch release — a single execution sweep that finished every pending
task from the previous month of work. Grouped by theme:

#### Clock system rework

*   **Hybrid default + override.** `Models/FPGAClocking.cs` gained a
    `GetDefaultSimClockMhz()` helper that returns
    `SystemClockMhz ?? min(MaxPllOutputMhz, 100) ?? 50`. This is the value
    the simulator picks up when the user doesn't override.
*   **Per-project override.** `Services/SimulationParameters.cs` exposes
    `ClockOverrideMhz`, `ClockIsCustom`, `SetClockOverride(int?, int)` and
    `GetEffectiveClockMhz(int)`. `Components/RunBar.razor` surfaces the
    value with a reset button and a warning beside the input about
    possible long simulation times / calculation errors, per the user's
    explicit request.
*   **Manual "mark as clock" removed.** `Components/PortMomentInput.razor`
    no longer has the checkbox. Clock detection is automatic on ports
    named `clk` or `clock` and shown with a "System clock" badge. Legacy
    `"CLK"` moments in existing configs are skipped by `StimulusBuilder`
    for backward compat.
*   **Waveform visibility toggle.** `Components/WaveformViewer.razor`
    gained an eye icon that hides / shows the clock trace via
    `IsClockName` — keeps the viewer uncluttered when the user only
    cares about data signals.

#### Parser / editor integration

*   **Structured diagnostics** flowed up from the Parser project into
    `Pages/Editor.razor`. The `PublishDiagnosticsAsync` method maps them
    to Monaco's `setModelMarkers` payload; markers clear on content change
    via the new JS helper `kmilaSetMonacoMarkers`. Both
    `Kmila.Web/Components/App.razor` and `Kmila/wwwroot/index.html` carry
    the helper so Web and MAUI builds behave identically.

#### Execution view polish

*   Run bar, waveforms and status bar were redesigned to match the rest
    of the app's design language. The waveform viewer now uses
    `contain: inline-size` so wide traces clip cleanly inside the dock.

#### Persistence & history

*   **Snapshots + Runs tab.** `Services/SimulationSnapshotStore.cs` stores
    captured runs (metadata in SQLite + inline `WaveformData` JSON). The
    new "Runs" tab in `Components/EditorDock.razor` lists them, with
    `LoadSnapshotAsync` and `OpenCompareAsync` entry points from
    `Pages/Editor.razor`.
*   **Project bundles.** `Services/ProjectBundleService.cs` packs a whole
    project — metadata, files, saved configs, snapshots — into a single
    JSON `.kmila` file for diff-friendly export / import. Wired into
    `Pages/Settings.razor` with a download button and a 50 MB import
    cap. Imports never overwrite: names collide into
    `"(imported)"` / `"(imported N)"`.

#### Dock UX

*   **Drag-to-resize.** `EditorDock.razor` gained a grabber handle that
    sets a CSS variable `--kmila-dock-height`; `EditorDockState.cs`
    stores the height (clamped 200–1200) alongside the active tab and
    collapse state in localStorage.

#### FPGA picker

*   **Manufacturer / family filter.** `Layout/TopBar.razor` preloads a
    `_fpgaMeta` dictionary at init time and exposes manufacturer chips;
    `FilteredFPGAs()` combines text and manufacturer predicates.

#### Learn module

*   **Five new language stubs.** `digital-fundamentals/01-number-systems`
    now has FR / DE / CH / JP / AR translations alongside EN and ES.
*   **Four new modules.** `discrete-math`, `soc`, `pipelining` and
    `verification` were added to `wwwroot/Learn/manifest.json` with
    English first-lesson bodies and Spanish translations. Ordering:
    discrete-math at 0 (Beginner), soc at 11 (Expert), pipelining at 12
    (Expert), verification at 13 (Advanced).
*   **Continue-banner resilience.** The banner no longer crashes when a
    lesson referenced by the last-read pointer has been renamed or
    removed — it now falls back to the module intro.

#### Dead code / build

*   `WaveformData.TimeLabels` generation loop was pruned. The property
    is kept (returning an empty list) so old snapshot JSON still
    deserializes.
*   `<NoWarn>` suppressions added across every csproj (CS1587 / CS1591 /
    CS1570 / CS1573 / CS1574 / CS1998 / CS8602–8625 / CS8892 / CS0219 /
    CS0618 / CS4014 / NETSDK1206). The full Web build now reports **0
    warnings, 0 errors**.

#### Service registrations

*   `Kmila.Web/Program.cs` and the MAUI `Kmila/MauiProgram.cs` register
    `SimulationSnapshotStore` and `ProjectBundleService` as scoped
    services so they resolve against the current circuit's DB context.

---

## 19.bis. Audit diagrams (2026-05-09)

The cross-module audit identified that several App-layer subsystems (Learn,
Practice, EditorDock, Runs/Snapshot) had no visual coverage in TT1, and that the
existing C4 component / persistence / services diagrams were significantly stale.
The blocks below mirror the canonical sources in `Documentacion/TT1/diagrams/`.

### `fig_5_2_c4_contenedores` — Container diagram (updated)

```mermaid
graph TB
    classDef person fill:#08427B,color:#fff,stroke:#08427B,stroke-width:2px
    classDef container fill:#1168BD,color:#fff,stroke:#0E5AA7,stroke-width:2px
    classDef containerDb fill:#1168BD,color:#fff,stroke:#0E5AA7,stroke-width:2px
    classDef external fill:#999999,color:#fff,stroke:#666,stroke-width:2px
    classDef boundary fill:none,stroke:#444,stroke-width:1px,stroke-dasharray: 5 5

    student["<b>&lt;&lt;Person&gt;&gt;</b><br/><b>Estudiante de ISC</b>"]:::person

    subgraph presentacion["Hosts de presentacion"]
        maui["<b>Kmila (MAUI Host)</b><br/>BlazorWebView<br/>DI: Singleton"]:::container
        web["<b>Kmila.Web</b><br/>Blazor Server<br/>DI: Scoped"]:::container
        shared["<b>Kmila.Shared</b><br/>RCL net10.0 + net10.0-android<br/>9 paginas / 25+ servicios /<br/>3 repositorios / 35+ modelos"]:::container
    end

    subgraph motor["Motor de simulacion y analisis"]
        debugger["<b>Debugger</b><br/>Fachada estructural + lint"]:::container
        parser["<b>Parser</b><br/>Tokenizer + delegacion<br/>Entity/Arch/Package"]:::container
        libcomp["<b>LibraryCompiler</b><br/>IEEE + librerias usuario<br/>cache hash"]:::container
        interpreter["<b>Interpreter</b><br/>DeltaCycleEngine + ProcessScheduler<br/>+ SignalScheduler + SignalHistory"]:::container
        tm["<b>TimeMachine</b><br/>Timer step-by-step<br/>(path interactivo)"]:::container
    end

    sqlite[("<b>SQLite</b><br/>Projects, ProjectFiles,<br/>AppSettings,<br/>SimulationSnapshot")]:::containerDb
    fs["<b>Sistema de archivos</b><br/>Archivos .vhd, .kmila,<br/>assets de usuario, cache lib"]:::external

    student --> maui
    student --> web
    maui --> shared
    web --> shared
    shared --> debugger
    debugger --> parser
    shared --> libcomp
    libcomp --> parser
    shared --> interpreter
    shared --> tm
    interpreter --> tm
    shared --> sqlite
    shared --> fs

    class presentacion,motor boundary
```

### `fig_5_3_c4_componentes` — Component diagram (rewritten)

```mermaid
graph TB
    classDef layerPage fill:#08427B,color:#fff
    classDef layerService fill:#1168BD,color:#fff
    classDef layerRepo fill:#438DD5,color:#fff
    classDef external fill:#999,color:#fff

    paginas["<b>12+ Paginas Razor</b><br/>Home · ProjectsView · Editor ·<br/>Learn · LessonView · Concepts · Sources ·<br/>Practice · PracticeView ·<br/>Settings · Logs"]:::layerPage
    componentes["<b>25+ Componentes UI</b><br/>RunBar · EditorDock ·<br/>WaveformViewer · SchematicViewer ·<br/>EntityResourceUsage · 8 modales"]:::layerPage
    servicios["<b>25+ Servicios</b><br/>ProgramBuilder · StimulusBuilder ·<br/>SimulationParameters · ConfigurationService ·<br/>EditorSessionStore · EditorDockState ·<br/>SignalCursorBus · BuildLog · Traductor ·<br/>LessonCatalog · LessonProgressStore ·<br/>SourceCatalogService · Curriculum ·<br/>PracticeCatalog · PracticeEvaluator · PracticeAttemptStore ·<br/>SimulationSnapshotStore · ProjectBundleService ·<br/>UserAssetStore · JSONFileReader · SelectedFPGA ·<br/>SchematicExporter · WaveformExporter ·<br/>AppLogStore · AutoErrorReporter"]:::layerService
    repos["<b>3 Repositorios</b><br/>Projects · ProjectFiles · JSONFileReader"]:::layerRepo
    db[("<b>ApplicationDbContext</b><br/>Projects, ProjectFiles, AppSettings,<br/>SimulationSnapshot;<br/>LessonProgress y PracticeAttempts<br/>via claves prefijadas")]:::layerService

    debugger["Debugger"]:::external
    parser["Parser"]:::external
    libcomp["LibraryCompiler"]:::external
    interpreter["Interpreter"]:::external
    tm["TimeMachine"]:::external

    paginas --> componentes
    paginas --> servicios
    componentes --> servicios
    servicios --> db
    servicios --> repos
    servicios --> debugger
    debugger --> parser
    servicios --> libcomp
    libcomp --> parser
    servicios --> interpreter
    servicios --> tm
    interpreter --> tm
    repos --> db
```

### `fig_5_5_1_clases_persistencia` — Persistence classes (rewritten)

```mermaid
classDiagram
    direction LR

    class Project {
        +int Id
        +string Name
        +string Description
        +string BasePath
        +DateTime CreationTime
    }

    class ProjectFile {
        +int Id
        +string FileName
        +string Content
        +int ProjectId
        +string DirectoryPath
        +Project Project
    }

    class AppSettings {
        +int Id
        +string Key
        +string Value
        +DateTime LastModified
    }

    class SimulationSnapshot {
        +int Id
        +int ProjectId
        +DateTime Timestamp
        +string EntityName
        +int PortCount
        +long DurationMs
        +string WaveformDataJson
    }

    class LessonProgress {
        <<vista logica sobre AppSettings>>
        +string LessonId
        +bool Completed
        +DateTime CompletedAt
    }

    class PracticeAttempt {
        <<vista logica sobre AppSettings>>
        +string ExerciseId
        +PracticeVerdictKind Kind
        +DateTime SubmittedAt
        +long DurationMs
    }

    Project "1" o-- "*" ProjectFile : agrega
    Project "1" o-- "*" SimulationSnapshot : registra
    AppSettings "1" --> "*" LessonProgress : claves prefijadas
    AppSettings "1" --> "*" PracticeAttempt : claves prefijadas
```

### `fig_5_13_1_app_learn_subsystem` — Learn subsystem (new)

```mermaid
flowchart TD
    A([Estudiante navega a /learn]) --> B[Learn.razor renderiza]
    B --> C[LessonCatalog.GetLessonsAsync]
    C --> D[Leer manifest.json desde<br/>wwwroot/Learn/&lt;lang&gt;/manifest.json]
    D --> E[UserAssetStore.ListUserLessonPaths]
    E --> F[Merge: user packs override bundled]
    F --> GA{Group by:<br/>Dificultad / Asignatura}
    GA --> G[Mostrar grid: por nivel, o por<br/>asignatura/Unidad via Curriculum]
    G --> H[LessonProgressStore.GetProgressAsync]
    H --> I[Pintar badges completado / pendiente]

    G --> J{Click en leccion}
    J --> K[Navega /learn/&lt;module&gt;/&lt;id&gt;]
    K --> L[LessonView.razor]
    L --> M[Cargar Markdown de leccion]
    M --> N[MarkdownRenderer.RenderAsync]
    N --> O[Mostrar contenido + Sample]
    O --> P{Estudiante marca completado}
    P --> Q[LessonProgressStore.MarkCompletedAsync]
    Q --> R[Persistir en AppSettings<br/>key lesson_&lt;id&gt;_progress]
    R --> S([UI actualiza badge])

    O --> T{Click 'Try in Editor' en Sample}
    T --> U[Crear proyecto temporal con Sample.Vhdl]
    U --> V([Navega a /editor/&lt;tempId&gt;])

    L --> FA[SourcesList: bloque 'Fuentes' de la leccion]
    FA --> FB[SourceCatalogService.ResolveAsync<br/>lee wwwroot/Data/sources.json]
    A2([Estudiante navega a /sources]) --> FC[Sources.razor: bibliografia completa]
    FC --> FB
```

### `fig_5_13_2_app_practice_grading` — Practice grading flow (new)

```mermaid
sequenceDiagram
    actor E as Estudiante
    participant PV as PracticeView.razor
    participant Cat as PracticeCatalog
    participant Eval as PracticeEvaluator
    participant PB as ProgramBuilder (efimero)
    participant Sim as SimulationRunner
    participant Store as PracticeAttemptStore

    E->>PV: Click "Submit"
    PV->>Cat: GetExerciseAsync(id)
    Cat-->>PV: PracticeExercise
    PV->>Eval: GradeAsync(exercise, candidateCode)

    alt Modalidad = FillGap
        Eval->>Eval: SpliceFillGap(starterVhdl, candidateCode)
    end

    Eval->>PB: Build(candidateVhdl)
    alt Build error
        PB-->>Eval: BuildPhaseException
        Eval-->>PV: Verdict.BuildError
    else Build OK
        loop Por cada TestCase
            Eval->>Eval: GetExpectedAsync(exerciseId, testId)
            alt Cache miss
                Eval->>PB: Build(solutionVhdl)
                Eval->>Sim: RunAsync(stimulus, duration)
                Sim-->>Eval: WaveformData solucion
            end
            Eval->>Sim: RunAsync candidato con stimulus
            Sim-->>Eval: WaveformData candidato
            Eval->>Eval: Compare(esperado, actual,<br/>OutputPortsToCompare,<br/>SampleTimesNs, tolerancia 1e-9)
        end
        Eval->>Eval: Verdict<br/>(BuildError > RuntimeError > WrongAnswer > Solved)
        Eval-->>PV: PracticeAttemptVerdict
    end
    PV->>Store: RecordAttemptAsync(verdict)
    PV-->>E: Mostrar resultado y mismatches
```

### `fig_5_13_3_app_editordock_composition` — EditorDock composition (new)

```mermaid
flowchart TB
    classDef tab fill:#1168BD,color:#fff
    classDef shared fill:#08427B,color:#fff

    Editor["Editor.razor"]
    RunBar["RunBar"]
    Dock["EditorDock (7 tabs)"]
    Status["StatusBar"]

    Editor --> RunBar
    Editor --> Dock
    Editor --> Status

    T1[Entities]:::tab
    T2[Schematic]:::tab
    T3[Ports]:::tab
    T4[Waveforms]:::tab
    T5[Runs]:::tab
    T6[Files]:::tab
    T7[Output]:::tab

    Dock --> T1
    Dock --> T2
    Dock --> T3
    Dock --> T4
    Dock --> T5
    Dock --> T6
    Dock --> T7

    EDState[EditorDockState]:::shared
    Cursor[SignalCursorBus]:::shared
    Params[SimulationParameters]:::shared
    Build[BuildLog]:::shared

    Dock <--> EDState
    T2 <--> Cursor
    T4 <--> Cursor
    T3 <--> Params
    RunBar <--> Params
    T7 <--> Build
```

### `fig_5_13_4_app_runs_snapshot` — Runs/Snapshot persistence (new)

```mermaid
flowchart TD
    A([RunBar: Run press]) --> B[ProgramBuilder.RunSimulationAsync]
    B --> C[SimulationRunner.RunAsync]
    C --> D[DeltaCycleEngine + SignalHistory]
    D --> E[OnSimulationCompleted con history]
    E --> F[WaveformData.FromSignalHistory]
    F --> G[SimulationSnapshotStore.SaveAsync]
    G --> H[Persist row en SimulationSnapshot]
    H --> I([Tab Runs muestra fila nueva])

    I --> J{Accion en Runs}
    J -->|Re-run| K[Cargar config a SimulationParameters]
    K --> A
    J -->|Compare| L[Cargar 2 snapshots]
    L --> M[Diff por puerto x tiempo]
    J -->|Delete| N[SimulationSnapshotStore.DeleteAsync]
    J -->|Replay| O[Cargar WaveformData del JSON]
    O --> P[WaveformViewer renderiza sin re-simular]
```

---

## 19.ter. Polish pass (2026-05-17)

Six tasks shipped in one sweep — see `Documentacion/CHANGELOG_concepts_module_2026-05-17.md` for the full per-task breakdown. Highlights from an App-perspective:

### `ExecutionPlayer` reuse beyond `/concepts`

The Concepts-track `Components/ExecutionPlayer.razor` is now reused by two more surfaces:

- **`/learn` lessons that opt in.** A new `inlinePlayer: bool` on `Lesson` makes the catalog load a sidecar `Learn/{lang}/{moduleId}/{lessonId}.timeline.json` and render the player between the Markdown body and the sample CTA. Currently enabled on `concurrent-thinking/02-delta-cycles`, `vhdl-basics/03-signal-vs-variable`, `combinational/01-concurrent-statements`, and `sequential/01-processes`.
- **`/editor/{id}` Step Replay tab.** After every Run, `Services/ReplayBuilder` converts `WaveformData` → `ExecutionTimelineDoc` (≤200 frames, cursor-cached signal evaluation), `Services/ReplayState` (scoped) holds the doc, and `Components/StepReplayPanel.razor` subscribes + renders the player. Step Replay renders as a sibling tab of the Monaco editor (see `EditorCardTab.Replay` in `Editor.razor`), not as a dock slot.
- **Breakpoints + live step-through.** `ReplayState` also owns the line-breakpoint set, the live `DeltaCycleEngine` (`AttachLive`/`DetachLive`), and the per-delta active-line bookkeeping. Key surfaces added 2026-05-27:
  - **Untracked-breakpoint warning (#4):** `RefreshLineMap(source)` rebuilds the signal→line map (and the condition-line set) from current editor content; `IsLineTracked`/`TrackedLines` classify each breakpoint. `Editor.RepaintBreakpointsAsync()` calls the extended JS `kmilaSetMonacoBreakpoints(all, untracked, warnMsg)` → untracked breakpoints render as a hollow dashed grey glyph + ⚠ tooltip; `StepReplayPanel` flags them in its list.
  - **Schematic step-through (#3):** `TrackActiveLines` + `LiveActiveLines`/`LiveActiveSignals` + throttled `OnLiveStepChanged` (see SchematicViewer above).
  - **Condition breakpoints (#5):** `OnLiveConditionEvaluated(line)` subscribes to `DeltaCycleEngine.OnConditionEvaluated` and pauses when a breakpoint sits on an `if`/`elsif`/`case-when` line — caught even though the condition produces no signal change.
- **Mid-run reattach (#11).** `Editor.HydrateWaveformFromLiveEngine()` rebuilds `_waveformData` from `Replay.LiveEngine.History` so a navigate-away-and-back into a running sim shows the run-so-far immediately. Opening a saved run (or compare) while the live sim owns the project sets `_liveMergeSuspended` so progress/completion merges don't clobber the saved view; a "Return to live run" banner (`waveform-saved-banner`) rehydrates from the engine.

### Visual identity

- **Block engine.** Blockly was retired 2026-05-28 in favour of `wwwroot/js/kmila-blocks.js` (backlog #17), a ~36 KB DOM engine. Block definitions for VHDL live in `wwwroot/js/kmila-blocks-vhdl.js`. The slate-brand theme is applied via CSS variables at inject time rather than via `Blockly.Theme.defineTheme`. Serialization format is byte-equivalent to the old Blockly workspace JSON so all pre-baked exercise catalogs (in `BlockProgram.cs`) still match.

### Bugs caught

- **Parser strictness** (`Parser/Repositories/PortsParser`): rejects unknown port types via `Constants.FindTypoSuggestion` (Levenshtein ≤ 2) — catches `STDLOGIC` / `STD_LGIC` slips — and surfaces missing `;` between ports as a `ParserException` instead of letting it cascade into "expected )" downstream. Pre-existing case-mismatch in `Constants.GetDatatype` (`case "INTEGER"` / `"NATURAL"` were uppercase against a lowercased value) fixed at the same time.
- **Monaco markers leak** (`wwwroot/js/kmila-shared-head.js#kmilaSetMonacoMarkers`): now filters via `getEditors()` + `dom.isConnected` + `.editor-monaco` ancestor so build errors no longer paint into Practice's `.practice-monaco` or the Concepts `.kmila-exec-monaco`. Defensive fallback to the all-models behaviour when no `.editor-monaco` is found.
- **File-row burger overflow** (`Components/FilesCard.razor#ToggleMenuAsync`): vertical viewport-clamp with flip-above. New `kmilaViewportHeight()` JS helper. CSS gets `max-height: 80vh; overflow-y: auto; max-width: calc(100vw - 16px)` as a safety net.

### Test status across the polish pass

Parser 40/40 + **2/2 new negative fixtures** (`test_negative_unknown_type.vhdl`, `test_negative_missing_port_semi.vhdl`). Interpreter sweep 54/54. Interpreter `--test-delta` 135/135. TimeMachine 23/23. Debugger exit 0. `dotnet build Kmila.Web` clean. No module regressed.

### Open questions parked for review

`memory/project_polish_pass_2026-05-17_open_questions.md` lists 10 deliberate decisions left for Daniel — most notably the trade-off between vendoring more JS libraries vs accepting CDN dependencies (see the dependency audit conversation that follows this pass).

---

## 19.quater. Practicas-hardening sweep (2026-06-22 → 2026-06-23)

Two consecutive sessions chasing five ESCOM Arquitectura de Computadoras practicas (P1–P4) through the Kmila simulator and a real MachXO2 FPGA. **Operating rule throughout: Kmila adapts to handle the codes, never the other way around.** No practica VHDL was modified for sim-only compatibility.

Phases shipped (full per-fix detail in `Interpreter/README.md` changelog and `Documentacion/HANDOFF_practicas_2026-06-23.md`):

- **0/1** — SimulatorBench baseline + new regression cases locking the multi-hop + constant-array bug classes.
- **2′** — constant `std_logic_vector` arrays as positional aggregates; element-size-aware `DeferredIndex` / `DynamicIndex`; expression-mode dynamic index for `rom(to_integer(unsigned(addr)))`; `Variable.operator==` reference-check trap.
- **B** — named-association aggregates `(0 => pack(170), …, others => …)` + real user-defined function bodies registered in `PackageRegistry` + `CachedScope` perf.
- **D** — case-statement identifier resolution + slice selector extraction.
- **E** — P2A unblock: slice-arg passing through standard functions, INTEGER comparison string fallback (enum literals), `*` width = leftW + rightW.
- **F** — P22 / P3 / P4 status pass. **F.P4** — function-body capture for any `if/case/loop`-nested body, `'length` + array attributes, generic-default substitution in `SourceElaborator`.
- **G.1** — P22 ROM rewrite **paused + reverted** per user request after Phase H opened.
- **H.3** — engine perf: concurrent-task sensitivity gating. **P22 12× faster.**
- **H.1** — direct entity instantiation `entity work.X(arch) port map(...)` verified end-to-end (no code change — already worked via `SourceElaborator`).
- **I.1** — `.vcd` artifacts ship via `insert_project.py`.

**End-of-session state (2026-06-23):**

- **SimulatorBench: 115/115 PASS** (13 new regression cases 120–132).
- **P1: 5/5 PASS.**
- **P2A: ACC = 56, halted = 1** — matches GHDL bit-for-bit and user FPGA-verified on the MachXO2.
- **P22 / P3:** parse + simulate; CPU FSM doesn't fully execute due to ROM-content gaps (P22) and elaboration interactions (P3).
- **P4:** parses + simulates clean in ~4 s for 2 µs.

All ~10 files changed in this sweep are uncommitted (per the user's no-git rule). Full file list + resume commands live in `Documentacion/HANDOFF_practicas_2026-06-23.md`.

### Continuation 2026-06-24 — handoff §6 follow-up

Closed §6 items 1, 3, 5, 6. Items 2 (P22 ROM rewrite) and 4 (P3/P22 ROM content) re-confirmed deferred — both are practica-edit work. **Zero practica VHDL modified.**

- **§6 item 1** — `(others => 'X')` initial-value eager expansion at signal-construction site (`Interpreter/Vhdl/Analysis/VariableSyntetizer.cs`). Bench case 133 locks the behaviour.
- **§6 item 3 (P3 root cause)** — RHS `(others => '0')` aggregate marker preserved through `Operation.cs::ParseOthersAggregate` and expanded at write time via new `SignalScheduler.cs::ExpandAggregateMarker` helper. Bench case 134 locks it. **P3 internal CPU registers now initialise clean at t = 0**; remaining ACC stall is a practica content bug (eq_sel mux OR-masking — same pattern as P22 Phase G.1) and is out of scope per the rule.
- **§6 item 5** — `*` width tripwire (bench case 135) locks the Phase E `leftW + rightW` numeric_std-aligned widening. No code change.
- **§6 item 6** — function-body caller-scope binding tripwire (bench case 136). Passes today; the elaborator's per-instance renaming creates distinct `FunctionDefinition` entries so there is no cache collision in practice. Workaround proven correct; no code change.

**End-of-continuation state (2026-06-24):**

- **SimulatorBench: 119/119 PASS** (4 new locks 133–136).
- **P1: 5/5 PASS.** **P2A: ACC = 56, halted = 1** — preserved.
- **P3:** parse + simulate; internal-register marker leak fixed; ACC still stalls due to practica `eq_sel` mux design.
- **P22 / P4:** parse + simulate cleanly, no regression.
- **Playwright `00-smoke` + `03-editor/build-run`:** 5/5 PASS.

Per-fix detail in `Interpreter/README.md` Changelog (Continuation 2026-06-24) and `Documentacion/HANDOFF_practicas_2026-06-23.md` §10.

---

## 20. Contact

For questions, support, or feedback, please open an issue on our GitHub repository or contact the development team through the project page.

---
*Last Updated: 2026-06-24 (practicas-hardening §6 follow-up: SimulatorBench 115→119/119 PASS, P3 register marker leak fixed, `*` + function-body rebind tripwires locked)*

> **Note — UI2-I (December 2026).** Fixes from the user's review before v3.4.0: menus in the top layer (`KPopover`); Esc leaves every full screen (`data-kmila-fullscreen` / `data-kmila-fullscreen-toggle`, `kmilaUi.fullscreen.top()` / `exitTop()`, the same path as Android Back, after Monaco and any open modal had their say); closing a gate's panel keeps its trace filter (only a click on empty canvas clears it, and the click that ends a pan is dropped); diagram text by `ColorContrast`; one global `select` style (chevron in `currentColor`, `title` kept in sync by a delegate in `kmila-ui.js`); the signal's own wave in its inspector; Code and Blocks as one «Editor» view. Plan: `Documentacion/handoffs/planes/PLAN_2026-12-23_ui2i_revision_usuario.md`.
