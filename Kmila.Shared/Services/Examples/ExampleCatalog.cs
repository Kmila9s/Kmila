using BlazorBootstrap;

namespace Kmila.Shared.Services.Examples;

/// <summary>One built-in example project. Its id is stable, so a link can name it without the name drifting.</summary>
/// <param name="Id">Stable id («demo», «counter», …).</param>
/// <param name="NameKey">Dictionary key of its name; the project takes that name (with « (2)» and so on when taken).</param>
/// <param name="DescKey">Dictionary key of its description.</param>
/// <param name="Vhd">The main design file's text; empty when <paramref name="ExtraFiles"/> brings every file (the capstone).</param>
/// <param name="Kviz">The pre-wired Visual canvas, saved as «&lt;main stem&gt;.kviz» so the Visual tab works at once.</param>
/// <param name="MainFileName">The main design file's name (a multi-file example's top need not be «main.vhd»).</param>
/// <param name="ExtraFiles">More files written after the main one (testbenches, components; the capstone's 15 come from embedded resources).</param>
/// <param name="TestbenchFile">The testbench chosen when the project opens, so it starts in Workbench with waves; null keeps the port-moment configuration (the Demo board's).</param>
public sealed record ExampleDef(
    string Id,
    string NameKey,
    string DescKey,
    string Vhd,
    string Kviz,
    string MainFileName = "main.vhd",
    Func<IEnumerable<(string FileName, string Content)>>? ExtraFiles = null,
    string? TestbenchFile = null);

/// <summary>
/// The built-in example projects (UI1-F): the one list that Inicio and Proyectos open, with the
/// files each one creates. Moved out of the Projects page so both pages share it; the long sources
/// live in this class's partial files and here below.
/// </summary>
public static partial class ExampleCatalog
{
    /// <summary>Every built-in example, the Demo board first.</summary>
    public static IReadOnlyList<ExampleDef> All => Examples;

    /// <summary>The example with this id, or null.</summary>
    public static ExampleDef? Of(string id) => Examples.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.Ordinal));

    /// <summary>The glyph of an example's card.</summary>
    public static IconName IconOf(string id) => id switch
    {
        "demo"      => IconName.CpuFill,
        "contador-9"    => IconName.Stopwatch,
        "contador-9999" => IconName.Speedometer2,
        "counter"   => IconName.Stopwatch,
        "traffic"   => IconName.Signpost2Fill,
        "shift"     => IconName.ArrowRightSquareFill,
        "dip-adder" => IconName.Sliders,
        "matrix-plus" => IconName.Grid3X3Gap,
        "rgb-rainbow" => IconName.Grid3X3GapFill,
        "buzzer-scale" => IconName.VolumeUpFill,
        "keypad-display" => IconName.Grid,
        "lcd-hello" => IconName.Display,
        "dot-matrix-hello" => IconName.Grid3X3Gap,
        "lcd-raw-panel" => IconName.Display,
        "capstone-calc" => IconName.Calculator,
        "full-adder"    => IconName.PlusCircleFill,
        "ripple-adder4" => IconName.PlusSquareFill,
        "mux4"          => IconName.Diagram3Fill,
        "comparator4"   => IconName.Diagram2Fill,
        _           => IconName.FileEarmarkCode,
    };

    private static readonly List<ExampleDef> Examples = new()
    {
        new ExampleDef("demo",       "EXAMPLE_DEMO_NAME",       "EXAMPLE_DEMO_DESC",       SAMPLE_MAIN_VHD,     SAMPLE_MAIN_KVIZ,
            ExtraFiles: DemoBoardExtraFiles),
        new ExampleDef("contador-9", "EXAMPLE_CONTADOR9_NAME",  "EXAMPLE_CONTADOR9_DESC",  CONTADOR9_VHD,       CONTADOR9_KVIZ,
            MainFileName: "contador_9.vhd", ExtraFiles: Contador9ExtraFiles, TestbenchFile: "contador_9_tb.vhd"),
        new ExampleDef("contador-9999","EXAMPLE_CONTADOR9999_NAME","EXAMPLE_CONTADOR9999_DESC",CONTADOR9999_VHD, CONTADOR9999_KVIZ,
            MainFileName: "contador_9999.vhd", ExtraFiles: Contador9999ExtraFiles, TestbenchFile: "contador_9999_tb.vhd"),
        new ExampleDef("counter",    "EXAMPLE_COUNTER_NAME",    "EXAMPLE_COUNTER_DESC",    COUNTER_CLOCK_VHD,   COUNTER_CLOCK_KVIZ,
            ExtraFiles: CounterClockExtraFiles, TestbenchFile: "counter_clock_tb.vhd"),
        new ExampleDef("traffic",    "EXAMPLE_TRAFFIC_NAME",    "EXAMPLE_TRAFFIC_DESC",    TRAFFIC_LIGHT_VHD,   TRAFFIC_LIGHT_KVIZ,
            ExtraFiles: TrafficLightExtraFiles, TestbenchFile: "traffic_light_tb.vhd"),
        new ExampleDef("shift",      "EXAMPLE_SHIFT_NAME",      "EXAMPLE_SHIFT_DESC",      SHIFT_REGISTER_VHD,  SHIFT_REGISTER_KVIZ,
            ExtraFiles: ShiftRegisterExtraFiles, TestbenchFile: "shift_register_tb.vhd"),
        new ExampleDef("dip-adder",  "EXAMPLE_DIP_ADDER_NAME",  "EXAMPLE_DIP_ADDER_DESC",  DIP_ADDER_VHD,       DIP_ADDER_KVIZ,
            ExtraFiles: DipAdderExtraFiles, TestbenchFile: "dip_adder_tb.vhd"),
        new ExampleDef("matrix-plus","EXAMPLE_MATRIX_NAME",     "EXAMPLE_MATRIX_DESC",     MATRIX_PLUS_VHD,     MATRIX_PLUS_KVIZ,
            ExtraFiles: MatrixPlusExtraFiles, TestbenchFile: "plus_sign_scroller_tb.vhd"),
        new ExampleDef("rgb-rainbow","EXAMPLE_RGB_NAME",        "EXAMPLE_RGB_DESC",        RGB_RAINBOW_VHD,     RGB_RAINBOW_KVIZ,
            ExtraFiles: RgbRainbowExtraFiles, TestbenchFile: "rgb_rainbow_tb.vhd"),
        new ExampleDef("buzzer-scale","EXAMPLE_BUZZER_NAME",    "EXAMPLE_BUZZER_DESC",     BUZZER_SCALE_VHD,    BUZZER_SCALE_KVIZ,
            ExtraFiles: BuzzerScaleExtraFiles, TestbenchFile: "scale_generator_tb.vhd"),
        new ExampleDef("keypad-display","EXAMPLE_KEYPAD_NAME",  "EXAMPLE_KEYPAD_DESC",     KEYPAD_DISPLAY_VHD,  KEYPAD_DISPLAY_KVIZ,
            ExtraFiles: KeypadDisplayExtraFiles, TestbenchFile: "keypad_display_tb.vhd"),
        new ExampleDef("lcd-hello",   "EXAMPLE_LCD_NAME",       "EXAMPLE_LCD_DESC",        LCD_HELLO_VHD,       LCD_HELLO_KVIZ,
            ExtraFiles: LcdHelloExtraFiles, TestbenchFile: "lcd_banner_tb.vhd"),
        new ExampleDef("dot-matrix-hello", "EXAMPLE_DOTMATRIX_NAME", "EXAMPLE_DOTMATRIX_DESC", DOTMATRIX_HELLO_VHD, DOTMATRIX_HELLO_KVIZ,
            ExtraFiles: DotMatrixHelloExtraFiles, TestbenchFile: "dot_matrix_tb.vhd"),
        new ExampleDef("lcd-raw-panel", "EXAMPLE_LCD_RAWPANEL_NAME", "EXAMPLE_LCD_RAWPANEL_DESC", LCD_PANEL_VHD, LCD_PANEL_KVIZ,
            ExtraFiles: LcdPanelExtraFiles, TestbenchFile: "lcd_glass_tb.vhd"),
        new ExampleDef(
            "capstone-calc",
            "EXAMPLE_CAPSTONE_NAME",
            "EXAMPLE_CAPSTONE_DESC",
            "", // main file content injected via ExtraFiles loader below (calc_top.vhd is first entry)
            CAPSTONE_CALC_KVIZ,
            MainFileName: CAPSTONE_CALC_MAIN,
            ExtraFiles: LoadCapstoneCalcFiles,
            TestbenchFile: "testbench.vhd"),

        // Multi-component (structural / port map) examples.
        new ExampleDef("full-adder", "EXAMPLE_FULLADDER_NAME", "EXAMPLE_FULLADDER_DESC", FULL_ADDER_VHD, FULL_ADDER_KVIZ,
            MainFileName: "full_adder.vhd", ExtraFiles: FullAdderExtraFiles, TestbenchFile: "full_adder_tb.vhd"),
        new ExampleDef("ripple-adder4", "EXAMPLE_RIPPLE4_NAME", "EXAMPLE_RIPPLE4_DESC", RIPPLE4_VHD, RIPPLE4_KVIZ,
            MainFileName: "ripple_adder4.vhd", ExtraFiles: Ripple4ExtraFiles, TestbenchFile: "ripple_adder4_tb.vhd"),
        new ExampleDef("mux4", "EXAMPLE_MUX4_NAME", "EXAMPLE_MUX4_DESC", MUX4_VHD, MUX4_KVIZ,
            MainFileName: "mux4.vhd", ExtraFiles: Mux4ExtraFiles, TestbenchFile: "mux4_tb.vhd"),
        new ExampleDef("comparator4", "EXAMPLE_CMP4_NAME", "EXAMPLE_CMP4_DESC", CMP4_VHD, CMP4_KVIZ,
            MainFileName: "comparator4.vhd", ExtraFiles: Comparator4ExtraFiles, TestbenchFile: "comparator4_tb.vhd"),
    };

    /// <summary>
    /// The VHDL content shipped with the sample project. Kept as a constant
    /// (not a translated resource) since VHDL itself is English-keyworded and
    /// students benefit from seeing canonical source code in the language they
    /// encounter everywhere else.
    ///
    /// The 2026-06-26 rewrite ("Demo board") is designed to exercise every
    /// student-facing surface in one project:
    ///   • Bounded simulation + waveforms — clk drives a 4-bit counter, the
    ///     ripple shows up clearly in the standard Waveforms tab.
    ///   • Step replay — breakpoints land cleanly on the counter increment
    ///     line and the stepper-decoder concurrent assignments.
    ///   • Blocks editor — every construct here (process(clk,reset), if/elsif
    ///     rising_edge, signal&lt;=expr concurrent, std_logic_vector cast)
    ///     round-trips through the Scratch-VHDL block catalog without
    ///     falling back to raw chips.
    ///   • Visual canvas — every widget at once: Button (reset, nudge),
    ///     Switch (run, dir), LED (heartbeat, btn_echo), LED Array
    ///     (4-bit count), Stepper (4 phases). The companion .kviz sidecar
    ///     (<see cref="SAMPLE_MAIN_KVIZ"/>) ships pre-wired so the user
    ///     just opens the Visual tab and hits Run.
    /// </summary>
    private const string SAMPLE_MAIN_VHD =
