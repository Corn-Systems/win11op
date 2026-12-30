using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Win11Optimizer
{
    public enum presenceState { off, notConfigured, waiting, connected, rejected }

    // ── DISCORD RICH PRESENCE ────────────────────────────────────────────────
    // Tells the Discord app on this PC that Win11 Optimizer is open, over Discord's local named pipe.
    // Only runs while the setting is on. It sends the app's version and when it was opened, never
    // which tweaks are selected or anything about the PC. Closing the pipe clears the status.
    public static class discordPresence
    {
        // The Application ID from https://discord.com/developers/applications. It's public, not a
        // secret, and the application's name is what Discord shows after "Playing". While this is
        // empty the setting is saved but nothing is sent.
        public static readonly string clientId = "1587945266051285205";

        public static presenceState state { get; private set; } = presenceState.off;
        public static event Action stateChanged;   // raised on a background thread

        private const int opHandshake = 0, opFrame = 1, opClose = 2, opPing = 3, opPong = 4;
        private const int maxFrameBytes = 64 * 1024;
        private static readonly TimeSpan retryDelay = TimeSpan.FromSeconds(15), replyTimeout = TimeSpan.FromSeconds(10);
        private static readonly DateTimeOffset started = DateTimeOffset.UtcNow;
        private static readonly object _lock = new();
        private static CancellationTokenSource _cts;

        // Starts or stops to match the setting
        public static void apply(bool on)
        {
            lock (_lock)
            {
                if (!on || clientId.Length == 0)
                {
                    _cts?.Cancel();
                    _cts = null;
                    setState(on ? presenceState.notConfigured : presenceState.off);
                    return;
                }
                if (_cts != null) return;
                _cts = new CancellationTokenSource();
                setState(presenceState.waiting);
                var token = _cts.Token;
                _ = Task.Run(() => runAsync(token));
            }
        }

        private static void setState(presenceState s)
        {
            if (state == s) return;
            state = s;
            stateChanged?.Invoke();
        }

        // A stopped loop must not overwrite the state its replacement (or "off") has set
        private static void setState(presenceState s, CancellationToken ct)
        {
            lock (_lock) if (!ct.IsCancellationRequested) setState(s);
        }

        // Connects, stays connected, and tries again when Discord is closed or not open yet
        private static async Task runAsync(CancellationToken ct)
        {
            string lastError = null;
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using var pipe = await connectAsync(ct);
                    if (pipe != null && !await sessionAsync(pipe, ct))
                    {
                        setState(presenceState.rejected, ct);   // wrong application ID — retrying can't fix that
                        return;
                    }
                }
                catch (Exception ex)
                {
                    if (ct.IsCancellationRequested) return;
                    if (ex.Message != lastError) sessionLog.write("DISCORD", ex);   // once, not every 15 s
                    lastError = ex.Message;
                }
                setState(presenceState.waiting, ct);
                try { await Task.Delay(retryDelay, ct); } catch (OperationCanceledException) { return; }
            }
        }

        // Discord listens on the first free name of discord-ipc-0 … 9
        private static async Task<NamedPipeClientStream> connectAsync(CancellationToken ct)
        {
            for (int i = 0; i < 10; i++)
            {
                // Anonymous: this process is elevated, so whoever owns the pipe must not be able to impersonate it
                var pipe = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Anonymous);
                try
                {
                    await pipe.ConnectAsync(100, ct);
                    return pipe;
                }
                catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException) { pipe.Dispose(); }
                catch { pipe.Dispose(); throw; }
            }
            return null;
        }

        // One connection, from the handshake until Discord closes it. False when Discord refused the application ID.
        private static async Task<bool> sessionAsync(Stream pipe, CancellationToken ct)
        {
            await writeAsync(pipe, opHandshake, new { v = 1, client_id = clientId }, ct);
            using (var limit = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                limit.CancelAfter(replyTimeout);
                var (op, reply) = await readAsync(pipe, limit.Token);
                if (op == opClose)
                {
                    sessionLog.write("DISCORD: refused the connection: " + Encoding.UTF8.GetString(reply));
                    return false;
                }
            }

            await writeAsync(pipe, opFrame, new
            {
                cmd   = "SET_ACTIVITY",
                nonce = Guid.NewGuid().ToString(),
                args  = new
                {
                    pid      = Environment.ProcessId,
                    activity = new { details = "Tuning Windows", state = "v" + appInfo.version, timestamps = new { start = started.ToUnixTimeMilliseconds() } }
                }
            }, ct);
            setState(presenceState.connected, ct);

            while (true)
            {
                var (op, data) = await readAsync(pipe, ct);
                if (op == opClose) return true;
                if (op == opPing) await writeAsync(pipe, opPong, data, ct);
            }
        }

        // Frame: opcode and length (both little-endian int32), then UTF-8 JSON
        private static Task writeAsync(Stream pipe, int op, object payload, CancellationToken ct) =>
            writeAsync(pipe, op, JsonSerializer.SerializeToUtf8Bytes(payload), ct);

        private static async Task writeAsync(Stream pipe, int op, byte[] body, CancellationToken ct)
        {
            var frame = new byte[8 + body.Length];
            BinaryPrimitives.WriteInt32LittleEndian(frame, op);
            BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(4), body.Length);
            body.CopyTo(frame, 8);
            await pipe.WriteAsync(frame, ct);
        }

        private static async Task<(int op, byte[] body)> readAsync(Stream pipe, CancellationToken ct)
        {
            var head = new byte[8];
            await pipe.ReadExactlyAsync(head, ct);
            int op = BinaryPrimitives.ReadInt32LittleEndian(head), length = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(4));
            if (length is < 0 or > maxFrameBytes) throw new InvalidDataException($"Unexpected frame length {length}");
            var body = new byte[length];
            await pipe.ReadExactlyAsync(body, ct);
            return (op, body);
        }
    }
}
