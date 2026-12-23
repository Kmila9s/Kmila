using Kmila.Mcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// The protocol is the process's standard output stream (StdioServerTransport writes to it directly). The engine
// and the libraries write chatter through Console.Out: point it at standard error so no stray line ever reaches
// the protocol.
Console.SetOut(Console.Error);

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services
    .AddMcpServer(o => o.ServerInfo = new() { Name = "kmila", Version = ToolGate.Version })
    .WithStdioServerTransport()
    .WithTools<DesignTools>()
    .WithTools<SimulationTools>()
#if KMILA_HAS_HARDWARE
    .WithTools<HardwareTools>()
#endif
    ;
await builder.Build().RunAsync();