@"-- Kmila Demo Board: every visual widget at once.
--
-- Open the editor and try each surface:
--   • Code tab        — read + edit this file
--   • Blocks tab      — same design as draggable blocks
--   • Step replay     — set a breakpoint on the cnt_q increment line
--                       below and step through clk cycles
--   • Visual tab      — pre-wired canvas: Switch RUN, Button NUDGE,
--                       Stepper rotor, LED Array (count), LED HB
--                       (heartbeat). Hit ▶ Run and play.

library IEEE;
use IEEE.STD_LOGIC_1164.ALL;
use IEEE.NUMERIC_STD.ALL;

entity demo_board is
  port (
    -- Inputs (driven by visual widgets on the Visual tab)
    clk       : in  STD_LOGIC;
    reset     : in  STD_LOGIC;
    run       : in  STD_LOGIC;
    dir       : in  STD_LOGIC;
    nudge     : in  STD_LOGIC;

    -- Outputs (read by visual widgets on the Visual tab)
    heartbeat : out STD_LOGIC;
    count     : out STD_LOGIC_VECTOR(3 downto 0);
    -- Raw 7-segment bus for the hex value of `count` (bit 6 = a ... bit 0 = g,
    -- common anode: a segment lights when its bit is '0').
    segments  : out STD_LOGIC_VECTOR(6 downto 0);
    btn_echo  : out STD_LOGIC;

    -- Stepper Gray-coded phase outputs (4 pins, drive the Stepper widget)
    phase_a   : out STD_LOGIC;
    phase_b   : out STD_LOGIC;
    phase_an  : out STD_LOGIC;
    phase_bn  : out STD_LOGIC
  );
end entity demo_board;

architecture behavioral of demo_board is
  -- Internal state: 4-bit display counter + 3-bit stepper index + heartbeat.
  signal cnt_q  : unsigned(3 downto 0) := (others => '0');
  signal step_q : unsigned(2 downto 0) := (others => '0');
  signal hb_q   : STD_LOGIC := '0';
begin
  -- Sync block: asynchronous reset, then advance on every clk rising edge
  -- whenever the RUN switch is on. DIR picks the stepper direction.
  process(clk, reset)
  begin
    if reset = '1' then
      cnt_q  <= (others => '0');
      step_q <= (others => '0');
      hb_q   <= '0';
    elsif rising_edge(clk) then
      if run = '1' then
        cnt_q <= cnt_q + 1;
        hb_q  <= not hb_q;
        if dir = '1' then
          step_q <= step_q + 1;
        else
          step_q <= step_q - 1;
        end if;
      end if;
    end if;
  end process;

  -- Output wiring.
  heartbeat <= hb_q;
  count     <= std_logic_vector(cnt_q);
  btn_echo  <= nudge;

  -- Raw hex 7-segment decoder for the 4-bit counter (0-F). Common anode, so a
  -- '0' bit lights the segment. Order a b c d e f g (bit 6 = a ... bit 0 = g).
  process(cnt_q)
  begin
    case to_integer(cnt_q) is
      when 0  => segments <= ""0000001"";
      when 1  => segments <= ""1001111"";
      when 2  => segments <= ""0010010"";
      when 3  => segments <= ""0000110"";
      when 4  => segments <= ""1001100"";
      when 5  => segments <= ""0100100"";
      when 6  => segments <= ""0100000"";
      when 7  => segments <= ""0001111"";
      when 8  => segments <= ""0000000"";
      when 9  => segments <= ""0000100"";
      when 10 => segments <= ""0001000"";  -- A
      when 11 => segments <= ""1100000"";  -- b
      when 12 => segments <= ""0110001"";  -- C
      when 13 => segments <= ""1000010"";  -- d
      when 14 => segments <= ""0110000"";  -- E
      when others => segments <= ""0111000"";  -- F
    end case;
  end process;

  -- 4-bit Gray-code stepper decoder. The 8 patterns match the Stepper
  -- widget's internal table exactly so the rotor advances one full step
  -- per clk rising edge (when RUN is on).
  --   idx  pattern (A B An Bn)
  --   0    1 0 0 0
  --   1    1 1 0 0
  --   2    0 1 0 0
  --   3    0 1 1 0
  --   4    0 0 1 0
  --   5    0 0 1 1
  --   6    0 0 0 1
  --   7    1 0 0 1
  phase_a  <= '1' when step_q = ""000"" or step_q = ""001"" or step_q = ""111"" else '0';
  phase_b  <= '1' when step_q = ""001"" or step_q = ""010"" or step_q = ""011"" else '0';
  phase_an <= '1' when step_q = ""011"" or step_q = ""100"" or step_q = ""101"" else '0';
  phase_bn <= '1' when step_q = ""101"" or step_q = ""110"" or step_q = ""111"" else '0';
end architecture behavioral;
";

    /// <summary>
    /// Pre-built `.kviz` companion for the Demo Board sample. Wires every
    /// widget to a port so the user can open the Visual tab and hit Run
    /// without going through the Wiring modal first. Coordinates are CSS
    /// pixels; widgets fit comfortably inside the 1200×650 canvas on the
    /// tablet emulator's 1280×800 desktop layout.
    /// </summary>
    private const string SAMPLE_MAIN_KVIZ =
@"{
  ""version"": 1,
  ""designFile"": ""main.vhd"",
  ""canvas"": { ""width"": 1200, ""height"": 650, ""background"": ""grid"" },
  ""components"": [
    { ""id"": ""btn-reset"", ""type"": ""button"", ""position"": { ""x"": 60,  ""y"": 60 }, ""config"": { ""label"": ""RESET"" }, ""bindings"": { ""out"": ""reset"" } },
    { ""id"": ""sw-run"",    ""type"": ""switch"", ""position"": { ""x"": 220, ""y"": 60 }, ""config"": { ""label"": ""RUN"",  ""defaultState"": ""1"" }, ""bindings"": { ""out"": ""run"" } },
    { ""id"": ""sw-dir"",    ""type"": ""switch"", ""position"": { ""x"": 380, ""y"": 60 }, ""config"": { ""label"": ""DIR"",  ""defaultState"": ""1"" }, ""bindings"": { ""out"": ""dir"" } },
    { ""id"": ""btn-nudge"", ""type"": ""button"", ""position"": { ""x"": 540, ""y"": 60 }, ""config"": { ""label"": ""NUDGE"" }, ""bindings"": { ""out"": ""nudge"" } },

    { ""id"": ""led-hb"",    ""type"": ""led"",       ""position"": { ""x"": 60,  ""y"": 260 }, ""config"": { ""color"": ""red"" },                                          ""bindings"": { ""anode"":  ""heartbeat"" } },
    { ""id"": ""arr-count"", ""type"": ""led-array"", ""position"": { ""x"": 180, ""y"": 260 }, ""config"": { ""length"": 4, ""color"": ""yellow"", ""orientation"": ""h"" }, ""bindings"": { ""anodes"": ""count"" } },
    { ""id"": ""7seg-count"",""type"": ""seven-seg"", ""position"": { ""x"": 420, ""y"": 240 }, ""config"": { ""mode"": ""raw"", ""polarity"": ""anode"", ""color"": ""red"" },
      ""bindings"": { ""a"": ""segments[6]"", ""b"": ""segments[5]"", ""c"": ""segments[4]"", ""d"": ""segments[3]"", ""e"": ""segments[2]"", ""f"": ""segments[1]"", ""g"": ""segments[0]"" } },
    { ""id"": ""led-btn"",   ""type"": ""led"",       ""position"": { ""x"": 540, ""y"": 260 }, ""config"": { ""color"": ""green"" },                                        ""bindings"": { ""anode"":  ""btn_echo"" } },

    { ""id"": ""step-1"", ""type"": ""stepper"", ""position"": { ""x"": 720, ""y"": 240 }, ""config"": { ""stepsPerRev"": 200, ""direction"": ""auto"" },
      ""bindings"": { ""phaseA"": ""phase_a"", ""phaseB"": ""phase_b"", ""phaseAn"": ""phase_an"", ""phaseBn"": ""phase_bn"" } }
  ],
  ""settings"": { ""ringBufferTicks"": 2000, ""defaultSpeed"": ""Normal"" }
}
";

    /// <summary>
    /// Counter Clock example — 2-digit decimal counter wrapping 00→99 with
    /// an overflow pulse. Shows two 7-seg widgets in decoded-decimal mode +
    /// an overflow LED. Demonstrates BCD-style decoding + finite-state
    /// rollover.
    /// </summary>
    private const string COUNTER_CLOCK_VHD =
