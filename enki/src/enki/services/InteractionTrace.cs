using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace enki.Services;

/// <summary>Traza de fluidez, hermana de <see cref="StartupTrace"/>: cuánto pasa entre una tecla o un clic y el
/// primer fotograma que lo refleja, y qué tenía ocupado el hilo de interfaz cada vez que no respondió.
///
/// <para>Apagada salvo que el proceso arranque con <c>ENKI_TRACE_UI=1</c>; escribe en el log de Enki, así que
/// necesita también el registro de depuración. Apagada, <see cref="Measure"/> solo consulta un campo.</para>
///
/// <para>Nunca anota qué se teclea, ni títulos, ni rutas: solo combinaciones con Ctrl o Alt y nombres de tramos del
/// código. El tiempo absoluto (<c>t=</c>) es el reloj monótono del sistema, para que un guion externo que
/// genera la entrada pueda sumar lo que esperó en la cola.</para></summary>
public static class InteractionTrace
{
    private const int StallMilliseconds = 50;
    private const int SpanMilliseconds = 16;
    private const int ProbeIntervalMilliseconds = 10;

    private static readonly ConcurrentQueue<string> Lines = new();
    private static readonly Stack<string> Spans = new();
    private static volatile string? _currentSpan;
    private static volatile string _lastInput = "ninguna";
    private static long _pongTimestamp;
    private static bool _started;

    public static bool Enabled { get; } = Environment.GetEnvironmentVariable("ENKI_TRACE_UI") == "1";

    /// <summary>Empieza a observar la entrada de <paramref name="window"/> y a vigilar el hilo de interfaz.</summary>
    public static void Attach(TopLevel window)
    {
        if (!Enabled || _started) return;
        _started = true;
        window.AddHandler(InputElement.PointerPressedEvent, (_, _) => OnInput(window, "clic"), RoutingStrategies.Tunnel, handledEventsToo: true);
        window.AddHandler(InputElement.PointerWheelChangedEvent, (_, _) => OnInput(window, "rueda"), RoutingStrategies.Tunnel, handledEventsToo: true);
        window.AddHandler(InputElement.KeyDownEvent, (_, e) => OnKey(window, e), RoutingStrategies.Tunnel, handledEventsToo: true);
        new Thread(Watch) { IsBackground = true, Name = "Traza de interacción" }.Start();
    }

    /// <summary>Nombra un tramo del hilo de interfaz mientras dure el <c>using</c>, para poder atribuirle un
    /// bloqueo. <paramref name="detail"/> es un nombre del código (sección, vista), nunca un dato del usuario.</summary>
    public static Span Measure(string name, object? detail = null) =>
        Enabled && Dispatcher.UIThread.CheckAccess() ? new Span(detail is null ? name : $"{name}({detail})") : default;

    /// <summary>La tecla solo se nombra si va con Ctrl, Alt o Meta: sin ellos es texto del usuario.</summary>
    internal static string Describe(Key key, KeyModifiers modifiers) =>
        (modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) == 0 ? "tecla" : $"{modifiers}+{key}".Replace(" ", "", StringComparison.Ordinal);

    private static void OnKey(TopLevel window, KeyEventArgs e)
    {
        // Pulsar Ctrl para un atajo es media entrada: contarla daría una respuesta antes de que la haya.
        if (!IsModifier(e.Key)) OnInput(window, Describe(e.Key, e.KeyModifiers));
    }

    internal static bool IsModifier(Key key) =>
        key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;

    private static void OnInput(TopLevel window, string input)
    {
        _lastInput = input;
        var start = Stopwatch.GetTimestamp();
        // El fotograma se pide ya, pero no se dibuja hasta que termine de atenderse esta entrada. Lo que se encola
        // desde él con una prioridad menor corre con el layout y el dibujo de ese mismo fotograma ya hechos.
        window.RequestAnimationFrame(_ => Dispatcher.UIThread.Post(() =>
        {
            var frame = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Write($"respuesta {input} fotograma={frame:0.0}");
            Dispatcher.UIThread.Post(() =>
                Write($"reposo {input} total={Stopwatch.GetElapsedTime(start).TotalMilliseconds:0.0}"), DispatcherPriority.ApplicationIdle);
        }, DispatcherPriority.Loaded));
    }

    /// <summary>Pregunta al hilo de interfaz cada pocos milisegundos si sigue ahí. Mientras no contesta, apunta qué
    /// tramo tiene abierto: el que más se repite es la causa.</summary>
    private static void Watch()
    {
        var seen = new List<string>();
        while (true)
        {
            Thread.Sleep(ProbeIntervalMilliseconds);
            while (Lines.TryDequeue(out var line)) LogService.Debug(line);

            seen.Clear();
            var ping = Stopwatch.GetTimestamp();
            Interlocked.Exchange(ref _pongTimestamp, 0);
            Dispatcher.UIThread.Post(static () => Interlocked.Exchange(ref _pongTimestamp, Stopwatch.GetTimestamp()), DispatcherPriority.Send);
            long pong;
            while ((pong = Interlocked.Read(ref _pongTimestamp)) == 0)
            {
                Thread.Sleep(1);
                seen.Add(_currentSpan ?? "sin nombre");
            }

            var blocked = Stopwatch.GetElapsedTime(ping, pong).TotalMilliseconds;
            if (blocked < StallMilliseconds) continue;
            var cause = seen.GroupBy(s => s).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key ?? "sin nombre";
            Write($"bloqueo {blocked:0} ms causa={cause} tras={_lastInput}");
        }
    }

    private static void Write(FormattableString message) =>
        Lines.Enqueue(string.Create(CultureInfo.InvariantCulture,
            $"[interaccion] t={Stopwatch.GetTimestamp() * 1000L / Stopwatch.Frequency} {message.ToString(CultureInfo.InvariantCulture)}"));

    /// <summary>Tramo abierto por <see cref="Measure"/>. El valor por defecto no hace nada.</summary>
    public readonly struct Span : IDisposable
    {
        private readonly string? _name;
        private readonly long _start;

        internal Span(string name)
        {
            _name = name;
            _start = Stopwatch.GetTimestamp();
            Spans.Push(name);
            _currentSpan = name;
        }

        public void Dispose()
        {
            if (_name is null) return;
            Spans.Pop();
            _currentSpan = Spans.TryPeek(out var parent) ? parent : null;
            var elapsed = Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
            if (elapsed >= SpanMilliseconds) Write($"tramo {_name} {elapsed:0.0} ms");
        }
    }
}
