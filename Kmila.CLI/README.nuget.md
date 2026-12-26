# kmila — the Kmila VHDL simulator from the terminal

`kmila` runs the same VHDL engine as the Kmila app (desktop, web and mobile) from a console: simulate a design
and write its waveform, check it, synthesize it, or open a full-screen terminal UI. No FPGA needed.

```sh
dotnet tool install -g kmila
kmila sim --top-file counter_tb.vhd --duration 200ns --out counter.vcd
kmila check counter.vhd counter_tb.vhd
kmila ui
```

- Simulates the author's VHDL verbatim (IEEE 1076-2008); waveforms as VCD, text, CSV, JSON or SVG.
- Errors say what, where (file:line:column) and why.
- Interface in Spanish or English.

Documentation, the desktop and mobile apps and the source: <https://kmila.com.mx> ·
<https://github.com/Kmila9s/Kmila>. MIT license.