@"-- Kmila example: 2-digit decimal counter (00 -> 99 -> 00 + overflow pulse).
--
-- Pure VHDL, raw 7-segment wiring (no assisted decoding). The design drives
-- the real segment lines a..g of two common-anode displays itself, exactly
-- like a counter you would synthesise onto an FPGA. Three building blocks:
--   1. A BCD counter: `units` 0-9, carrying into `tens` 0-9, with an overflow
--      pulse on the 99 -> 00 rollover. Advances one step per `tick`.
--   2. Two 7-segment decoders: each turns a 0-9 digit into the 7 segment
--      bits. Common anode => a segment lights when its bit is '0'.
--   3. Output wiring: the decoded patterns leave on `units_seg` / `tens_seg`.
--
-- Try a breakpoint on the `t_q <= t_q + 1` line to watch the carry in
-- step-replay, or open the Visual tab and hold TICK to see the digits run.
library IEEE;
use IEEE.STD_LOGIC_1164.ALL;
use IEEE.NUMERIC_STD.ALL;

entity counter_clock is
  port (
    clk       : in  STD_LOGIC;
    reset     : in  STD_LOGIC;
    tick      : in  STD_LOGIC;
    -- Raw segment buses: bit 6 = a, bit 5 = b, ... bit 0 = g (common anode).
    units_seg : out STD_LOGIC_VECTOR(6 downto 0);
    tens_seg  : out STD_LOGIC_VECTOR(6 downto 0);
    overflow  : out STD_LOGIC
  );
end entity counter_clock;

architecture behavioral of counter_clock is
  signal u_q  : unsigned(3 downto 0) := (others => '0');  -- units digit (0-9)
  signal t_q  : unsigned(3 downto 0) := (others => '0');  -- tens  digit (0-9)
  signal ov_q : STD_LOGIC := '0';
begin
  -- The BCD counter. One increment per `tick`; overflow pulses for a single
  -- clock when the display rolls 99 -> 00.
  process(clk, reset)
  begin
    if reset = '1' then
      u_q  <= (others => '0');
      t_q  <= (others => '0');
      ov_q <= '0';
    elsif rising_edge(clk) then
      ov_q <= '0';
      if tick = '1' then
        if u_q = 9 then
          u_q <= (others => '0');
          if t_q = 9 then
            t_q  <= (others => '0');
            ov_q <= '1';
          else
            t_q <= t_q + 1;
          end if;
        else
          u_q <= u_q + 1;
        end if;
      end if;
    end if;
  end process;

  -- Units 7-segment decoder. Common anode: a segment lights when its bit is
  -- '0'. Bit order a b c d e f g (bit 6 = a ... bit 0 = g).
  process(u_q)
  begin
    case to_integer(u_q) is
      when 0 => units_seg <= ""0000001"";
      when 1 => units_seg <= ""1001111"";
      when 2 => units_seg <= ""0010010"";
      when 3 => units_seg <= ""0000110"";
      when 4 => units_seg <= ""1001100"";
      when 5 => units_seg <= ""0100100"";
      when 6 => units_seg <= ""0100000"";
      when 7 => units_seg <= ""0001111"";
      when 8 => units_seg <= ""0000000"";
      when 9 => units_seg <= ""0000100"";
      when others => units_seg <= ""1111111"";
    end case;
  end process;

  -- Tens 7-segment decoder (identical table, separate display).
  process(t_q)
  begin
    case to_integer(t_q) is
      when 0 => tens_seg <= ""0000001"";
      when 1 => tens_seg <= ""1001111"";
      when 2 => tens_seg <= ""0010010"";
      when 3 => tens_seg <= ""0000110"";
      when 4 => tens_seg <= ""1001100"";
      when 5 => tens_seg <= ""0100100"";
      when 6 => tens_seg <= ""0100000"";
      when 7 => tens_seg <= ""0001111"";
      when 8 => tens_seg <= ""0000000"";
      when 9 => tens_seg <= ""0000100"";
      when others => tens_seg <= ""1111111"";
    end case;
  end process;

  overflow <= ov_q;
end architecture behavioral;
";

    private const string COUNTER_CLOCK_KVIZ =
@"{
  ""version"": 1,
  ""designFile"": ""main.vhd"",
  ""canvas"": { ""width"": 1000, ""height"": 500, ""background"": ""grid"" },
  ""components"": [
    { ""id"": ""btn-reset"", ""type"": ""button"", ""position"": { ""x"": 60,  ""y"": 60 }, ""config"": { ""label"": ""RESET"" },                                ""bindings"": { ""out"": ""reset"" } },
    { ""id"": ""sw-tick"",   ""type"": ""switch"", ""position"": { ""x"": 220, ""y"": 60 }, ""config"": { ""label"": ""TICK"", ""defaultState"": ""1"" },         ""bindings"": { ""out"": ""tick"" } },
    { ""id"": ""7seg-tens"", ""type"": ""seven-seg"", ""position"": { ""x"": 80,  ""y"": 240 }, ""config"": { ""mode"": ""raw"", ""polarity"": ""anode"", ""color"": ""green"" },
      ""bindings"": { ""a"": ""tens_seg[6]"", ""b"": ""tens_seg[5]"", ""c"": ""tens_seg[4]"", ""d"": ""tens_seg[3]"", ""e"": ""tens_seg[2]"", ""f"": ""tens_seg[1]"", ""g"": ""tens_seg[0]"" } },
    { ""id"": ""7seg-unit"", ""type"": ""seven-seg"", ""position"": { ""x"": 220, ""y"": 240 }, ""config"": { ""mode"": ""raw"", ""polarity"": ""anode"", ""color"": ""green"" },
      ""bindings"": { ""a"": ""units_seg[6]"", ""b"": ""units_seg[5]"", ""c"": ""units_seg[4]"", ""d"": ""units_seg[3]"", ""e"": ""units_seg[2]"", ""f"": ""units_seg[1]"", ""g"": ""units_seg[0]"" } },
    { ""id"": ""led-ov"",    ""type"": ""led"",       ""position"": { ""x"": 400, ""y"": 260 }, ""config"": { ""color"": ""red"" },                       ""bindings"": { ""anode"": ""overflow"" } }
  ],
  ""settings"": { ""ringBufferTicks"": 2000, ""defaultSpeed"": ""Normal"" }
}
";

    /// <summary>
    /// Traffic Light FSM example — three-state Moore machine that cycles
    /// RED → GREEN → YELLOW → RED on every Nth clock tick. Visualizes the
    /// state on 3 colored LEDs + a 2-bit LED array readout of the state
    /// register.
    /// </summary>
    private const string TRAFFIC_LIGHT_VHD =
@"-- Kmila example: 3-state Moore traffic-light FSM.
-- Showcases: enum state + clocked transition + concurrent output
-- decoding. State machine wakeup every 10 clock cycles when ENABLE is
-- on. Set a breakpoint inside the `case st is` block to watch state
-- transitions in step-replay mode.
library IEEE;
use IEEE.STD_LOGIC_1164.ALL;
use IEEE.NUMERIC_STD.ALL;

entity traffic_light is
  port (
    clk       : in  STD_LOGIC;
    reset     : in  STD_LOGIC;
    enable    : in  STD_LOGIC;
    red       : out STD_LOGIC;
    yellow    : out STD_LOGIC;
    green     : out STD_LOGIC;
    state_out : out STD_LOGIC_VECTOR(1 downto 0)
  );
end entity traffic_light;

architecture behavioral of traffic_light is
  type state_t is (S_RED, S_GREEN, S_YELLOW);
  signal st  : state_t := S_RED;
  signal ctr : unsigned(3 downto 0) := (others => '0');
begin
  process(clk, reset)
  begin
    if reset = '1' then
      st  <= S_RED;
      ctr <= (others => '0');
    elsif rising_edge(clk) then
      if enable = '1' then
        if ctr = 9 then
          ctr <= (others => '0');
          case st is
            when S_RED    => st <= S_GREEN;
            when S_GREEN  => st <= S_YELLOW;
            when S_YELLOW => st <= S_RED;
          end case;
        else
          ctr <= ctr + 1;
        end if;
      end if;
    end if;
  end process;

  red       <= '1' when st = S_RED    else '0';
  yellow    <= '1' when st = S_YELLOW else '0';
  green     <= '1' when st = S_GREEN  else '0';
  state_out <= ""00"" when st = S_RED else
               ""01"" when st = S_GREEN else ""10"";
end architecture behavioral;
";

    private const string TRAFFIC_LIGHT_KVIZ =
@"{
  ""version"": 1,
  ""designFile"": ""main.vhd"",
  ""canvas"": { ""width"": 1000, ""height"": 500, ""background"": ""grid"" },
  ""components"": [
    { ""id"": ""btn-reset"",  ""type"": ""button"", ""position"": { ""x"": 60,  ""y"": 60 }, ""config"": { ""label"": ""RESET"" },                                  ""bindings"": { ""out"": ""reset"" } },
    { ""id"": ""sw-enable"",  ""type"": ""switch"", ""position"": { ""x"": 220, ""y"": 60 }, ""config"": { ""label"": ""GO"",    ""defaultState"": ""1"" },          ""bindings"": { ""out"": ""enable"" } },
    { ""id"": ""led-red"",    ""type"": ""led"", ""position"": { ""x"": 100, ""y"": 240 }, ""config"": { ""color"": ""red"" },    ""bindings"": { ""anode"": ""red"" } },
    { ""id"": ""led-yellow"", ""type"": ""led"", ""position"": { ""x"": 220, ""y"": 240 }, ""config"": { ""color"": ""yellow"" }, ""bindings"": { ""anode"": ""yellow"" } },
    { ""id"": ""led-green"",  ""type"": ""led"", ""position"": { ""x"": 340, ""y"": 240 }, ""config"": { ""color"": ""green"" },  ""bindings"": { ""anode"": ""green"" } },
    { ""id"": ""arr-state"",  ""type"": ""led-array"", ""position"": { ""x"": 500, ""y"": 240 }, ""config"": { ""length"": 2, ""color"": ""blue"", ""orientation"": ""h"" }, ""bindings"": { ""anodes"": ""state_out"" } }
  ],
  ""settings"": { ""ringBufferTicks"": 2000, ""defaultSpeed"": ""Normal"" }
}
";

    /// <summary>
    /// Shift Register example — 8-bit serial-in shift register. Showcases
    /// the Phase 3++ bit-slice UI: 8 individual single-bit LED widgets,
    /// each wired to one bit of the 8-bit `reg_out` port via `reg_out[N]`
    /// slice bindings. Same canonical hardware-learning-board layout: SI
    /// drives the new bit, every clock shifts the register left.
    /// </summary>
    private const string SHIFT_REGISTER_VHD =
