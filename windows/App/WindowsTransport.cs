#if WINDOWS
using System.Runtime.InteropServices.WindowsRuntime;
using PixelDisplay.Core;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Radios;

namespace PixelDisplay;

/// <summary>Bluetooth LE über die Schnittstelle von Windows 10 und 11. Das Display muss nicht gekoppelt werden.</summary>
sealed class WindowsTransport : ITransport
{
    public event Action<string?>? Ready;
    public event Action<string, string, int>? Found;
    public event Action<byte[]>? Received;
    public event Action? Lost;

    private static readonly Guid WriteId = BluetoothUuidHelper.FromShortId(0xFA02), NotifyId = BluetoothUuidHelper.FromShortId(0xFA03);
    private readonly Dictionary<ulong, string> names = [];
    private readonly Dictionary<ulong, BluetoothAddressType> types = [];
    private readonly object gate = new();
    private Radio? radio;
    private BluetoothLEAdvertisementWatcher? watcher;
    private bool scanning;
    private int searching;
    private event Action<ulong>? Seen;

    private BluetoothLEDevice? device;
    private GattSession? session;
    private readonly List<GattDeviceService> services = [];
    private GattCharacteristic? write, notify;

    public int MaxChunk => Math.Min(244, Math.Max(20, (session?.MaxPduSize ?? 23) - 3));

    public async void Start()
    {
        // Ein USB-Adapter kann auch später noch eingesteckt werden.
        for (; ; await Task.Delay(5000))
        {
            try
            {
                if (await BluetoothAdapter.GetDefaultAsync() is not { IsLowEnergySupported: true } adapter) { Ready?.Invoke("Dieser PC unterstützt kein Bluetooth LE"); continue; }
                radio = await adapter.GetRadioAsync();
                if (radio != null) radio.StateChanged += (r, _) => Report(r);
                Report(radio);
                return;
            }
            catch (Exception e) { Log.Write($"Bluetooth: {e.GetType().Name} {e.HResult:X8} {e.Message}"); Ready?.Invoke("Dieser PC unterstützt kein Bluetooth LE"); }
        }
    }
    private void Report(Radio? r)
    {
        var on = r == null || r.State == RadioState.On;
        Log.Write($"Bluetooth: {r?.State}");
        Ready?.Invoke(on ? null : "Bluetooth ist ausgeschaltet");
        lock (gate) { if (on) Restart(); }
    }

    public void Scan(bool on) { lock (gate) { scanning = on; Restart(); } }
    private void Restart()
    {
        var needed = scanning || searching > 0;
        if (needed && watcher?.Status is BluetoothLEAdvertisementWatcherStatus.Started or BluetoothLEAdvertisementWatcherStatus.Created) return;
        if (watcher != null) { watcher.Received -= OnAdvertisement; try { watcher.Stop(); } catch (Exception) { } watcher = null; }
        if (!needed) return;
        // „Active“ fragt auch den Namen ab, den manche Displays erst auf Nachfrage senden.
        watcher = new() { ScanningMode = BluetoothLEScanningMode.Active };
        watcher.Received += OnAdvertisement;
        try { watcher.Start(); } catch (Exception e) { Log.Write($"Suche: {e.HResult:X8} {e.Message}"); watcher = null; }
    }
    private void OnAdvertisement(BluetoothLEAdvertisementWatcher w, BluetoothLEAdvertisementReceivedEventArgs a)
    {
        string? name;
        lock (gate)
        {
            types[a.BluetoothAddress] = a.BluetoothAddressType;
            if (a.Advertisement.LocalName is { Length: > 0 } n) names[a.BluetoothAddress] = n;
            names.TryGetValue(a.BluetoothAddress, out name);
        }
        Seen?.Invoke(a.BluetoothAddress);
        if (name != null) Found?.Invoke(a.BluetoothAddress.ToString("X12"), name, a.RawSignalStrengthInDBm);
    }

    /// <summary>Windows verbindet nur zuverlässig, wenn das Gerät gerade zu sehen ist. Darum immer erst danach suchen.</summary>
    private async Task WaitUntilSeen(ulong address, CancellationToken cancel)
    {
        var seen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Check(ulong a) { if (a == address) seen.TrySetResult(); }
        Seen += Check;
        lock (gate) { searching++; Restart(); }
        try
        {
            // Bricht Windows die Suche ab, etwa nach dem Ruhezustand, beginnt sie von vorn.
            while (await Task.WhenAny(seen.Task, Task.Delay(3000, cancel)) != seen.Task) { cancel.ThrowIfCancellationRequested(); lock (gate) Restart(); }
        }
        finally { Seen -= Check; lock (gate) { searching--; Restart(); } }
    }

    /// <summary>Ein abgebrochener Versuch muss aufgeräumt haben, bevor der nächste beginnt.</summary>
    private readonly SemaphoreSlim turn = new(1);

