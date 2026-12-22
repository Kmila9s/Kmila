using Kmila.Shared.Data;
using Kmila.Shared.Models;
using Kmila.Shared.Services.Agents;
using Kmila.Shared.Services.Api;

namespace Kmila.Web.Agents;

/// <summary>
/// UI2-F3: <c>/mcp</c>, the MCP endpoint (Streamable HTTP) through which an agent uses the open Kmila. Off until the user
/// turns agents on in Settings › Agents; only from this machine (loopback); always with the token shown there; and cut
/// at once when the user presses «Stop» in the band.
/// </summary>
public static class AgentEndpoint
{
    /// <summary>Where the endpoint listens.</summary>
    public const string Path = "/mcp";

    /// <summary>Registers the MCP server, its tools and the agents' services.</summary>
    public static IServiceCollection AddAgentEndpoint(this IServiceCollection services)
    {
        services.AddScoped<AgentWorkspace>();
        services.AddSingleton<AgentRunCache>();
        services.AddMcpServer(o => o.ServerInfo = new() { Name = "kmila", Version = "1" })
            .WithHttpTransport(o => o.Stateless = true)
            .WithTools<AgentTools>();
        return services;
    }

    /// <summary>Maps <see cref="Path"/> behind its gate.</summary>
    public static void MapAgentEndpoint(this WebApplication app)
    {
        app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments(Path, StringComparison.OrdinalIgnoreCase), branch => branch.Use(async (ctx, next) =>
        {
            var bridge = ctx.RequestServices.GetRequiredService<AgentBridge>();
            var refused =
                ctx.Connection.RemoteIpAddress is { } ip && !System.Net.IPAddress.IsLoopback(ip)
                    ? ApiResponse.Json(403, new ApiError { Error = "agents_local_only", Detail = $"agents reach Kmila only from this machine (the call came from {ip})" })
                : bridge.Refusal() is { } why
                    ? ApiResponse.Json(503, new ApiError { Error = "agents_unavailable", Detail = why })
                : SimulationApiHandlers.CheckAuth(bridge.Token, name => ctx.Request.Headers.TryGetValue(name, out var v) ? v.ToString() : null);
            if (refused is not null)
            {
                ctx.Response.StatusCode = refused.StatusCode;
                ctx.Response.ContentType = refused.ContentType;
                await ctx.Response.WriteAsync(refused.Body);
                return;
            }
            // «Stop» in the band cuts this call or stream at once.
            using var cut = bridge.StopToken.Register(ctx.Abort);
            await next();
        }));
        app.MapMcp(Path);
    }

    /// <summary>Reads the saved agent settings into the bridge (at start); a failure keeps agents off, with the reason.</summary>
    public static async Task LoadSettingsAsync(ApplicationDbContext db, AgentBridge bridge)
    {
        var enabled = await db.GetSettingAsync(AppSettings.KEY_AGENTS_ENABLED);
        var token = await db.GetSettingAsync(AppSettings.KEY_AGENTS_TOKEN);
        bridge.Configure(string.Equals(enabled, "true", StringComparison.OrdinalIgnoreCase), token);
    }

    /// <summary>
    /// Tells the bridge where this Kmila serves <see cref="Path"/> (Settings shows the address and how to add it to an
    /// agent): the first address the server listens on, with a wildcard host as <c>127.0.0.1</c>.
    /// </summary>
    public static void Announce(WebApplication app)
    {
        var addresses = app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>()
            .Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()?.Addresses;
        var first = addresses?.FirstOrDefault(a => a.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) ?? addresses?.FirstOrDefault();
        if (first is null || !Uri.TryCreate(first.Replace("*", "127.0.0.1", StringComparison.Ordinal).Replace("+", "127.0.0.1", StringComparison.Ordinal), UriKind.Absolute, out var uri))
        {
            app.Logger.LogWarning("[Agents] the server's address is not known ({Addresses}); Settings › Agents cannot show where /mcp is",
                addresses is null ? "none" : string.Join(", ", addresses));
            return;
        }
        var host = uri.Host is "0.0.0.0" or "[::]" or "::" ? "127.0.0.1" : uri.Host;
        app.Services.GetRequiredService<AgentBridge>().EndpointUrl = $"{uri.Scheme}://{host}:{uri.Port}{Path}";
    }

}