@"-- Kmila example: 8-bit shift register driving 8 individual LEDs.
-- Showcases the bit-slice wiring UI — each LED widget is wired to a
-- single bit of `reg_out` via the `reg_out[N]` binding syntax in the
-- companion .kviz. SI (serial-in) switch controls what gets shifted
-- in; SHIFT switch enables the clock-edge advance. Watch the bit
-- pattern walk left across the LED row.
library IEEE;
use IEEE.STD_LOGIC_1164.ALL;

entity shift_register is
  port (
    clk      : in  STD_LOGIC;
    reset    : in  STD_LOGIC;
    shift_en : in  STD_LOGIC;
    si       : in  STD_LOGIC;
    reg_out  : out STD_LOGIC_VECTOR(7 downto 0)
  );
end entity shift_register;

architecture behavioral of shift_register is
  signal reg : STD_LOGIC_VECTOR(7 downto 0) := (others => '0');
begin
  process(clk, reset)
  begin
    if reset = '1' then
      reg <= (others => '0');
    elsif rising_edge(clk) then
      if shift_en = '1' then
        -- Shift left, SI enters at the LSB.
        reg <= reg(6 downto 0) & si;
      end if;
    end if;
  end process;

  reg_out <= reg;
end architecture behavioral;
";

    private const string SHIFT_REGISTER_KVIZ =
@"{
  ""version"": 1,
  ""designFile"": ""main.vhd"",
  ""canvas"": { ""width"": 1100, ""height"": 500, ""background"": ""grid"" },
  ""components"": [
    { ""id"": ""btn-reset"", ""type"": ""button"", ""position"": { ""x"": 60,  ""y"": 60 }, ""config"": { ""label"": ""RESET"" }, ""bindings"": { ""out"": ""reset"" } },
    { ""id"": ""sw-shift"",  ""type"": ""switch"", ""position"": { ""x"": 220, ""y"": 60 }, ""config"": { ""label"": ""SHIFT"", ""defaultState"": ""1"" }, ""bindings"": { ""out"": ""shift_en"" } },
    { ""id"": ""sw-si"",     ""type"": ""switch"", ""position"": { ""x"": 380, ""y"": 60 }, ""config"": { ""label"": ""SI"",    ""defaultState"": ""1"" }, ""bindings"": { ""out"": ""si"" } },

    { ""id"": ""led-7"", ""type"": ""led"", ""position"": { ""x"": 80,  ""y"": 260 }, ""config"": { ""color"": ""red"" },    ""bindings"": { ""anode"": ""reg_out[7]"" } },
    { ""id"": ""led-6"", ""type"": ""led"", ""position"": { ""x"": 180, ""y"": 260 }, ""config"": { ""color"": ""red"" },    ""bindings"": { ""anode"": ""reg_out[6]"" } },
    { ""id"": ""led-5"", ""type"": ""led"", ""position"": { ""x"": 280, ""y"": 260 }, ""config"": { ""color"": ""yellow"" }, ""bindings"": { ""anode"": ""reg_out[5]"" } },
    { ""id"": ""led-4"", ""type"": ""led"", ""position"": { ""x"": 380, ""y"": 260 }, ""config"": { ""color"": ""yellow"" }, ""bindings"": { ""anode"": ""reg_out[4]"" } },
    { ""id"": ""led-3"", ""type"": ""led"", ""position"": { ""x"": 480, ""y"": 260 }, ""config"": { ""color"": ""green"" },  ""bindings"": { ""anode"": ""reg_out[3]"" } },
    { ""id"": ""led-2"", ""type"": ""led"", ""position"": { ""x"": 580, ""y"": 260 }, ""config"": { ""color"": ""green"" },  ""bindings"": { ""anode"": ""reg_out[2]"" } },
    { ""id"": ""led-1"", ""type"": ""led"", ""position"": { ""x"": 680, ""y"": 260 }, ""config"": { ""color"": ""blue"" },   ""bindings"": { ""anode"": ""reg_out[1]"" } },
    { ""id"": ""led-0"", ""type"": ""led"", ""position"": { ""x"": 780, ""y"": 260 }, ""config"": { ""color"": ""blue"" },   ""bindings"": { ""anode"": ""reg_out[0]"" } }
  ],
  ""settings"": { ""ringBufferTicks"": 2000, ""defaultSpeed"": ""Normal"" }
}
";

    /// <summary>
    /// DIP adder (FW-2 flagship) — two DIP-switch banks feed a 4-bit adder,
    /// the 5-bit sum drops onto an LED array + carry LED. Shows the
    /// multi-switch widget in vector mode driving std_logic_vector inputs
    /// without any bit-slice binding — the port width is the DIP count.
    /// </summary>
    private const string DIP_ADDER_VHD =
@"-- Kmila example: 4-bit DIP adder (two switch banks -> 5-bit sum).
--
-- Pure combinational VHDL, raw per-switch wiring. Each DIP switch drives one
-- real input bit (a[0..3] / b[0..3] in the .kviz), just like wiring eight
-- toggle switches to FPGA pins. There is no clock: the sum follows the inputs
-- immediately.
--
-- How the add works: `a` and `b` are 4-bit buses. They are read as unsigned,
-- resized to 5 bits so the result has room for the carry-out, then added. The
-- 5-bit `sum` therefore holds 0..30, where bit 4 is the carry of a 4-bit add.
library IEEE;
use IEEE.STD_LOGIC_1164.ALL;
use IEEE.NUMERIC_STD.ALL;

entity dip_adder is
    port(
        a   : in  std_logic_vector(3 downto 0);  -- DIP bank A (switches a0..a3)
        b   : in  std_logic_vector(3 downto 0);  -- DIP bank B (switches b0..b3)
        sum : out std_logic_vector(4 downto 0)   -- a + b, bit 4 = carry-out
    );
end dip_adder;

architecture rtl of dip_adder is
begin
    -- resize(...,5) widens each operand to 5 bits so the add can't overflow;
    -- the extra top bit becomes the carry-out.
    sum <= std_logic_vector(resize(unsigned(a), 5) + resize(unsigned(b), 5));
end rtl;
";

    private const string DIP_ADDER_KVIZ =
@"{
  ""version"": 1,
  ""designFile"": ""main.vhd"",
  ""canvas"": { ""width"": 1200, ""height"": 650, ""background"": ""grid"" },
  ""components"": [
    { ""id"": ""dip-a"",   ""type"": ""multi-switch"", ""position"": { ""x"": 60,  ""y"": 80  }, ""config"": { ""mode"": ""per-bit"", ""count"": 4 },
      ""bindings"": { ""out0"": ""a[0]"", ""out1"": ""a[1]"", ""out2"": ""a[2]"", ""out3"": ""a[3]"" } },
    { ""id"": ""dip-b"",   ""type"": ""multi-switch"", ""position"": { ""x"": 60,  ""y"": 220 }, ""config"": { ""mode"": ""per-bit"", ""count"": 4 },
      ""bindings"": { ""out0"": ""b[0]"", ""out1"": ""b[1]"", ""out2"": ""b[2]"", ""out3"": ""b[3]"" } },
    { ""id"": ""sum-arr"", ""type"": ""led-array"",    ""position"": { ""x"": 320, ""y"": 140 }, ""config"": { ""length"": 5, ""color"": ""yellow"", ""orientation"": ""h"" }, ""bindings"": { ""anodes"": ""sum"" } }
  ],
  ""settings"": { ""ringBufferTicks"": 2000, ""defaultSpeed"": ""Normal"" }
}
";

    /// <summary>
    /// Plus-sign scroller (FW-1 flagship) — a 9-bit register cycles a plus-
    /// pattern across a 3×3 mono LED matrix in a single-port assisted binding.
    /// Demonstrates that a std_logic_vector(8 downto 0) drives the whole grid
    /// row-major (LSB = (0,0)) without any per-cell wiring.
    /// </summary>
    private const string MATRIX_PLUS_VHD =
@"-- Kmila example: plus-sign scroller on a 3x3 LED matrix (raw per-cell wiring).
--
-- Pure VHDL. The design outputs a 9-bit `pattern`, one bit per LED, row-major
-- (bit 0 = cell (0,0), bit 8 = cell (2,2)). In the .kviz each anode a{r}{c} is
-- wired directly to its pattern bit, so you drive every cell individually just
-- like a real matrix with its cathodes shorted to ground. A frame counter
-- advances through six patterns on each STEP, animating a plus sign.
library IEEE;
use IEEE.STD_LOGIC_1164.ALL;

entity plus_sign_scroller is
    port(
        clk     : in  std_logic;
        reset   : in  std_logic;
        step_en : in  std_logic;
        pattern : out std_logic_vector(8 downto 0)
    );
end plus_sign_scroller;

architecture rtl of plus_sign_scroller is
    -- Six frames of a plus-sign scrolling one column at a time. Each
    -- 9-bit word is row-major, LSB = (0,0). ""010 111 010"" is a
    -- centered '+' with all four arms lit.
    type frame_t is array(0 to 5) of std_logic_vector(8 downto 0);
    constant frames : frame_t := (
        ""000000000"",
        ""001010001"",
        ""010101010"",
        ""111111111"",
        ""010111010"",   -- centered plus
        ""010010010""
    );
    signal idx : integer range 0 to 5 := 0;
