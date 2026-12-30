using PixelDisplay.Core;

namespace PixelDisplay;

/// <summary>Bluetooth-Verbindung. Ereignisse können auf jedem Thread eintreffen.</summary>
interface ITransport
{
    /// <summary>null, sobald Bluetooth bereit ist, sonst der Grund (Schlüssel für die Übersetzung).</summary>
    event Action<string?>? Ready;
    event Action<string, string, int>? Found;
    event Action<byte[]>? Received;
    event Action? Lost;
    void Start();
    void Scan(bool on);
    /// <summary>Verbindet, auch wenn das Gerät erst später auftaucht. Liefert den Namen.</summary>
    Task<string> Connect(string id, CancellationToken cancel);
    void Disconnect();
    /// <summary>So viele Bytes passen in ein Paket.</summary>
    int MaxChunk { get; }
    Task Write(byte[] data);
}

class LinkException(string message, bool noReply = false) : Exception(message) { public bool NoReply => noReply; }

/// <summary>Verhält sich wie ein echtes 64 × 16-Display, für Tests und zum Ausprobieren mit <c>--demo</c>.</summary>
sealed class DemoTransport : ITransport
{
    public event Action<string?>? Ready;
    public event Action<string, string, int>? Found;
    public event Action<byte[]>? Received;
    public event Action? Lost { add { } remove { } }
    public int MaxChunk => 244;
    /// <summary>Alle vollständig empfangenen Befehle, für die Selbstprüfung.</summary>
    public List<byte[]> Log { get; } = [];
    private readonly List<byte> buffer = [];
    private long received;

    public void Start() => Ready?.Invoke(null);
    public async void Scan(bool on) { if (!on) return; await Task.Delay(400); Found?.Invoke("DEMO", "LED_BLE_DEMO", -52); }
    public async Task<string> Connect(string id, CancellationToken cancel) { await Task.Delay(300, cancel); buffer.Clear(); return "LED_BLE_DEMO"; }
    public void Disconnect() { }
    public async Task Write(byte[] data)
    {
        await Task.Delay(8);
        buffer.AddRange(data);
        while (buffer.Count >= 2 && buffer.Count >= (buffer[0] | buffer[1] << 8))
        {
            var b = buffer.Take(buffer[0] | buffer[1] << 8).ToArray();
            buffer.RemoveRange(0, b.Length);
            Log.Add(b);
            var upload = b.Length > 15 && (b[2] is 2 or 3 && b[3] == 0 || b[2] == 0 && b[3] == 1);
            byte[]? reply = (b[2], b[3], upload) switch
            {
                (1, 0x80, _) => [9, 0, 1, 0x80, 131, 0, 0, 0, 0],
                (5, 0x80, _) when b.Length == 4 => [8, 0, 5, 0x80, 1, 7, 2, 3],
                (5, 1, _) or (4, 1, _) => null,
                (_, _, true) => [5, 0, b[2], b[3], Finished(b) ? (byte)3 : (byte)1],
                _ => [5, 0, b[2], b[3], 1],
            };
            if (reply != null) Received?.Invoke(reply);
        }
    }
    private bool Finished(byte[] b)
    {
        if (b[4] == 0) received = 0;
        received += b.Length - 15;
        return received >= BitConverter.ToUInt32(b, 5);
    }
}
