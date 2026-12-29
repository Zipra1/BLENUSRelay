using System.Text;
using InTheHand.Bluetooth;

namespace OpenShock.LocalRelay.Services;

public sealed class NusClient
{
    private static readonly Guid NusService =
        Guid.Parse("6e400001-b5a3-f393-e0a9-e50e24dcca9e");
    private static readonly Guid NusRx =
        Guid.Parse("6e400002-b5a3-f393-e0a9-e50e24dcca9e");
    private static readonly Guid NusTx =
        Guid.Parse("6e400003-b5a3-f393-e0a9-e50e24dcca9e");

    private BluetoothDevice? _device;
    private GattCharacteristic? _writeCharacteristic;
    private GattCharacteristic? _notifyCharacteristic;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public bool IsConnected => _device?.Gatt.IsConnected == true;

    public event Action<string>? TextReceived;
    public event Action<Exception>? CommunicationError;

    public Task<IReadOnlyCollection<BluetoothDevice>> ScanAsync()
    {
        var options = new RequestDeviceOptions
        {
            AcceptAllDevices = true
        };

        return Bluetooth.ScanForDevicesAsync(options, CancellationToken.None);
    }

    public async Task ConnectAsync(BluetoothDevice device)
    {
        _device = device;

        await _device.Gatt.ConnectAsync();

        var service = await _device.Gatt.GetPrimaryServiceAsync(NusService)
            ?? throw new InvalidOperationException("The device does not expose NUS.");

        _writeCharacteristic = await service.GetCharacteristicAsync(NusRx)
            ?? throw new InvalidOperationException("NUS RX characteristic was not found.");

        _notifyCharacteristic = await service.GetCharacteristicAsync(NusTx)
            ?? throw new InvalidOperationException("NUS TX characteristic was not found.");

        _notifyCharacteristic.CharacteristicValueChanged += OnNotification;
        await _notifyCharacteristic.StartNotificationsAsync();
    }

    private void OnNotification(
        object? sender,
        GattCharacteristicValueChangedEventArgs args)
    {
        if (args.Error is not null)
        {
            CommunicationError?.Invoke(args.Error);
            return;
        }

        if (args.Value is { Length: > 0 } bytes)
            TextReceived?.Invoke(Encoding.UTF8.GetString(bytes));
    }

    public async Task SendTextAsync(string text)
    {
        var characteristic = _writeCharacteristic
            ?? throw new InvalidOperationException("Connect to a NUS device first.");

        var bytes = Encoding.UTF8.GetBytes(text);

        // 20-byte chunks?
        await _writeLock.WaitAsync();
        try
        {
            for (var offset = 0; offset < bytes.Length;)
            {
                var count = Math.Min(20, bytes.Length - offset);
                var chunk = new byte[count];
                Array.Copy(bytes, offset, chunk, 0, count);

                if ((characteristic.Properties & GattCharacteristicProperties.Write) != 0)
                    await characteristic.WriteValueWithResponseAsync(chunk);
                else if ((characteristic.Properties &
                          GattCharacteristicProperties.WriteWithoutResponse) != 0)
                    await characteristic.WriteValueWithoutResponseAsync(chunk);
                else
                    throw new InvalidOperationException("NUS RX does not support writing.");

                offset += count;
            }
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task SendMemoryStringAsync(MemoryStream input)
    {
        var characteristic = _writeCharacteristic
            ?? throw new InvalidOperationException("Connect to a NUS device first.");

        var bytes = input.ToArray();

        // 20-byte chunks
        await _writeLock.WaitAsync();
        try
        {
            for (var offset = 0; offset < bytes.Length;)
            {
                var count = Math.Min(20, bytes.Length - offset);
                var chunk = new byte[count];
                Array.Copy(bytes, offset, chunk, 0, count);

                if ((characteristic.Properties & GattCharacteristicProperties.Write) != 0)
                    // should do something here. responses are important for verifying the shock was sent.
                    await characteristic.WriteValueWithResponseAsync(chunk);
                else if ((characteristic.Properties &
                          GattCharacteristicProperties.WriteWithoutResponse) != 0)
                    await characteristic.WriteValueWithoutResponseAsync(chunk);
                else
                    throw new InvalidOperationException("NUS RX does not support writing.");

                offset += count;
            }
        }
        finally
        {
            _writeLock.Release();
        }
    }
}