begin
    process(clk, reset)
    begin
        if reset = '1' then
            idx <= 0;
        elsif rising_edge(clk) then
            if step_en = '1' then
                if idx = 5 then idx <= 0; else idx <= idx + 1; end if;
            end if;
        end if;
    end process;

    pattern <= frames(idx);
end rtl;
";

    private const string MATRIX_PLUS_KVIZ =
@"{
  ""version"": 1,
  ""designFile"": ""main.vhd"",
  ""canvas"": { ""width"": 900, ""height"": 500, ""background"": ""grid"" },
  ""components"": [
    { ""id"": ""btn-reset"", ""type"": ""button"", ""position"": { ""x"": 60,  ""y"": 60 }, ""config"": { ""label"": ""RESET"" }, ""bindings"": { ""out"": ""reset"" } },
    { ""id"": ""sw-step"",   ""type"": ""switch"", ""position"": { ""x"": 220, ""y"": 60 }, ""config"": { ""label"": ""STEP"", ""defaultState"": ""1"" }, ""bindings"": { ""out"": ""step_en"" } },

    { ""id"": ""mtx-1"", ""type"": ""matrix-3x3"", ""position"": { ""x"": 420, ""y"": 200 }, ""config"": { ""mode"": ""raw"", ""color"": ""red"", ""brightness"": 100 },
      ""bindings"": {
        ""a00"": ""pattern[0]"", ""a01"": ""pattern[1]"", ""a02"": ""pattern[2]"",
        ""a10"": ""pattern[3]"", ""a11"": ""pattern[4]"", ""a12"": ""pattern[5]"",
        ""a20"": ""pattern[6]"", ""a21"": ""pattern[7]"", ""a22"": ""pattern[8]"" } }
  ],
  ""settings"": { ""ringBufferTicks"": 2000, ""defaultSpeed"": ""Normal"" }
}
";

    /// <summary>
    /// RGB rainbow (FW-1b flagship) — three independent 9-bit Galois LFSRs
    /// drive the R/G/B planes of the 3×3 RGB matrix in `planes` mode. Each
    /// LFSR uses a distinct tap seed so the three planes cycle through
    /// different patterns, giving a rich colour mix without any dedicated
    /// colour-generator arithmetic.
    /// </summary>
    private const string RGB_RAINBOW_VHD =
@"-- Kmila example: RGB rainbow on a 3x3 RGB matrix (raw per-cell wiring).
--
-- Pure VHDL. Three 9-bit registers (one per colour plane) are driven onto the
-- matrix's 27 raw colour pins: r{r}{c}/g{r}{c}/b{r}{c} each wired to one bit of
-- red/green/blue, row-major (bit 0 = cell (0,0)). Each plane is a small LFSR
-- with a different tap, so the three colours cycle out of step and mix.
library IEEE;
use IEEE.STD_LOGIC_1164.ALL;

entity rgb_rainbow is
    port(
        clk     : in  std_logic;
        reset   : in  std_logic;
        step_en : in  std_logic;
        red     : out std_logic_vector(8 downto 0);
        green   : out std_logic_vector(8 downto 0);
        blue    : out std_logic_vector(8 downto 0)
    );
end rgb_rainbow;

architecture rtl of rgb_rainbow is
    -- Three 9-bit Galois-style LFSRs, one per colour plane. Each uses
    -- a different tap bit (4/3/5) so the planes don't lock-step, giving
    -- a rich colour cycle across the matrix without any dedicated
    -- colour-generator arithmetic. The shift is written inline (not as
    -- a VHDL function) because the current interpreter's user-defined
    -- functions aren't reactive across process re-fires (2026-07-05
    -- gap — see project_visual_runtime_mode memory).
    signal r_reg : std_logic_vector(8 downto 0) := ""101101010"";
    signal g_reg : std_logic_vector(8 downto 0) := ""011010110"";
    signal b_reg : std_logic_vector(8 downto 0) := ""110100101"";
begin
    process(clk, reset)
    begin
        if reset = '1' then
            r_reg <= ""101101010"";
            g_reg <= ""011010110"";
            b_reg <= ""110100101"";
        elsif rising_edge(clk) then
            if step_en = '1' then
                r_reg <= (r_reg(0) xor r_reg(4)) & r_reg(8 downto 1);
                g_reg <= (g_reg(0) xor g_reg(3)) & g_reg(8 downto 1);
                b_reg <= (b_reg(0) xor b_reg(5)) & b_reg(8 downto 1);
            end if;
        end if;
    end process;

    red   <= r_reg;
    green <= g_reg;
    blue  <= b_reg;
end rtl;
";

    private const string RGB_RAINBOW_KVIZ =
@"{
  ""version"": 1,
  ""designFile"": ""main.vhd"",
  ""canvas"": { ""width"": 900, ""height"": 500, ""background"": ""grid"" },
  ""components"": [
    { ""id"": ""btn-reset"", ""type"": ""button"", ""position"": { ""x"": 60,  ""y"": 60 }, ""config"": { ""label"": ""RESET"" }, ""bindings"": { ""out"": ""reset"" } },
    { ""id"": ""sw-step"",   ""type"": ""switch"", ""position"": { ""x"": 220, ""y"": 60 }, ""config"": { ""label"": ""STEP"", ""defaultState"": ""1"" }, ""bindings"": { ""out"": ""step_en"" } },

    { ""id"": ""rgb-1"", ""type"": ""matrix-3x3-rgb"", ""position"": { ""x"": 420, ""y"": 200 }, ""config"": { ""mode"": ""raw"", ""brightness"": 100 },
      ""bindings"": {
        ""r00"": ""red[0]"",   ""r01"": ""red[1]"",   ""r02"": ""red[2]"",   ""r10"": ""red[3]"",   ""r11"": ""red[4]"",   ""r12"": ""red[5]"",   ""r20"": ""red[6]"",   ""r21"": ""red[7]"",   ""r22"": ""red[8]"",
        ""g00"": ""green[0]"", ""g01"": ""green[1]"", ""g02"": ""green[2]"", ""g10"": ""green[3]"", ""g11"": ""green[4]"", ""g12"": ""green[5]"", ""g20"": ""green[6]"", ""g21"": ""green[7]"", ""g22"": ""green[8]"",
        ""b00"": ""blue[0]"",  ""b01"": ""blue[1]"",  ""b02"": ""blue[2]"",  ""b10"": ""blue[3]"",  ""b11"": ""blue[4]"",  ""b12"": ""blue[5]"",  ""b20"": ""blue[6]"",  ""b21"": ""blue[7]"",  ""b22"": ""blue[8]"" } }
  ],
  ""settings"": { ""ringBufferTicks"": 2000, ""defaultSpeed"": ""Normal"" }
}
";

    /// <summary>
    /// Buzzer scale (FW-5 flagship) — 3-bit note selector picks a note from
    /// the C-major octave (C4..C5). A separate ENABLE switch gates the
    /// tone. Uses `when-else` for the note table to keep the sample
    /// portable across the interpreter's supported concurrent-assignment
    /// syntax subset (see `[[project_visual_runtime_mode]]` — with-select
    /// alt-lists have historical gaps).
    /// </summary>
    private const string BUZZER_SCALE_VHD =
@"-- Kmila example: buzzer scale generator (raw PWM signal).
--
-- Pure VHDL, raw buzzer wiring: the design generates the square wave itself on
-- a single `signal` pin, exactly as you would drive a piezo buzzer from one
-- FPGA pin. A 3-bit NOTE selector picks one of the C-major octave notes; the
-- ENABLE switch gates the tone.
--
-- How it works: each note maps to a HALF-PERIOD count (in clock ticks). A
-- counter counts up to that half-period and then toggles `signal`, producing a
-- square wave whose period is 2x the half-period. A lower count = faster
-- toggling = higher pitch. The counts here are sim-scaled (small integers) so
-- the different notes are visibly distinct in the waveform within a short run;
-- on a real 50 MHz board you would instead use half_period = 50_000_000 /
-- (2 * note_hz).
--
-- NOTE: in raw mode the Visual buzzer widget shows the pulsing signal but does
-- not synthesise audio (that is an assisted-mode feature). Watch `signal` in
-- the Waveform viewer to see each note's frequency.
library IEEE;
use IEEE.STD_LOGIC_1164.ALL;
use IEEE.NUMERIC_STD.ALL;

entity scale_generator is
    port(
        clk      : in  std_logic;
        reset    : in  std_logic;
        note_sel : in  std_logic_vector(2 downto 0);
        enable   : in  std_logic;
        signal_o : out std_logic   -- single PWM pin to the buzzer
    );
end scale_generator;

architecture rtl of scale_generator is
    -- Sim-scaled half-period per note (ticks). Smaller = higher pitch. The
    -- ratios roughly track the real C-major frequencies C4..C5 noted alongside.
    signal half_period : integer range 1 to 63;
    signal counter     : integer range 0 to 63 := 0;
    signal sig_reg     : std_logic := '0';
begin
    half_period <= 20 when note_sel = ""000"" else   -- C4 (262 Hz)
                   18 when note_sel = ""001"" else   -- D4 (294 Hz)
                   16 when note_sel = ""010"" else   -- E4 (330 Hz)
                   15 when note_sel = ""011"" else   -- F4 (349 Hz)
                   13 when note_sel = ""100"" else   -- G4 (392 Hz)
                   12 when note_sel = ""101"" else   -- A4 (440 Hz)
                   11 when note_sel = ""110"" else   -- B4 (494 Hz)
                   10;                               -- C5 (523 Hz)

    -- Square-wave generator. ENABLE off holds the pin low (silent); otherwise
    -- the counter toggles `signal` every half_period ticks.
    process(clk, reset)
    begin
        if reset = '1' then
            counter <= 0;
            sig_reg <= '0';
        elsif rising_edge(clk) then
            if enable = '0' then
                counter <= 0;
                sig_reg <= '0';
            elsif counter >= half_period - 1 then
                counter <= 0;
                sig_reg <= not sig_reg;
            else
                counter <= counter + 1;
            end if;
        end if;
    end process;

    signal_o <= sig_reg;
