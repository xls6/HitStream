using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace HitStream;

public sealed class DiscordRpcClient : IDisposable
{
    private NamedPipeClientStream? _pipe;
    private string _clientId = "";
    private readonly long _startTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    private readonly int _pid = Process.GetCurrentProcess().Id;

    public bool IsConnected => _pipe is { IsConnected: true };
    public string StatusText { get; private set; } = "Disabled";

    public void UpdateConfig(bool enabled, string clientId)
    {
        string id = (clientId ?? "").Trim();
        if (!enabled)
        {
            Disconnect();
            StatusText = "Disabled";
            return;
        }

        if (id.Length == 0)
        {
            Disconnect();
            StatusText = "Enter Client ID";
            return;
        }

        if (_clientId != id)
        {
            Disconnect();
            _clientId = id;
        }

        if (!IsConnected)
            TryConnect();
    }

    public void UpdatePresence(
        int keyCount,
        int currentKps,
        int sessionPeak,
        long sessionTotal,
        int allTimePeak,
        long allTimeTotal,
        string? imageKey)
    {
        if (_clientId.Length == 0 || (!IsConnected && !TryConnect()))
            return;

        try
        {
            var activity = new Dictionary<string, object>
            {
                ["details"] = $"{keyCount}K Mania • {currentKps} KPS (Peak: {sessionPeak})",
                ["state"] = $"Session: {sessionTotal:N0} • All-Time: {allTimeTotal:N0}",
                ["timestamps"] = new { start = _startTimestamp }
            };

            string? asset = string.IsNullOrWhiteSpace(imageKey) ? null : imageKey.Trim();
            if (asset != null)
            {
                activity["assets"] = new
                {
                    large_image = asset,
                    large_text = $"HitStream • All-Time Peak: {allTimePeak} KPS"
                };
            }

            var payload = new
            {
                cmd = "SET_ACTIVITY",
                args = new { pid = _pid, activity },
                nonce = Guid.NewGuid().ToString("N")
            };

            SendFrame(1, JsonSerializer.Serialize(payload));
            StatusText = "Connected";
        }
        catch
        {
            Disconnect();
            StatusText = "Disconnected (retrying...)";
        }
    }

    private bool TryConnect()
    {
        for (int i = 0; i < 10; i++)
        {
            NamedPipeClientStream? candidate = null;
            try
            {
                candidate = new NamedPipeClientStream(".", $"discord-ipc-{i}", PipeDirection.InOut, PipeOptions.None);
                candidate.Connect(120);
                _pipe = candidate;

                SendFrame(0, JsonSerializer.Serialize(new { v = 1, client_id = _clientId }));
                DrainFrame();
                StatusText = "Connected";
                return true;
            }
            catch
            {
                candidate?.Dispose();
                _pipe = null;
            }
        }

        StatusText = "Discord not detected";
        return false;
    }

    private void SendFrame(int opCode, string json)
    {
        if (_pipe is not { IsConnected: true })
            throw new InvalidOperationException();

        byte[] data = Encoding.UTF8.GetBytes(json);
        byte[] header = new byte[8];
        BitConverter.GetBytes(opCode).CopyTo(header, 0);
        BitConverter.GetBytes(data.Length).CopyTo(header, 4);

        _pipe.Write(header, 0, header.Length);
        _pipe.Write(data, 0, data.Length);
        _pipe.Flush();
    }

    private void DrainFrame()
    {
        if (_pipe is not { IsConnected: true }) return;

        byte[] header = new byte[8];
        if (ReadExact(_pipe, header, 8) < 8) return;

        int len = BitConverter.ToInt32(header, 4);
        if (len > 0 && len < 65536)
            ReadExact(_pipe, new byte[len], len);
    }

    private static int ReadExact(Stream stream, byte[] buffer, int count)
    {
        int total = 0;
        while (total < count)
        {
            int n = stream.Read(buffer, total, count - total);
            if (n <= 0) break;
            total += n;
        }
        return total;
    }

    public void Disconnect()
    {
        try { _pipe?.Dispose(); }
        catch { }
        finally { _pipe = null; }
    }

    public void Dispose() => Disconnect();
}
