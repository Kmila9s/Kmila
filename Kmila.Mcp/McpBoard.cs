using Kmila.Shared.Services.Board;

namespace Kmila.Mcp;

/// <summary>
/// The server's one board (UI2-G2, P21): the board tools act on it and every load carries its blocks library as implicit
/// sources (P26), so a design with <c>use work.kmila_hw.all</c> checks, runs and maps without copying the files. Null when
/// kmila-mcp is built without the KmilaHardware sibling; then a design that uses the library carries its files.
/// </summary>
internal static class McpBoard
{
#if KMILA_HAS_HARDWARE
    // One board connection for the whole server, as a board takes one session at a time.
    internal static readonly IBoardHost? Host = new Kmila.Board.BoardService();
#else
    internal static readonly IBoardHost? Host = null;
#endif
}