end rtl;
";

    private const string BUZZER_SCALE_KVIZ =
@"{
  ""version"": 1,
  ""designFile"": ""main.vhd"",
  ""canvas"": { ""width"": 900, ""height"": 500, ""background"": ""grid"" },
  ""components"": [
    { ""id"": ""btn-reset"", ""type"": ""button"", ""position"": { ""x"": 60, ""y"": 60 }, ""config"": { ""label"": ""RESET"" }, ""bindings"": { ""out"": ""reset"" } },
    { ""id"": ""sw-en"", ""type"": ""switch"", ""position"": { ""x"": 220, ""y"": 60 }, ""config"": { ""label"": ""ENABLE"", ""defaultState"": ""1"" }, ""bindings"": { ""out"": ""enable"" } },
    { ""id"": ""dip-note"", ""type"": ""multi-switch"", ""position"": { ""x"": 400, ""y"": 60 }, ""config"": { ""mode"": ""per-bit"", ""count"": 3 },
      ""bindings"": { ""out0"": ""note_sel[0]"", ""out1"": ""note_sel[1]"", ""out2"": ""note_sel[2]"" } },

    { ""id"": ""buz-1"", ""type"": ""buzzer-piezo"", ""position"": { ""x"": 480, ""y"": 220 }, ""config"": { ""mode"": ""signal"" }, ""bindings"": { ""signal"": ""signal_o"" } }
  ],
  ""settings"": { ""ringBufferTicks"": 2000, ""defaultSpeed"": ""Normal"" }
}
";

    /// <summary>
    /// Keypad → 7-segment latch (FW-4 flagship). Assisted 4×4 keypad
    /// drives a hex 7-segment display. The design latches the current
    /// key value while `pressed` is high; releasing all keys freezes
    /// the last digit on the display.
    /// </summary>
    private const string KEYPAD_DISPLAY_VHD =
@"-- Kmila example: 4x4 matrix keypad scanner -> hex 7-segment (raw wiring).
--
-- Pure VHDL. Instead of an assisted 'key + pressed' widget, the design does the
-- real work a keypad needs on an FPGA:
--   1. Row driver: drives the four row lines `rows` one-hot LOW, one row at a
--      time, stepping on an internal scan tick.
--   2. Column sense: reads the four `cols` lines (active LOW). A grounded column
--      while a given row is low means the key at that (row, col) is pressed.
--   3. Debounce: a key must be seen stable for DEBOUNCE_TICKS scan cycles before
--      it registers, and an idle window must elapse before the same key can
--      register again (so a held key doesn't repeat).
--   4. Decode + display: the pressed position maps to its key value (0-9, A-D,
--      and F/E as placeholders for * / #), shown on a raw a..g 7-segment.
--
-- Physical layout (row-major positions 0..15):
--   Row 0: 1 2 3 A    Row 1: 4 5 6 B    Row 2: 7 8 9 C    Row 3: * 0 # D
--
-- Scan tick + debounce counts are sim-scaled so a press registers within a
-- short run. On a real board the scan tick would be ~1 kHz.
library IEEE;
use IEEE.STD_LOGIC_1164.ALL;
use IEEE.NUMERIC_STD.ALL;

entity keypad_display is
    port(
        clk      : in  std_logic;
        reset    : in  std_logic;
        cols     : in  std_logic_vector(3 downto 0);   -- active-low column read-back
        rows     : out std_logic_vector(3 downto 0);   -- one-hot low row drive
        segments : out std_logic_vector(6 downto 0)    -- raw a..g, common anode
    );
end keypad_display;

architecture rtl of keypad_display is
    constant SCAN_DIV       : integer := 3;   -- clocks between scan ticks (sim-scaled)
    constant DEBOUNCE_TICKS : integer := 3;   -- stable sightings before a key registers
    constant IDLE_RELEASE   : integer := 12;  -- idle ticks before the same key repeats

    -- Position -> displayed hex nibble (matches the physical layout above).
    -- * -> F and # -> E are placeholders (no hex digit of their own).
    type lut_t is array(0 to 15) of std_logic_vector(3 downto 0);
    constant KEY_LUT : lut_t := (
        0  => ""0001"", 1  => ""0010"", 2  => ""0011"", 3  => ""1010"",  -- 1 2 3 A
        4  => ""0100"", 5  => ""0101"", 6  => ""0110"", 7  => ""1011"",  -- 4 5 6 B
        8  => ""0111"", 9  => ""1000"", 10 => ""1001"", 11 => ""1100"",  -- 7 8 9 C
        12 => ""1111"", 13 => ""0000"", 14 => ""1110"", 15 => ""1101""   -- * 0 # D
    );

    signal div_cnt   : integer range 0 to SCAN_DIV := 0;
    signal scan_tick : std_logic := '0';

    signal row_idx    : integer range 0 to 3 := 0;
    signal rows_int   : std_logic_vector(3 downto 0) := ""1111"";
    signal last_pos   : integer range 0 to 16 := 16;   -- 16 = no key
    signal stable_cnt : integer range 0 to 15 := 0;
    signal idle_cnt   : integer range 0 to 31 := 0;
    signal prev_code  : integer range 0 to 16 := 16;
    signal code_r     : std_logic_vector(3 downto 0) := ""0000"";
begin
    -- Row driver: active row is driven low, the rest high.
    process(row_idx)
    begin
        rows_int <= ""1111"";
        rows_int(row_idx) <= '0';
    end process;
    rows <= rows_int;

    -- Scan-tick divider.
    process(clk, reset)
    begin
        if reset = '1' then
            div_cnt   <= 0;
            scan_tick <= '0';
        elsif rising_edge(clk) then
            if div_cnt >= SCAN_DIV - 1 then
                div_cnt   <= 0;
                scan_tick <= '1';
            else
                div_cnt   <= div_cnt + 1;
                scan_tick <= '0';
            end if;
        end if;
    end process;

    -- Scan + debounce. Only one column low (one key on the active row) counts.
    process(clk, reset)
        variable one_low : integer range 0 to 4;
        variable col_idx : integer range 0 to 3;
        variable sensed  : integer range 0 to 16;
    begin
        if reset = '1' then
            row_idx    <= 0;
            last_pos   <= 16;
            stable_cnt <= 0;
            idle_cnt   <= 0;
            prev_code  <= 16;
            code_r     <= ""0000"";
        elsif rising_edge(clk) then
            if scan_tick = '1' then
                one_low := 0;
                col_idx := 0;
                for i in 0 to 3 loop
                    if cols(i) = '0' then
                        one_low := one_low + 1;
                        col_idx := i;
                    end if;
                end loop;

                if one_low = 1 then
                    sensed := row_idx * 4 + col_idx;
                else
                    sensed := 16;
                end if;

                if sensed /= 16 then
                    idle_cnt <= 0;
                    if sensed = last_pos then
                        if stable_cnt < DEBOUNCE_TICKS then
                            stable_cnt <= stable_cnt + 1;
                        end if;
                        if stable_cnt = DEBOUNCE_TICKS - 1 then
                            if sensed /= prev_code then
                                code_r    <= KEY_LUT(sensed);
                                prev_code <= sensed;
                            end if;
                        end if;
                    else
                        stable_cnt <= 0;
                        last_pos   <= sensed;
                    end if;
                else
                    if idle_cnt < IDLE_RELEASE then
                        idle_cnt <= idle_cnt + 1;
                    else
                        prev_code  <= 16;
                        last_pos   <= 16;
                        stable_cnt <= 0;
                    end if;
                end if;

                if row_idx = 3 then
                    row_idx <= 0;
                else
                    row_idx <= row_idx + 1;
                end if;
            end if;
        end if;
    end process;

    -- Raw hex 7-segment decoder for the latched key code (common anode).
    process(code_r)
    begin
        case to_integer(unsigned(code_r)) is
            when 0  => segments <= ""0000001"";
            when 1  => segments <= ""1001111"";
            when 2  => segments <= ""0010010"";
            when 3  => segments <= ""0000110"";
            when 4  => segments <= ""1001100"";
            when 5  => segments <= ""0100100"";
            when 6  => segments <= ""0100000"";
            when 7  => segments <= ""0001111"";
            when 8  => segments <= ""0000000"";
            when 9  => segments <= ""0000100"";
            when 10 => segments <= ""0001000"";  -- A
            when 11 => segments <= ""1100000"";  -- b
            when 12 => segments <= ""0110001"";  -- C
            when 13 => segments <= ""1000010"";  -- d
            when 14 => segments <= ""0110000"";  -- E
            when others => segments <= ""0111000"";  -- F
        end case;
    end process;
end rtl;
";

    private const string KEYPAD_DISPLAY_KVIZ =
@"{
  ""version"": 1,
  ""designFile"": ""main.vhd"",
  ""canvas"": { ""width"": 1000, ""height"": 550, ""background"": ""grid"" },
  ""components"": [
    { ""id"": ""btn-reset"", ""type"": ""button"",       ""position"": { ""x"": 60,  ""y"": 60  }, ""config"": { ""label"": ""RESET"" }, ""bindings"": { ""out"": ""reset"" } },
    { ""id"": ""kpd-1"",     ""type"": ""keypad-matrix"", ""position"": { ""x"": 60,  ""y"": 180 }, ""config"": { ""mode"": ""raw-scan"", ""rows"": 4, ""cols"": 4 },
      ""bindings"": {
        ""row0"": ""rows[0]"", ""row1"": ""rows[1]"", ""row2"": ""rows[2]"", ""row3"": ""rows[3]"",
        ""col0"": ""cols[0]"", ""col1"": ""cols[1]"", ""col2"": ""cols[2]"", ""col3"": ""cols[3]"" } },
    { ""id"": ""7seg-1"",    ""type"": ""seven-seg"",    ""position"": { ""x"": 420, ""y"": 200 }, ""config"": { ""mode"": ""raw"", ""polarity"": ""anode"", ""color"": ""red"" },
      ""bindings"": { ""a"": ""segments[6]"", ""b"": ""segments[5]"", ""c"": ""segments[4]"", ""d"": ""segments[3]"", ""e"": ""segments[2]"", ""f"": ""segments[1]"", ""g"": ""segments[0]"" } }
  ],
  ""settings"": { ""ringBufferTicks"": 2000, ""defaultSpeed"": ""Normal"" }
}
";

    /// <summary>
    /// LCD rotating banner (FW-3 flagship). A 128-bit shift register holds
    /// the ASCII string "HELLO KMILA     " (16 chars, 8 bits each). Each
    /// STEP rising edge rotates the register left by one character so the
    /// banner scrolls across the top line of a 16×2 assisted LCD.
    /// </summary>
    private const string LCD_HELLO_VHD =
@"-- Kmila example: HD44780 LCD banner over the real 4-bit bus (raw wiring).
--
-- Pure VHDL. Instead of handing the LCD widget ready-made text, the design
-- speaks the actual HD44780 4-bit parallel protocol a real display needs:
--   • A command/data ROM holds the bytes to send: a Clear-Display command
--     (0x01) followed by the ASCII codes for ""HELLO KMILA"".
--   • A sequencer writes each byte as the HD44780 expects in 4-bit mode: the
--     HIGH nibble on DB7..DB4 latched by a rising edge on E, then the LOW
--     nibble latched by a second E pulse (exactly two E pulses per byte).
--   • RS selects command (0) vs data (1); RW is tied low (write only).
--
-- E-pulse width and the inter-step divider are sim-scaled so the whole banner
-- is written within a short run. Watch RS / E / DB in the Waveform viewer, or
-- open the Visual tab to see ""HELLO KMILA"" appear on the LCD.
library IEEE;
use IEEE.STD_LOGIC_1164.ALL;

entity lcd_banner is
    port(
        clk    : in  std_logic;
        reset  : in  std_logic;
        lcd_rs : out std_logic;                      -- 0 = command, 1 = data
        lcd_rw : out std_logic;                      -- tied low (write)
        lcd_e  : out std_logic;                      -- enable strobe
        lcd_db : out std_logic_vector(7 downto 4)    -- 4-bit data bus
    );
end lcd_banner;

architecture rtl of lcd_banner is
    constant STEP_CLKS : integer := 2;   -- clocks each micro-step is held (sim-scaled)

    -- Bytes to transmit (MSB-first binary, 8 bits each).
    type rom_t is array(0 to 11) of std_logic_vector(7 downto 0);
    constant DATA_ROM : rom_t := (
        0  => ""00000001"",   -- 0x01 Clear display (command)
        1  => ""01001000"",   -- 'H'
        2  => ""01000101"",   -- 'E'
        3  => ""01001100"",   -- 'L'
        4  => ""01001100"",   -- 'L'
        5  => ""01001111"",   -- 'O'
        6  => ""00100000"",   -- ' '
        7  => ""01001011"",   -- 'K'
        8  => ""01001101"",   -- 'M'
        9  => ""01001001"",   -- 'I'
        10 => ""01001100"",   -- 'L'
        11 => ""01000001""    -- 'A'
    );
    -- RS per entry: entry 0 is a command (0), the rest are data (1).
    constant RS_ROM : std_logic_vector(0 to 11) := ""011111111111"";

    signal byte_idx : integer range 0 to 12 := 0;  -- 12 = finished
    signal phase    : integer range 0 to 3 := 0;   -- micro-step within a byte
    signal div_cnt  : integer range 0 to STEP_CLKS := 0;
    signal rs_r     : std_logic := '0';
    signal e_r      : std_logic := '0';
    signal db_r     : std_logic_vector(7 downto 4) := ""0000"";
begin
    process(clk, reset)
        variable b : std_logic_vector(7 downto 0);
    begin
        if reset = '1' then
            byte_idx <= 0;
            phase    <= 0;
            div_cnt  <= 0;
            rs_r     <= '0';
            e_r      <= '0';
            db_r     <= ""0000"";
        elsif rising_edge(clk) then
            if byte_idx < 12 then
                if div_cnt < STEP_CLKS - 1 then
                    div_cnt <= div_cnt + 1;
                else
                    div_cnt <= 0;
                    b := DATA_ROM(byte_idx);
                    case phase is
                        when 0 =>                 -- setup HIGH nibble, E low
                            rs_r <= RS_ROM(byte_idx);
                            db_r <= b(7 downto 4);
                            e_r  <= '0';
                            phase <= 1;
                        when 1 =>                 -- E rising -> latch high nibble
                            e_r  <= '1';
                            phase <= 2;
                        when 2 =>                 -- setup LOW nibble, E low
                            e_r  <= '0';
                            db_r <= b(3 downto 0);
                            phase <= 3;
                        when others =>            -- E rising -> latch low nibble
                            e_r  <= '1';
                            phase <= 0;
                            byte_idx <= byte_idx + 1;
                    end case;
                end if;
            else
                e_r <= '0';   -- banner written; hold the bus idle
            end if;
        end if;
    end process;

    lcd_rs <= rs_r;
    lcd_rw <= '0';
    lcd_e  <= e_r;
    lcd_db <= db_r;
end rtl;
";

    private const string LCD_HELLO_KVIZ =
@"{
  ""version"": 1,
  ""designFile"": ""main.vhd"",
  ""canvas"": { ""width"": 900, ""height"": 500, ""background"": ""grid"" },
  ""components"": [
    { ""id"": ""btn-reset"", ""type"": ""button"", ""position"": { ""x"": 60,  ""y"": 60 }, ""config"": { ""label"": ""RESET"" }, ""bindings"": { ""out"": ""reset"" } },
    { ""id"": ""lcd-1"",     ""type"": ""lcd-hd44780"", ""position"": { ""x"": 60,  ""y"": 200 }, ""config"": { ""mode"": ""raw-4bit"", ""rows"": 2, ""cols"": 16 },
      ""bindings"": { ""RS"": ""lcd_rs"", ""RW"": ""lcd_rw"", ""E"": ""lcd_e"", ""DB4"": ""lcd_db[4]"", ""DB5"": ""lcd_db[5]"", ""DB6"": ""lcd_db[6]"", ""DB7"": ""lcd_db[7]"" } }
  ],
  ""settings"": { ""ringBufferTicks"": 2000, ""defaultSpeed"": ""Normal"" }
}
";

    private const string DOTMATRIX_HELLO_VHD =
