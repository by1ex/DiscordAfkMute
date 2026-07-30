using System.Runtime.InteropServices;
using DiscordAfkMute.Core.Services;

namespace DiscordAfkMute.Services;

/// <summary>
/// Измеряет время бездействия пользователя с помощью WinAPI <c>GetLastInputInfo</c>.
/// Вызов очень лёгкий (обращение к буферу ядра) и безопасно выполняется
/// каждую секунду или даже чаще.
///
/// Дополнительно реализует <see cref="IInjectedInputGuard"/>: <c>GetLastInputInfo</c>
/// учитывает и синтетический ввод, поэтому отправленное приложением сочетание клавиш
/// иначе сбрасывало бы счётчик простоя и приложение решало бы, что пользователь вернулся.
/// </summary>
public sealed class AfkDetector : IAfkDetector, IInjectedInputGuard
{
    /// <summary>
    /// Допустимое расхождение между временем нашего ввода и временем, которое вернула система.
    /// </summary>
    private const int InjectionToleranceMs = 200;

    private readonly object _sync = new();

    private uint _injectionTick;
    private uint _inputTickBeforeInjection;
    private bool _hasInjection;

    public TimeSpan GetIdleTime()
    {
        uint lastInputTick;
        lock (_sync)
        {
            lastInputTick = EffectiveLastInputTick();
        }

        uint idleMs = unchecked(GetTickCount() - lastInputTick);
        return TimeSpan.FromMilliseconds(idleMs);
    }

    public IDisposable SuppressInjectedInput()
    {
        lock (_sync)
        {
            // Запоминаем момент последней настоящей активности до отправки собственного ввода.
            _inputTickBeforeInjection = EffectiveLastInputTick();
        }

        return new InjectionScope(this);
    }

    private void CompleteInjection()
    {
        lock (_sync)
        {
            _injectionTick = GetTickCount();
            _hasInjection = true;
        }
    }

    /// <summary>
    /// Время последней активности с поправкой на собственный ввод приложения.
    /// </summary>
    private uint EffectiveLastInputTick()
    {
        uint lastInputTick = RawLastInputTick();

        if (_hasInjection && IsOwnInjection(lastInputTick))
            return _inputTickBeforeInjection;

        return lastInputTick;
    }

    /// <summary>
    /// Совпадает ли последняя активность с отправленным нами нажатием.
    /// Любой более поздний ввод — уже настоящий, от пользователя.
    /// </summary>
    private bool IsOwnInjection(uint lastInputTick)
    {
        int delta = unchecked((int)(lastInputTick - _injectionTick));
        return delta is >= -InjectionToleranceMs and <= InjectionToleranceMs;
    }

    private static uint RawLastInputTick()
    {
        var lii = new LASTINPUTINFO
        {
            cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>(),
        };

        // При ошибке считаем, что активность была только что, — простой окажется нулевым.
        return GetLastInputInfo(ref lii) ? lii.dwTime : GetTickCount();
    }

    /// <summary>Область, по завершении которой отправленный ввод помечается как собственный.</summary>
    private sealed class InjectionScope : IDisposable
    {
        private AfkDetector? _owner;

        public InjectionScope(AfkDetector owner) => _owner = owner;

        public void Dispose() => Interlocked.Exchange(ref _owner, null)?.CompleteInjection();
    }

    // ── WinAPI ────────────────────────────────────────────────────────────────

    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

    // GetTickCount() и LASTINPUTINFO.dwTime — миллисекунды с момента загрузки системы.
    // Разность в арифметике uint корректна и при переполнении (примерно раз в 49 дней).
    [DllImport("kernel32.dll")]
    private static extern uint GetTickCount();
}
