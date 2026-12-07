using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace E.DynamicIsland;

public sealed class ControlServer(IslandState state, Assistant assistant, Dispatcher dispatcher, ThemeCatalog themes, TimerService timer, Action openHub, Action<string, string> showMessage)
{
    private WebApplication? _app;
    private string? _pairCode;
    private DateTime _pairExpires;
    private readonly ConcurrentDictionary<string, byte> _tokens = new();
    private readonly ConcurrentDictionary<string, (int Count, DateTime Reset)> _pairAttempts = new();
    private readonly ConcurrentDictionary<Guid, WebSocket> _sockets = new();
    private readonly ThemeCatalog _themes = themes;
    private readonly MediaSessionService _media = new();
    private readonly ConcurrentQueue<DeviceMessage> _messages = new();
    private readonly string _mobilePath = Path.Combine(AppContext.BaseDirectory, "mobile");
    private LanEndpoint? _lan;
    public string? PhoneUrl => _lan?.Url;
    public bool IsRunning { get; private set; }
    public bool HasPairedClient => !_tokens.IsEmpty;
    public string CreatePairingCode()
    {
        _pairCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        _pairExpires = DateTime.UtcNow.AddMinutes(2);
        return _pairCode;
    }
    private static string Token(HttpContext ctx)
    {
        var header = ctx.Request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..] : ctx.Request.Query["token"].ToString();
    }
    private bool Authorized(HttpContext ctx) => _tokens.ContainsKey(Token(ctx));
    public async Task StartAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [], ContentRootPath = AppContext.BaseDirectory });
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 16_384);
        _lan = state.PhoneControlEnabled ? LanEndpoint.Find() : null;
        builder.WebHost.UseUrls(_lan is null ? ["http://127.0.0.1:8765"] : ["http://127.0.0.1:8765", _lan.Url]);
        _app = builder.Build();
        _app.Use(async (ctx, next) =>
        {
            var local = ctx.Connection.RemoteIpAddress is { } remote && IPAddress.IsLoopback(remote);
            var host = ctx.Request.Host.Host;
            var origin = ctx.Request.Headers.Origin.ToString();
            if ((!local && (_lan is null || !_lan.Allows(ctx.Connection.RemoteIpAddress))) ||
                (host != "127.0.0.1" && host != "localhost" && host != _lan?.Address.ToString()) ||
                (origin.Length > 0 && !origin.Equals($"{ctx.Request.Scheme}://{ctx.Request.Host}", StringComparison.OrdinalIgnoreCase)))
            { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return; }
            ctx.Response.Headers["Cache-Control"] = "no-store";
            ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
            ctx.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self'; connect-src 'self' ws:; base-uri 'none'; frame-ancestors 'none'";
            await next();
        });
        _app.UseWebSockets();
        _app.MapGet("/", () => Results.File(Path.Combine(_mobilePath, "index.html"), "text/html"));
        _app.MapGet("/app.js", () => Results.File(Path.Combine(_mobilePath, "app.js"), "text/javascript"));
        _app.MapGet("/i18n.js", () => Results.File(Path.Combine(_mobilePath, "i18n.js"), "text/javascript"));
        _app.MapGet("/styles.css", () => Results.File(Path.Combine(_mobilePath, "styles.css"), "text/css"));
        _app.MapPost("/api/pair", async (HttpContext ctx) =>
        {
            var address = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var now = DateTime.UtcNow;
            var attempt = _pairAttempts.AddOrUpdate(address, _ => (1, now.AddMinutes(1)), (_, old) => old.Reset < now ? (1, now.AddMinutes(1)) : (old.Count + 1, old.Reset));
            if (attempt.Count > 8) return Results.StatusCode(429);
            var request = await ctx.Request.ReadFromJsonAsync<PairRequest>();
            if (request?.Code is not { Length: 6 } code || !code.All(char.IsDigit) || _pairCode is null || DateTime.UtcNow > _pairExpires ||
                !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(code), Encoding.UTF8.GetBytes(_pairCode)))
                return Results.Unauthorized();
            _pairCode = null;
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            _tokens[token] = 0;
            return Results.Json(new { token });
        });
        _app.MapGet("/api/state", (HttpContext ctx) => Authorized(ctx) ? Results.Json(Snapshot()) : Results.Unauthorized());
        _app.MapGet("/api/themes", (HttpContext ctx) => Authorized(ctx) ? Results.Json(new { active = state.Preset, themes = _themes.List() }) : Results.Unauthorized());
        _app.MapPost("/api/themes", async (HttpContext ctx) =>
        {
            if (!Authorized(ctx)) return Results.Unauthorized();
            var request = await ctx.Request.ReadFromJsonAsync<ThemeSaveRequest>();
            if (request?.Name is null) return Results.BadRequest();
            try
            {
                var dto = await dispatcher.InvokeAsync(() => new ThemeDto(state.Preset, state.Background, state.Accent, state.TextColor, state.IslandWidth, state.IslandOpacity, true, state.BackgroundStyle, false, true, state.CollapsedWidth));
                return Results.Json(_themes.Save(request.Name, dto));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return Results.BadRequest(new { error = ex.Message }); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Results.Problem("Could not save design to local storage.", statusCode: 503); }
        });
        _app.MapPost("/api/themes/{id}/apply", async (HttpContext ctx, string id) =>
        {
            if (!Authorized(ctx)) return Results.Unauthorized();
            var theme = _themes.Find(id);
            if (theme is null) return Results.NotFound();
            await dispatcher.InvokeAsync(() =>
            {
                state.Preset = theme.Name; state.Background = theme.Background; state.Accent = theme.Accent;
                state.TextColor = theme.TextColor; state.IslandWidth = theme.Width; state.IslandOpacity = theme.Opacity; state.BackgroundStyle = theme.BackgroundStyle; state.CollapsedWidth = theme.CollapsedWidth;
            });
            return Results.Json(Snapshot());
        });
        _app.MapDelete("/api/themes/{id}", (HttpContext ctx, string id) =>
        {
            if (!Authorized(ctx)) return Results.Unauthorized();
            var removed = _themes.Find(id);
            if (removed is null || !_themes.Delete(id)) return Results.NotFound();
            if (state.Preset == removed.Name) dispatcher.Invoke(() => state.Preset = "Custom Designer");
            return Results.Ok();
        });
        _app.MapPost("/api/theme", async (HttpContext ctx) =>
        {
            if (!Authorized(ctx)) return Results.Unauthorized();
            var theme = await ctx.Request.ReadFromJsonAsync<ThemeRequest>();
            if (theme is null) return Results.BadRequest();
            var valid = ThemeCatalog.ValidColor(theme.Background) && ThemeCatalog.ValidColor(theme.Accent) && ThemeCatalog.BackgroundStyles.Contains(theme.BackgroundStyle) &&
                double.IsFinite(theme.Width) && theme.Width is >= 240 and <= 650 && double.IsFinite(theme.Opacity) && theme.Opacity is >= 0.35 and <= 1;
            valid = valid && (!theme.CollapsedWidth.HasValue || (double.IsFinite(theme.CollapsedWidth.Value) && theme.CollapsedWidth.Value is >= 180 and <= 420));
            if (!valid) return Results.BadRequest(new { error = "Invalid theme values" });
            await dispatcher.InvokeAsync(() => { state.Background = theme.Background!; state.Accent = theme.Accent!; state.IslandWidth = theme.Width; state.IslandOpacity = theme.Opacity; state.BackgroundStyle = theme.BackgroundStyle; if (theme.CollapsedWidth.HasValue) state.CollapsedWidth = theme.CollapsedWidth.Value; state.Preset = "Custom Designer"; });
            return Results.Json(Snapshot());
        });
        _app.MapPost("/api/command", async (HttpContext ctx) =>
        {
            if (!Authorized(ctx)) return Results.Unauthorized();
            var command = await ctx.Request.ReadFromJsonAsync<CommandRequest>();
            if (command is null) return Results.BadRequest();
            if (command.Id is "media.previous" or "media.playpause" or "media.next")
            {
                var action = command.Id == "media.previous" ? "previous" : command.Id == "media.next" ? "next" : "playpause";
                bool handled;
                try { handled = await _media.ControlAsync(action); }
                catch { handled = false; }
                if (!handled) await dispatcher.InvokeAsync(() =>
                {
                    if (action == "next") WindowsControl.MediaNext();
                    else if (action == "previous") WindowsControl.MediaPrevious();
                    else WindowsControl.MediaPlayPause();
                });
                return Results.Json(new { result = handled ? "Media command sent." : "Windows media key sent; the player may not support next or previous." });
            }
            var result = await dispatcher.InvokeAsync(() => command.Id switch
            {
                "volume.up" => Act(WindowsControl.VolumeUp, "Volume up command sent."),
                "volume.down" => Act(WindowsControl.VolumeDown, "Volume down command sent."),
                "volume.mute" => Act(WindowsControl.Mute, "Mute command sent."),
                "call.mic" => CallControlService.Toggle(state.CallApp, false),
                "call.camera" => CallControlService.Toggle(state.CallApp, true),
                "island.always" => Act(() => state.AlwaysVisible = !state.AlwaysVisible, "Island visibility changed."),
                "game.toggle" => Act(() => state.GamingMode = !state.GamingMode, state.GamingMode ? "Gaming Mode turned off." : "Gaming Mode turned on."),
                "system.lock" => WindowsControl.LockScreen(),
                "app.settings" => WindowsControl.Open("settings"),
                "app.explorer" => WindowsControl.Open("explorer"),
                "app.notepad" => WindowsControl.Open("notepad"),
                "app.calculator" => WindowsControl.Open("calculator"),
                "app.hub" => Act(openHub, "Apex Hub opened on the PC."),
                _ => "Unsupported command."
            });
            return Results.Json(new { result });
        });
        _app.MapPost("/api/call-app", async (HttpContext ctx) =>
        {
            if (!Authorized(ctx)) return Results.Unauthorized();
            var request = await ctx.Request.ReadFromJsonAsync<CallAppRequest>();
            if (request?.App is not ("Teams" or "Zoom")) return Results.BadRequest();
            await dispatcher.InvokeAsync(() => state.CallApp = request.App);
            return Results.Json(Snapshot());
        });
        _app.MapPost("/api/timer", async (HttpContext ctx) =>
        {
            if (!Authorized(ctx)) return Results.Unauthorized();
            var request = await ctx.Request.ReadFromJsonAsync<TimerRequest>();
            if (request is null) return Results.BadRequest();
            if (request.Action == "start" && request.Minutes is >= 1 and <= 120)
                await dispatcher.InvokeAsync(() => timer.Start(request.Minutes));
            else if (request.Action == "pause") await dispatcher.InvokeAsync(timer.PauseOrResume);
            else if (request.Action == "reset") await dispatcher.InvokeAsync(timer.Reset);
            else return Results.BadRequest();
            return Results.Json(Snapshot());
        });
        _app.MapPost("/api/chat", async (HttpContext ctx) =>
        {
            if (!Authorized(ctx)) return Results.Unauthorized();
            var request = await ctx.Request.ReadFromJsonAsync<ChatRequest>();
            if (request?.Text is null || request.Text.Length > 500) return Results.BadRequest();
            var reply = await dispatcher.InvokeAsync(() => assistant.Handle(request.Text));
            return Results.Json(new { reply });
        });
        _app.MapPost("/api/messages", async (HttpContext ctx) =>
        {
            if (!Authorized(ctx)) return Results.Unauthorized();
            var request = await ctx.Request.ReadFromJsonAsync<MessageRequest>();
            var text = request?.Text?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length > 500) return Results.BadRequest(new { error = "Message must be 1–500 characters." });
            AddMessage("PHONE", text);
            await dispatcher.InvokeAsync(() => showMessage("PHONE", text));
            return Results.Json(new { messages = _messages.ToArray() });
        });
        _app.MapPost("/api/revoke", (HttpContext ctx) =>
        {
            if (!Authorized(ctx)) return Results.Unauthorized();
            var token = Token(ctx);
            _tokens.TryRemove(token, out _);
            return Results.Ok();
        });
        _app.Map("/ws", async ctx =>
        {
            if (!Authorized(ctx)) { ctx.Response.StatusCode = 401; return; }
            if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
            using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
            var id = Guid.NewGuid(); _sockets[id] = socket;
            try { var buffer = new byte[256]; while (socket.State == WebSocketState.Open) { var result = await socket.ReceiveAsync(buffer, ctx.RequestAborted); if (result.MessageType == WebSocketMessageType.Close) break; } }
            catch (OperationCanceledException) { }
            finally { _sockets.TryRemove(id, out _); }
        });
        await _app.StartAsync();
        IsRunning = true;
    }
    private static string Act(Action action, string text) { action(); return text; }
    private object Snapshot() => new { state.Preset, state.Background, state.Accent, state.BackgroundStyle, state.IslandWidth, state.CollapsedWidth, state.IslandOpacity, state.Cpu, state.Ram, state.Fps, state.GamingMode, state.Clock, state.DateLabel, state.Status, state.IsRecording, state.WakeWordEnabled, state.CameraActive, state.MicrophoneActive, state.MediaTitle, state.MediaArtist, state.MediaPlaying, state.CallApp, state.AlwaysVisible, state.BatteryLabel, state.TimerLabel, state.TimerActive, state.TimerRunning, Messages = _messages.ToArray() };
    public void PostComputerMessage(string text) => AddMessage("PC", text);
    private void AddMessage(string source, string text)
    {
        _messages.Enqueue(new DeviceMessage(source, text, DateTimeOffset.Now.ToString("HH:mm")));
        while (_messages.Count > 30) _messages.TryDequeue(out _);
        Publish();
    }
    public void Publish()
    {
        var data = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(Snapshot(), new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        foreach (var socket in _sockets.Values)
            if (socket.State == WebSocketState.Open) _ = Send(socket, data);
    }
    private static async Task Send(WebSocket socket, byte[] data) { try { await socket.SendAsync(data, WebSocketMessageType.Text, true, CancellationToken.None); } catch { } }
    public async Task StopAsync()
    {
        IsRunning = false;
        if (_app is not null) { await _app.StopAsync(); await _app.DisposeAsync(); _app = null; }
        _lan = null; _pairCode = null; _tokens.Clear(); _sockets.Clear(); _messages.Clear();
    }
    private sealed record PairRequest(string? Code);
    private sealed record ThemeRequest(string? Background, string? Accent, double Width, double Opacity, string BackgroundStyle = "Solid", double? CollapsedWidth = null);
    private sealed record ThemeSaveRequest(string? Name);
    private sealed record CommandRequest(string? Id);
    private sealed record CallAppRequest(string? App);
    private sealed record TimerRequest(string? Action, int Minutes = 0);
    private sealed record ChatRequest(string? Text);
    private sealed record MessageRequest(string? Text);
    private sealed record DeviceMessage(string Source, string Text, string Time);
}