@"library IEEE;
use IEEE.STD_LOGIC_1164.ALL;

-- Kmila example: controller-less 8x8 dot-matrix LED display (raw pin drive).
--
-- Pure VHDL. There is NO driver chip (no MAX7219): the design drives the bare
-- matrix pins itself. One column is lit at a time (one-hot `col`) with its 8
-- pixels on `row`; scanning fast across all eight columns paints a frame by
-- persistence of vision, and a slow counter scrolls ""HELLO KMILA"" across.
-- Outputs are registered in the clocked process; the one-hot column select is a
-- rotating register and the row data is read from a font ROM.
entity dot_matrix is
    port(
        clk   : in  std_logic;
        reset : in  std_logic;
        col   : out std_logic_vector(7 downto 0);  -- column selects (one-hot)
        row   : out std_logic_vector(7 downto 0)   -- row data for the active column
    );
end dot_matrix;

architecture rtl of dot_matrix is
    constant SCROLL_CLKS : integer := 6;  -- clocks per 1-column scroll step (sim-scaled)

    constant MSG_LEN : integer := 74;
    type msg_t is array(0 to 73) of std_logic_vector(7 downto 0);
    -- Font ROM: one column (8 rows, bit0 = top) per entry. Trailing blank
    -- columns leave a gap so the banner scrolls off cleanly.
    constant MSG : msg_t := (
        0 => ""01111111"",
        1 => ""00001000"",
        2 => ""00001000"",
        3 => ""00001000"",
        4 => ""01111111"",
        5 => ""00000000"",
        6 => ""01111111"",
        7 => ""01001001"",
        8 => ""01001001"",
        9 => ""01001001"",
        10 => ""01000001"",
        11 => ""00000000"",
        12 => ""01111111"",
        13 => ""01000000"",
        14 => ""01000000"",
        15 => ""01000000"",
        16 => ""01000000"",
        17 => ""00000000"",
        18 => ""01111111"",
        19 => ""01000000"",
        20 => ""01000000"",
        21 => ""01000000"",
        22 => ""01000000"",
        23 => ""00000000"",
        24 => ""00111110"",
        25 => ""01000001"",
        26 => ""01000001"",
        27 => ""01000001"",
        28 => ""00111110"",
        29 => ""00000000"",
        30 => ""00000000"",
        31 => ""00000000"",
        32 => ""00000000"",
        33 => ""00000000"",
        34 => ""00000000"",
        35 => ""00000000"",
        36 => ""01111111"",
        37 => ""00001000"",
        38 => ""00010100"",
        39 => ""00100010"",
        40 => ""01000001"",
        41 => ""00000000"",
        42 => ""01111111"",
        43 => ""00000010"",
        44 => ""00001100"",
        45 => ""00000010"",
        46 => ""01111111"",
        47 => ""00000000"",
        48 => ""00000000"",
        49 => ""01000001"",
        50 => ""01111111"",
        51 => ""01000001"",
        52 => ""00000000"",
        53 => ""00000000"",
        54 => ""01111111"",
        55 => ""01000000"",
        56 => ""01000000"",
        57 => ""01000000"",
        58 => ""01000000"",
        59 => ""00000000"",
        60 => ""01111110"",
        61 => ""00001001"",
        62 => ""00001001"",
        63 => ""00001001"",
        64 => ""01111110"",
        65 => ""00000000"",
        66 => ""00000000"",
        67 => ""00000000"",
        68 => ""00000000"",
        69 => ""00000000"",
        70 => ""00000000"",
        71 => ""00000000"",
        72 => ""00000000"",
        73 => ""00000000""
    );

    signal scan   : integer range 0 to 7 := 0;              -- physical column being lit
    signal offset : integer range 0 to 66 := 0;    -- left edge of visible window
    signal idx    : integer range 0 to 73 := 0;    -- ROM index = offset + scan
    signal div    : integer range 0 to SCROLL_CLKS := 0;
    signal col_r  : std_logic_vector(7 downto 0) := ""00000001"";
    signal row_r  : std_logic_vector(7 downto 0) := ""00000000"";