    public async Task<string> Connect(string id, CancellationToken cancel)
    {
        var address = Convert.ToUInt64(id, 16);
        await turn.WaitAsync(cancel);
        try
        {
            await WaitUntilSeen(address, cancel);
            for (var attempt = 1; ; attempt++)
            {
                try { var name = await Open(address, cancel); cancel.ThrowIfCancellationRequested(); Log.Write($"Verbunden, {MaxChunk} Bytes je Paket"); return name; }
                catch (Exception e) when (e is not (OperationCanceledException or LinkException) && attempt < 3) { Log.Write($"Versuch {attempt}: {e.GetType().Name} {e.HResult:X8} {e.Message}"); Disconnect(); await Task.Delay(500, cancel); }
            }
        }
        catch { Disconnect(); throw; }
        finally { turn.Release(); }
    }
    private async Task<string> Open(ulong address, CancellationToken cancel)
    {
        BluetoothAddressType type;
        lock (gate) type = types.GetValueOrDefault(address, BluetoothAddressType.Public);
        device = await BluetoothLEDevice.FromBluetoothAddressAsync(address, type).AsTask(cancel) ?? throw new IOException("BluetoothLEDevice");
        session = await GattSession.FromDeviceIdAsync(device.BluetoothDeviceId).AsTask(cancel);
        session.MaintainConnection = true;
        var found = await device.GetGattServicesAsync(BluetoothCacheMode.Uncached).AsTask(cancel);
        services.AddRange(found.Services);
        Log.Write($"Dienste: {found.Status}, {string.Join(", ", services.Select(s => s.Uuid.ToString()[4..8]))}");
        if (found.Status != GattCommunicationStatus.Success) throw new IOException($"GATT {found.Status}");
        foreach (var s in services)
        {
            var list = await s.GetCharacteristicsAsync(BluetoothCacheMode.Uncached).AsTask(cancel);
            Log.Write($"  {s.Uuid.ToString()[4..8]}: {list.Status}, {string.Join(", ", list.Characteristics.Select(c => $"{c.Uuid.ToString()[4..8]} ({c.CharacteristicProperties})"))}");
            if (list.Status != GattCommunicationStatus.Success) continue; // Systemdienste gibt Windows nicht frei
            foreach (var c in list.Characteristics) { if (c.Uuid == WriteId) write = c; if (c.Uuid == NotifyId) notify = c; }
        }
        if (write == null || notify == null) throw new LinkException(Localization.Tr("Dieses Gerät ist kein iPixel-Display"));
        notify.ValueChanged += OnValue;
        var status = await notify.WriteClientCharacteristicConfigurationDescriptorAsync(GattClientCharacteristicConfigurationDescriptorValue.Notify).AsTask(cancel);
        if (status != GattCommunicationStatus.Success) throw new IOException($"Notify {status}");
        device.ConnectionStatusChanged += OnStatus;
        if (device.ConnectionStatus != BluetoothConnectionStatus.Connected) throw new IOException("Disconnected");
        lock (gate) return names.GetValueOrDefault(address) ?? device.Name;
    }
    private void OnValue(GattCharacteristic c, GattValueChangedEventArgs a) => Received?.Invoke(a.CharacteristicValue.ToArray());
    private void OnStatus(BluetoothLEDevice d, object _) { if (d == device && d.ConnectionStatus == BluetoothConnectionStatus.Disconnected) Lost?.Invoke(); }

    /// <summary>Windows trennt erst, wenn alle Dienste und das Gerät freigegeben sind.</summary>
    public void Disconnect()
    {
        if (notify != null) notify.ValueChanged -= OnValue;
        if (device != null) device.ConnectionStatusChanged -= OnStatus;
        write = notify = null;
        foreach (var s in services) try { s.Dispose(); } catch (Exception) { }
        services.Clear();
        session?.Dispose(); session = null;
        device?.Dispose(); device = null;
    }

    public async Task Write(byte[] data)
    {
        if (write is not { } c) throw new LinkException(Localization.Tr("Verbindung getrennt"));
        var option = c.CharacteristicProperties.HasFlag(GattCharacteristicProperties.Write) ? GattWriteOption.WriteWithResponse : GattWriteOption.WriteWithoutResponse;
        try
        {
            var r = await c.WriteValueWithResultAsync(data.AsBuffer(), option).AsTask().WaitAsync(TimeSpan.FromSeconds(8));
            if (r.Status != GattCommunicationStatus.Success) Log.Write($"Senden: {r.Status} {r.ProtocolError}");
            if (r.Status != GattCommunicationStatus.Success) throw new LinkException(Localization.Tr("Verbindung getrennt"));
        }
        catch (TimeoutException) { throw new LinkException(Localization.Tr("Zeitüberschreitung beim Senden")); }
        catch (ObjectDisposedException) { throw new LinkException(Localization.Tr("Verbindung getrennt")); }
    }
}
#endif
