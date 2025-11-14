using ximc;
using static ximc.API;

public class EngineControllerXims : IDisposable
{
    private int device = -1;
    private bool disposed = false;

    public EngineControllerXims()
    {
        // Поиск устройств
        IntPtr enumPtr = enumerate_devices((int)Flags.ENUMERATE_PROBE, null);
        int count = get_device_count(enumPtr);

        if (count == 0)
            throw new InvalidOperationException("Устройства не найдены!");

        Console.WriteLine($"Найдено устройств: {count}");
        for (int i = 0; i < count; i++)
            Console.WriteLine($"[{i}] {get_device_name(enumPtr, i)}");

        Console.Write("Введите номер устройства: ");
        int index = Convert.ToInt32(Console.ReadLine());

        if (index < 0 || index >= count)
            throw new ArgumentOutOfRangeException(nameof(index), "Неверный индекс устройства!");

        string devName = get_device_name(enumPtr, index);

        free_enumerate_devices(enumPtr);

        // Открываем устройство
        device = open_device(devName);
        if (device <= 0)
            throw new InvalidOperationException($"Ошибка при открытии устройства: {devName}");

        // Информация
        device_information_t di;
        if (get_device_information(device, out di) == Result.ok)
            Console.WriteLine($"Подключено: {di.Manufacturer} {di.ProductDescription}");

        set_logging_callback(LoggingCallback, IntPtr.Zero);
    }

    private void EnsureConnected()
    {
        if (device <= 0)
            throw new InvalidOperationException("Устройство не открыто.");
    }

    // Текущая позиция
    public int GetPosition()
    {
        EnsureConnected();

        status_t status;
        var res = get_status(device, out status);

        if (res != Result.ok)
            throw new InvalidOperationException($"Ошибка чтения статуса: {res}");

        return status.CurPosition;
    }

    public void PrintStatus()
    {
        Console.WriteLine($"Позиция: {GetPosition()}");
    }

    // Сброс в ноль
    public void SetZero()
    {
        EnsureConnected();

        var res = command_zero(device);
        if (res != Result.ok)
            throw new InvalidOperationException($"Ошибка сброса позиции: {res}");
    }

    // Перемещение
    public void Move(int shift)
    {
        EnsureConnected();

        var res = command_move(device, shift, 0);
        if (res != Result.ok)
            throw new InvalidOperationException($"Ошибка при движении: {res}");

        WaitStop();
    }

    // Перемещение в абсолютную позицию
    public void MoveTo(int position)
    {
        EnsureConnected();

        var res = command_move(device, position, 0);
        if (res != Result.ok)
            throw new InvalidOperationException($"Ошибка при движении к позиции: {res}");

        WaitStop();
    }

    // Возврат в ноль
    public void MoveToZero()
    {
        MoveTo(0);
    }

    // Ожидание
    private void WaitStop(int timeout = 10000)
    {
        EnsureConnected();

        var waitRes = command_wait_for_stop(device, timeout);
        if (waitRes != Result.ok)
            throw new InvalidOperationException($"Ошибка ожидания остановки: {waitRes}");
    }

    public void PowerOff()
    {
        EnsureConnected();

        var res = command_power_off(device);
        if (res != Result.ok)
            throw new InvalidOperationException($"Ошибка отключения питания: {res}");
    }

    private static void LoggingCallback(LogLevel loglevel, string message, IntPtr data)
    {
        Console.WriteLine(message);
    }

    // Dispose
    public void Dispose()
    {
        if (!disposed)
        {
            set_logging_callback(null, IntPtr.Zero);

            if (device > 0)
            {
                close_device(ref device);
                device = -1;
            }

            disposed = true;
            GC.SuppressFinalize(this);
        }
    }

    ~EngineControllerXims()
    {
        Dispose();
    }
}