begin
    process(clk, reset)
    begin
        if reset = '1' then
            scan   <= 0;
            offset <= 0;
            idx    <= 0;
            div    <= 0;
            col_r  <= ""00000001"";
            row_r  <= ""00000000"";
        elsif rising_edge(clk) then
            -- Drive the current column's pixels and advance the one-hot select.
            row_r <= MSG(idx);
            col_r <= col_r(6 downto 0) & col_r(7);  -- rotate one-hot left
            -- Advance the scan column; recompute the ROM index.
            if scan = 7 then
                scan <= 0;
                idx  <= offset;          -- back to column 0 of the window
            else
                scan <= scan + 1;
                idx  <= idx + 1;
            end if;
            -- Scroll the window one column every SCROLL_CLKS clocks.
            if div < SCROLL_CLKS - 1 then
                div <= div + 1;
            else
                div <= 0;
                if offset = 66 then offset <= 0; else offset <= offset + 1; end if;
            end if;
        end if;
    end process;

    col <= col_r;
    row <= row_r;
end rtl;
";

    private const string DOTMATRIX_HELLO_KVIZ =
@"{
  ""version"": 1,
  ""designFile"": ""main.vhd"",
  ""canvas"": { ""width"": 900, ""height"": 500, ""background"": ""grid"" },
  ""components"": [
    { ""id"": ""btn-reset"", ""type"": ""button"", ""position"": { ""x"": 60, ""y"": 60 }, ""config"": { ""label"": ""RESET"" }, ""bindings"": { ""out"": ""reset"" } },
    { ""id"": ""dmx-1"", ""type"": ""dot-matrix"", ""position"": { ""x"": 60, ""y"": 180 }, ""config"": { ""rows"": 8, ""cols"": 8, ""color"": ""red"", ""brightness"": 100 },
      ""bindings"": {
        ""col0"": ""col[0]"", ""col1"": ""col[1]"", ""col2"": ""col[2]"", ""col3"": ""col[3]"", ""col4"": ""col[4]"", ""col5"": ""col[5]"", ""col6"": ""col[6]"", ""col7"": ""col[7]"",
        ""row0"": ""row[0]"", ""row1"": ""row[1]"", ""row2"": ""row[2]"", ""row3"": ""row[3]"", ""row4"": ""row[4]"", ""row5"": ""row[5]"", ""row6"": ""row[6]"", ""row7"": ""row[7]""
      } }
  ],
  ""settings"": { ""ringBufferTicks"": 2000, ""defaultSpeed"": ""Normal"" }
}
";

    private const string LCD_PANEL_VHD =
@"library IEEE;
use IEEE.STD_LOGIC_1164.ALL;

-- Kmila example: controller-less LCD glass (raw COM/SEG drive).
--
-- The HD44780 chip is GONE. The LCD is now a bare multiplexed dot-matrix glass,
-- so the design drives the physical lines itself: COM (common / backplane row
-- selects) and SEG (segment / column data). It scans the 8 rows fast enough
-- that persistence of vision shows a steady 5x8 character; a slow counter steps
-- through the letters of ""HELLO KMILA"". This is everything the HD44780 hides.
-- Outputs are registered in the clocked process: COM is a rotating one-hot row
-- select, SEG is read from a flattened glyph ROM.
entity lcd_glass is
    port(
        clk   : in  std_logic;
        reset : in  std_logic;
        com   : out std_logic_vector(7 downto 0);  -- backplane row selects (one-hot)
        seg   : out std_logic_vector(4 downto 0)   -- segment/column data for the active row
    );
end lcd_glass;

architecture rtl of lcd_glass is
    constant LETTER_CLKS : integer := 48;  -- clocks each letter is shown (sim-scaled)
    constant FONT_LEN    : integer := 88;  -- 11 letters x 8 rows, flattened

    type rp_t is array(0 to 87) of std_logic_vector(4 downto 0);
    -- Glyph ROM, entry (letter*8 + row). seg0 = left column, row0 = top.
    constant RP_FONT : rp_t := (
         0 => ""10001"",  -- H
         1 => ""10001"",
         2 => ""10001"",
         3 => ""11111"",
         4 => ""10001"",
         5 => ""10001"",
         6 => ""10001"",
         7 => ""00000"",
         8 => ""11111"",  -- E
         9 => ""00001"",
        10 => ""00001"",
        11 => ""01111"",
        12 => ""00001"",
        13 => ""00001"",
        14 => ""11111"",
        15 => ""00000"",
        16 => ""00001"",  -- L
        17 => ""00001"",
        18 => ""00001"",
        19 => ""00001"",
        20 => ""00001"",
        21 => ""00001"",
        22 => ""11111"",
        23 => ""00000"",
        24 => ""00001"",  -- L
        25 => ""00001"",
        26 => ""00001"",
        27 => ""00001"",
        28 => ""00001"",
        29 => ""00001"",
        30 => ""11111"",
        31 => ""00000"",
        32 => ""01110"",  -- O
        33 => ""10001"",
        34 => ""10001"",
        35 => ""10001"",
        36 => ""10001"",
        37 => ""10001"",
        38 => ""01110"",
        39 => ""00000"",
        40 => ""00000"",  -- space
        41 => ""00000"",
        42 => ""00000"",
        43 => ""00000"",
        44 => ""00000"",
        45 => ""00000"",
        46 => ""00000"",
        47 => ""00000"",
        48 => ""10001"",  -- K
        49 => ""01001"",
        50 => ""00101"",
        51 => ""00011"",
        52 => ""00101"",
        53 => ""01001"",
        54 => ""10001"",
        55 => ""00000"",
        56 => ""10001"",  -- M
        57 => ""11011"",
        58 => ""10101"",
        59 => ""10101"",
        60 => ""10001"",
        61 => ""10001"",
        62 => ""10001"",
        63 => ""00000"",
        64 => ""01110"",  -- I
        65 => ""00100"",
        66 => ""00100"",
        67 => ""00100"",
        68 => ""00100"",
        69 => ""00100"",
        70 => ""01110"",
        71 => ""00000"",
        72 => ""00001"",  -- L
        73 => ""00001"",
        74 => ""00001"",
        75 => ""00001"",
        76 => ""00001"",
        77 => ""00001"",
        78 => ""11111"",
        79 => ""00000"",
        80 => ""01110"",  -- A
        81 => ""10001"",
        82 => ""10001"",
        83 => ""11111"",
        84 => ""10001"",
        85 => ""10001"",
        86 => ""10001"",
        87 => ""00000""
    );

    signal scan : integer range 0 to 7 := 0;              -- COM row being scanned
    signal base : integer range 0 to 80 := 0;   -- current letter's ROM base
    signal idx  : integer range 0 to 87 := 0;   -- ROM index = base + scan
    signal div  : integer range 0 to LETTER_CLKS := 0;
    signal com_r : std_logic_vector(7 downto 0) := ""00000001"";
    signal seg_r : std_logic_vector(4 downto 0) := ""00000"";
begin
    process(clk, reset)
    begin
        if reset = '1' then
            scan <= 0;
            base <= 0;
            idx  <= 0;
            div  <= 0;
            com_r <= ""00000001"";
            seg_r <= ""00000"";
        elsif rising_edge(clk) then
            seg_r <= RP_FONT(idx);
            com_r <= com_r(6 downto 0) & com_r(7);  -- rotate one-hot row select
            if scan = 7 then
                scan <= 0;
                idx  <= base;
            else
                scan <= scan + 1;
                idx  <= idx + 1;
            end if;
            if div < LETTER_CLKS - 1 then
                div <= div + 1;
            else
                div <= 0;
                if base = 80 then base <= 0; else base <= base + 8; end if;
            end if;
        end if;
    end process;

    com <= com_r;
    seg <= seg_r;
end rtl;
";

    private const string LCD_PANEL_KVIZ =
@"{
  ""version"": 1,
  ""designFile"": ""main.vhd"",
  ""canvas"": { ""width"": 900, ""height"": 500, ""background"": ""grid"" },
  ""components"": [
    { ""id"": ""btn-reset"", ""type"": ""button"", ""position"": { ""x"": 60, ""y"": 60 }, ""config"": { ""label"": ""RESET"" }, ""bindings"": { ""out"": ""reset"" } },
    { ""id"": ""lcd-1"", ""type"": ""lcd-hd44780"", ""position"": { ""x"": 60, ""y"": 180 }, ""config"": { ""mode"": ""raw-panel"", ""glassRows"": 8, ""glassCols"": 5 },
      ""bindings"": {
        ""COM0"": ""com[0]"", ""COM1"": ""com[1]"", ""COM2"": ""com[2]"", ""COM3"": ""com[3]"", ""COM4"": ""com[4]"", ""COM5"": ""com[5]"", ""COM6"": ""com[6]"", ""COM7"": ""com[7]"",
        ""SEG0"": ""seg[0]"", ""SEG1"": ""seg[1]"", ""SEG2"": ""seg[2]"", ""SEG3"": ""seg[3]"", ""SEG4"": ""seg[4]""
      } }
  ],
  ""settings"": { ""ringBufferTicks"": 2000, ""defaultSpeed"": ""Normal"" }
}
";
}
